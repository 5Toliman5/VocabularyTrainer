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

			_wordTrainerService.SetScope(DictionaryScope.FromNullableId(_view.SelectedTrainingDictionaryId));

			if (_wordTrainerService.GetCurrentWord() is null)
			{
				await ShowNextWordAsync();
			}
		}

		private async void OnTrainingDictionaryChanged(object? sender, int? dictionaryId)
		{
			await ExecuteIfFreeAsync(() => ChangeScopeAsync(dictionaryId));
		}

		private async Task ChangeScopeAsync(int? dictionaryId)
		{
			if (!_wordTrainerService.SetScope(DictionaryScope.FromNullableId(dictionaryId))) return;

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

		private async Task GradeAndAdvanceAsync(ReviewGrade grade)
		{
			if (_wordTrainerService.GetCurrentWord() is null)
			{
				await EnterTrainingAsync();
				return;
			}

			if (!_translationWasShown)
			{
				var result = await _wordTrainerService.ReviewCurrentWordAsync(grade);

				if (!await HandleReviewAsync(result)) return;
			}

			await ShowNextWordAsync();
		}

		private async Task<bool> HandleReviewAsync(Result result)
		{
			if (result.Successful) return true;

			_view.ShowError(result.ErrorMessage);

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

		private async Task RevealTranslationAsync()
		{
			var currentWord = _wordTrainerService.GetCurrentWord();

			if (currentWord is null || _translationWasShown) return;

			var result = await _wordTrainerService.ReviewCurrentWordAsync(ReviewGrade.Again);

			if (!await HandleReviewAsync(result)) return;

			var lines = currentWord.Translations.OrderBy(entry => entry.Kind).Select(FormatEntry);

			_view.DisplayTranslation(string.Join(Environment.NewLine, lines));
			_view.SetShowNextButtonText(Constants.ChangedShowNextButtonText);
			_view.SetGrades([]);

			_translationWasShown = true;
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

			if (word is null || !_view.Confirm(string.Format(Constants.DeleteWordConfirmation, word.Value))) return;

			var result = await _wordTrainerService.DeleteCurrentWordAsync();

			if (!result.Successful)
			{
				_view.ShowError(result.ErrorMessage);
				return;
			}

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
			_view.SetGrades([]);

			var word = await _wordTrainerService.GetNewWordAsync();

			if (word is null)
			{
				_view.DisplayTranslation(EmptyTrainingMessage());
				_view.SetShowNextButtonText(Constants.RefreshTraining);
				return;
			}

			_view.DisplayNewWord(word.Value);
			_view.SetCurrentWordDictionary(word.DictionaryName);

			_view.SetShowNextButtonText(Constants.DefaultShowNextButtonText);
			_view.SetGrades(word.SupportedGrades ?? [ReviewGrade.Again, ReviewGrade.Good]);
		}
	}
}
