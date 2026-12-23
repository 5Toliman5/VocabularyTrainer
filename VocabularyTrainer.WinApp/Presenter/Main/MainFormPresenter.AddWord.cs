using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.Presenter.Main
{
	public partial class MainFormPresenter
	{
		private async void OnAddWordRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				if (!_view.ValidateAddWordInput()) return;

				var dictionaryId = _view.SelectedAddingDictionaryId;
				if (dictionaryId is null)
				{
					_view.ShowAddingDictionaryError(Constants.NoDictionaryAvailable);
					return;
				}

				var request = new AddWordRequest(
					_view.InputWord,
					_view.InputTranslations,
					dictionaryId.Value
				);

				var result = await _wordTrainerService.AddWordAsync(request);
				if (!result.Successful)
				{
					_view.ShowError(DisplayError(result) ?? "Failed to add the word.");
					return;
				}

				_view.ClearAddWordInput();
			});
		}
	}
}
