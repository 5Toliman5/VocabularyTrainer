using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Training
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
			_view.UndoRequested += OnUndoRequested;
		}

		private bool _translationWasShown;

		// Whether each answer of this session was "forgotten", newest on top.
		private readonly Stack<bool> _answers = [];

		private async void OnUndoRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(UndoAsync);
		}

		private async Task UndoAsync()
		{
			if (!_wordTrainerService.CanUndo) return;

			var result = await _wordTrainerService.UndoReviewAsync();

			if (!result.Successful)
			{
				_shell.ShowError(ResultMessages.DisplayError(result));
				_view.SetUndoAvailable(false);
				return;
			}

			var counted = _answers.TryPop(out _);
			await _view.ReturnCardToDeckAsync();
			ClearCard();
			_view.TakeBackCard(counted);

			var card = _wordTrainerService.GetCurrentWord()!;
			_view.SetTrainingDeckRemaining(Math.Max(0, _wordTrainerService.GetWordsCount() - 1));
			ShowCard(card);
			await RefreshStatusAsync();
		}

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

			_answers.Push(grade == ReviewGrade.Again);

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

		private void ClearCard()
		{
			_translationWasShown = false;
			_view.ClearShowWordOutput();
			_view.SetShowNextButtonText(Constants.RefreshTraining);
			_view.SetTrainingQueueEmpty(false);
			_view.SetNextTrainingDue(null);
			_view.SetEarlyPracticeAvailable(false);
			_view.SetGrades([]);
		}

		private void ShowCard(WordDto word)
		{
			_view.SetCurrentWordDictionary(word.DictionaryName);
			var algorithmCode = word.AlgorithmCode ?? _decks.Find(word.DictionaryId)?.AlgorithmCode;
			_view.SetTrainingAlgorithm(algorithmCode);
			_view.DisplayNewWord(word.Value);

			_view.SetShowNextButtonText(Constants.DefaultShowNextButtonText);
			_view.SetGrades(word.SupportedGrades ?? [ReviewGrade.Again, ReviewGrade.Good]);
			_view.SetUndoAvailable(_wordTrainerService.CanUndo);
		}

		private AlgorithmPresentation? ScheduledAlgorithmInScope()
		{
			var id = _view.SelectedTrainingDictionaryId;

			return _decks.Decks
				.Where(dictionary => (id is null || dictionary.Id == id) && dictionary.WordCount > 0)
				.Select(dictionary => AlgorithmPresentation.Find(dictionary.AlgorithmCode))
				.FirstOrDefault(algorithm => algorithm?.HasSchedule == true);
		}

		private async Task<TrainingStatus> RefreshStatusAsync()
		{
			var status = await _wordTrainerService.GetStatusAsync();
			_view.SetTodayStatus(status, ScheduledAlgorithmInScope() is not null);
			return status;
		}

		private async Task ShowNextWordAsync()
		{
			var currentWord = _wordTrainerService.GetCurrentWord();
			ClearCard();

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

			if (word is not null)
			{
				ShowCard(word);
				await RefreshStatusAsync();
				return;
			}

			var status = await RefreshStatusAsync();
			var scheduled = ScheduledAlgorithmInScope();
			var message = EmptyTrainingMessage();

			if (scheduled is not null)
			{
				var next = status.NextDueAt;
				_view.SetNextTrainingDue(next);
				message = scheduled.ScheduledMessage;
				if (next.HasValue)
				{
					message += $"{Environment.NewLine}{Environment.NewLine}{string.Format(Constants.NextReview, next.Value.ToLocalTime())}";
				}
				message += $"{Environment.NewLine}{Environment.NewLine}{Constants.PracticeNowExplanation}";
				_view.SetEarlyPracticeAvailable(true);
			}

			if (_answers.Count > 0)
			{
				var summary = string.Format(Constants.SessionSummary, _answers.Count, _answers.Count(forgotten => forgotten));
				message = $"{summary}{Environment.NewLine}{Environment.NewLine}{message}";
			}

			_view.SetTrainingQueueEmpty(true);
			_view.DisplayTrainingMessage(message);
			_view.SetUndoAvailable(_wordTrainerService.CanUndo);
		}
	}
}
