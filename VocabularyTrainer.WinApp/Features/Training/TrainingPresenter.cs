using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Shared;

namespace VocabularyTrainer.WinApp.Features.Training
{
	public class TrainingPresenter
	{
		private readonly ITrainingView _view;
		private readonly IShellView _shell;
		private readonly IWordTrainerService _wordTrainerService;
		private readonly DeckCatalog _decks;
		private readonly ViewActionRunner _runner;

		public TrainingPresenter(
			ITrainingView view,
			IShellView shell,
			IWordTrainerService wordTrainerService,
			DeckCatalog decks,
			ViewActionRunner runner)
		{
			_view = view;
			_shell = shell;
			_wordTrainerService = wordTrainerService;
			_decks = decks;
			_runner = runner;

			_view.TrainingPageEntered += OnTrainingPageEntered;
			_view.GradeRequested += OnGradeRequested;
			_view.DiscardRequested += OnDiscardRequested;
			_view.EarlyPracticeRequested += OnEarlyPracticeRequested;
			_view.TrainingDictionaryChanged += OnTrainingDictionaryChanged;
			_view.ShowNextWordRequested += OnShowNextWordRequested;
			_view.ShowTranslationRequested += OnShowTranslationRequested;
			_view.DeleteWordRequested += OnDeleteWordRequested;
		}

		private bool _translationWasShown;

		private async void OnTrainingPageEntered(object? sender, EventArgs e)
		{
			await _runner.RunAsync(EnterTrainingAsync);
		}

		private async Task EnterTrainingAsync()
		{
			await _decks.RefreshAsync();

			if (_wordTrainerService.SetScope(DictionaryScope.FromNullableId(_view.SelectedTrainingDictionaryId)))
			{
				_view.ResetTrainingTable();
			}

			if (_wordTrainerService.GetCurrentWord() is null)
			{
				await ShowNextWordAsync();
			}
			else
			{
				_view.SetTrainingDeckRemaining(Math.Max(0, _wordTrainerService.GetWordsCount() - 1));
			}
		}

		private async void OnTrainingDictionaryChanged(object? sender, int? dictionaryId)
		{
			await _runner.RunAsync(() => ChangeScopeAsync(dictionaryId));
		}

		private async Task ChangeScopeAsync(int? dictionaryId)
		{
			if (!_wordTrainerService.SetScope(DictionaryScope.FromNullableId(dictionaryId))) return;

			_view.ResetTrainingTable();
			await ShowNextWordAsync();
		}

		private async void OnShowNextWordRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(() => GradeAndAdvanceAsync(ReviewGrade.Good));
		}

		private async void OnGradeRequested(object? sender, ReviewGrade grade)
		{
			await _runner.RunAsync(() => GradeAndAdvanceAsync(grade));
		}

		private async void OnDiscardRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(DiscardWithHighestGradeAsync);
		}

		private async void OnEarlyPracticeRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(StartEarlyPracticeAsync);
		}

		private async Task StartEarlyPracticeAsync()
		{
			await _wordTrainerService.StartEarlyPracticeAsync();
			await _view.AnimateDiscardToDeckAsync();
			await ShowNextWordAsync();
		}

		private async Task DiscardWithHighestGradeAsync()
		{
			var word = _wordTrainerService.GetCurrentWord();
			if (word is null) return;

			var grades = word.SupportedGrades ?? [ReviewGrade.Again, ReviewGrade.Good];
			if (grades.Count == 0) return;

			await GradeAndAdvanceAsync(grades.Max(), allowWithoutReveal: true);
		}

		private async Task GradeAndAdvanceAsync(ReviewGrade grade, bool allowWithoutReveal = false)
		{
			if (_wordTrainerService.GetCurrentWord() is null)
			{
				await _view.AnimateDiscardToDeckAsync();
				await EnterTrainingAsync();
				return;
			}

			if (!_translationWasShown && !allowWithoutReveal) return;

			var result = await _wordTrainerService.ReviewCurrentWordAsync(grade);

			if (!await HandleReviewAsync(result)) return;

			await _view.AnimateDiscardedWordAsync();
			await ShowNextWordAsync();
		}

		private async Task<bool> HandleReviewAsync(Result result)
		{
			if (result.Successful) return true;

			_shell.ShowError(ResultMessages.DisplayError(result));

			if (result.ErrorKind is ResultErrorKind.NotFound or ResultErrorKind.Validation or ResultErrorKind.Conflict)
			{
				_wordTrainerService.ResetWords();
				await ShowNextWordAsync();
			}

			return false;
		}

		private async void OnShowTranslationRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(RevealTranslationAsync);
		}

		private Task RevealTranslationAsync()
		{
			var currentWord = _wordTrainerService.GetCurrentWord();

			if (currentWord is null || _translationWasShown) return Task.CompletedTask;

			var lines = currentWord.Translations.OrderBy(entry => entry.Kind).Select(FormatEntry);

			_translationWasShown = true;
			_view.DisplayTranslation(string.Join(Environment.NewLine, lines));
			return Task.CompletedTask;
		}

		private static string FormatEntry(WordTranslationDto entry)
		{
			return entry.Kind switch
			{
				TranslationKind.Explanation => $"{Constants.ExplanationLabel} — {entry.Text}",
				TranslationKind.Mnemonic => $"{Constants.MnemonicLabel} — {entry.Text}",
				_ => entry.Text
			};
		}

		private async void OnDeleteWordRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(DeleteCurrentWordAsync);
		}

		private async Task DeleteCurrentWordAsync()
		{
			var word = _wordTrainerService.GetCurrentWord();

			if (word is null || !_view.ConfirmTrainingWordDeletion(word.Value)) return;

			var result = await _wordTrainerService.DeleteCurrentWordAsync();

			if (!result.Successful)
			{
				_shell.ShowError(ResultMessages.DisplayError(result));
				return;
			}

			await _view.AnimateDeletedWordAsync();
			await ShowNextWordAsync();
		}

		private string EmptyTrainingMessage()
		{
			if (_decks.Decks.Count == 0) return Constants.StartDictionary;

			var id = _view.SelectedTrainingDictionaryId;
			var selected = _decks.Decks.Where(dictionary => id is null || dictionary.Id == id);

			return selected.Any(dictionary => dictionary.WordCount > 0)
				? Constants.NoCards
				: Constants.StartWords;
		}

		private async Task ShowNextWordAsync()
		{
			_translationWasShown = false;
			_view.ClearShowWordOutput();
			_view.SetShowNextButtonText(Constants.RefreshTraining);
			_view.SetTrainingQueueEmpty(false);
			_view.SetNextTrainingDue(null);
			_view.SetEarlyPracticeAvailable(false);
			_view.SetGrades([]);

			var currentWord = _wordTrainerService.GetCurrentWord();
			var startsNewRound = _wordTrainerService.GetWordsCount() <= (currentWord is null ? 0 : 1);
			var word = await _wordTrainerService.GetNewWordAsync();
			if (startsNewRound && word is not null)
			{
				await _view.AnimateDiscardToDeckAsync();
			}

			_view.SetTrainingDeckRemaining(word is null
				? 0
				: Math.Max(0, _wordTrainerService.GetWordsCount() - 1)
			);

			if (word is null)
			{
				var id = _view.SelectedTrainingDictionaryId;
				var scheduled = _decks.Decks
					.Where(dictionary => (id is null || dictionary.Id == id) && dictionary.WordCount > 0)
					.Select(dictionary => AlgorithmPresentation.Find(dictionary.AlgorithmCode))
					.FirstOrDefault(algorithm => algorithm?.HasSchedule == true);
				var message = EmptyTrainingMessage();

				if (scheduled is not null)
				{
					var next = await _wordTrainerService.GetNextDueAtAsync();
					_view.SetNextTrainingDue(next);
					message = scheduled.ScheduledMessage;
					if (next.HasValue)
					{
						message += $"{Environment.NewLine}{Environment.NewLine}{string.Format(Constants.NextReview, next.Value.ToLocalTime())}";
					}
					message += $"{Environment.NewLine}{Environment.NewLine}{Constants.PracticeNowExplanation}";
					_view.SetEarlyPracticeAvailable(true);
				}

				_view.SetTrainingQueueEmpty(true);
				_view.DisplayTranslation(message);
				return;
			}

			_view.SetCurrentWordDictionary(word.DictionaryName);
			var algorithmCode = word.AlgorithmCode ?? _decks.Find(word.DictionaryId)?.AlgorithmCode;
			_view.SetTrainingAlgorithm(algorithmCode);
			_view.DisplayNewWord(word.Value);

			_view.SetShowNextButtonText(Constants.DefaultShowNextButtonText);
			_view.SetGrades(word.SupportedGrades ?? [ReviewGrade.Again, ReviewGrade.Good]);
		}
	}
}
