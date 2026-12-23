using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.Presenter.Main
{
	public partial class MainFormPresenter
	{
		private bool _translationWasShown;

		private async void OnTrainingPageEntered(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(EnterTrainingAsync);
		}

		private async Task EnterTrainingAsync()
		{
			await RefreshDictionariesAsync();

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
			await ExecuteIfFreeAsync(() => ChangeScopeAsync(dictionaryId));
		}

		private async Task ChangeScopeAsync(int? dictionaryId)
		{
			if (!_wordTrainerService.SetScope(DictionaryScope.FromNullableId(dictionaryId))) return;

			_view.ResetTrainingTable();
			await ShowNextWordAsync();
		}

		private async void OnShowNextWordRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(() => GradeAndAdvanceAsync(ReviewGrade.Good));
		}

		private async void OnGradeRequested(object? sender, ReviewGrade grade)
		{
			await ExecuteIfFreeAsync(() => GradeAndAdvanceAsync(grade));
		}

		private async void OnDiscardRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(DiscardWithHighestGradeAsync);
		}

		private async void OnEarlyPracticeRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(StartEarlyPracticeAsync);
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

			_view.ShowError(DisplayError(result));

			if (result.ErrorKind is ResultErrorKind.NotFound or ResultErrorKind.Validation or ResultErrorKind.Conflict)
			{
				_wordTrainerService.ResetWords();
				await ShowNextWordAsync();
			}

			return false;
		}

		private async void OnShowTranslationRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(RevealTranslationAsync);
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
			await ExecuteIfFreeAsync(DeleteCurrentWordAsync);
		}

		private async Task DeleteCurrentWordAsync()
		{
			var word = _wordTrainerService.GetCurrentWord();

			if (word is null || !_view.ConfirmTrainingWordDeletion(word.Value)) return;

			var result = await _wordTrainerService.DeleteCurrentWordAsync();

			if (!result.Successful)
			{
				_view.ShowError(DisplayError(result));
				return;
			}

			await _view.AnimateDeletedWordAsync();
			await ShowNextWordAsync();
		}

		private string EmptyTrainingMessage()
		{
			if (_dictionaries.Count == 0) return Constants.StartDictionary;

			var id = _view.SelectedTrainingDictionaryId;
			var selected = _dictionaries.Where(dictionary => id is null || dictionary.Id == id);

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
				var selected = _dictionaries.Where(dictionary => id is null || dictionary.Id == id).ToList();
				var hasSm2Words = selected.Any(dictionary => dictionary.WordCount > 0 && dictionary.AlgorithmCode == AlgorithmCodes.Sm2);
				var message = EmptyTrainingMessage();

				if (hasSm2Words)
				{
					var next = await _wordTrainerService.GetNextDueAtAsync();
					_view.SetNextTrainingDue(next);
					message = "SM-2 has scheduled these cards for later.";
					if (next.HasValue)
					{
						message += $"{Environment.NewLine}{Environment.NewLine}Next review: {next.Value.ToLocalTime():g}.";
					}
					message += $"{Environment.NewLine}{Environment.NewLine}Practice now: remembered keeps the schedule; Again resets it.";
					_view.SetEarlyPracticeAvailable(true);
				}

				_view.SetTrainingQueueEmpty(true);
				_view.DisplayTranslation(message);
				return;
			}

			_view.SetCurrentWordDictionary(word.DictionaryName);
			var algorithmCode = word.AlgorithmCode ?? _dictionaries.FirstOrDefault(dictionary => dictionary.Id == word.DictionaryId)?.AlgorithmCode;
			_view.SetTrainingAlgorithm(algorithmCode);
			_view.DisplayNewWord(word.Value);

			_view.SetShowNextButtonText(Constants.DefaultShowNextButtonText);
			_view.SetGrades(word.SupportedGrades ?? [ReviewGrade.Again, ReviewGrade.Good]);
		}
	}
}
