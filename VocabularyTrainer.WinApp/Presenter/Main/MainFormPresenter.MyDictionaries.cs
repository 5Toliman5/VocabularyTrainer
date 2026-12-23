using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.Presenter.Main
{
	public partial class MainFormPresenter
	{
		private async void OnMyDictionariesPageEntered(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				await EnsureAlgorithmsLoadedAsync();

				await RefreshDictionariesAsync();
			});
		}

		private async void OnAddDictionaryClickRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				await EnsureAlgorithmsLoadedAsync();

				var input = _addDictionaryFormPresenter.ShowModal(
					_view.DialogOwner,
					_view.NeutralCultures,
					_algorithms
				);

				if (input is null) return;

				var request = new AddDictionaryRequest(input.Name, input.LanguageCode, input.AlgorithmCode, input.Color.ToArgb() & 0xFFFFFF);
				var result = await _dictionariesClient.AddAsync(request);

				if (!result.Successful)
				{
					_view.ShowError(result.ErrorKind == ResultErrorKind.Conflict
						? Constants.DuplicateDictionaryName
						: DisplayError(result)
					);
					return;
				}

				await RefreshDictionariesAsync();
				_view.ClearMyWordsDictionaryInput();
				_view.SelectDeck(result.Value.Id);
			});
		}

		private async void OnUpdateDictionaryRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				var dictionaryId = _view.SelectedMyWordsDictionaryId;
				if (dictionaryId is null) return;

				var name = _view.InputDictionaryName.Trim();
				if (string.IsNullOrEmpty(name))
				{
					_view.ShowError(Constants.DictionaryNameRequired);
					return;
				}

				var algorithmCode = ResolveAlgorithmCodeForUpdate(dictionaryId.Value);

				var request = new UpdateDictionaryRequest(dictionaryId.Value, name, _view.InputLanguageCode, algorithmCode, _view.SelectedDictionaryColorRgb);
				var result = await _dictionariesClient.UpdateAsync(request);

				if (!result.Successful)
				{
					_view.ShowError(result.ErrorKind == ResultErrorKind.Conflict
						? Constants.DuplicateDictionaryName
						: DisplayError(result)
					);
					return;
				}

				_wordTrainerService.ResetWords();
				await RefreshDictionariesAsync();
				_view.CloseDeckSettings();
			});
		}

		private async void OnDeleteDictionaryRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				var dictionaryId = _view.SelectedMyWordsDictionaryId;
				if (dictionaryId is null) return;

				if (_dictionaries.Count <= 1)
				{
					_view.ShowError(Constants.CannotDeleteLastDictionary);
					return;
				}

				var dictionary = _dictionaries.FirstOrDefault(d => d.Id == dictionaryId.Value);

				if (dictionary is not null)
				{
					var confirmation = string.Format(Constants.DeleteDictionaryConfirmation, dictionary.Name, dictionary.WordCount);

					if (!_view.Confirm(confirmation)) return;
				}

				var deletion = await _dictionariesClient.DeleteAsync(dictionaryId.Value);

				if (!deletion.Successful)
				{
					_view.ShowError(DisplayError(deletion));
					return;
				}

				await RefreshDictionariesAsync();
				_view.ClearMyWordsDictionaryInput();
				_view.CloseDeckSettings();

				// SetScope is a no-op when the scope is already All, so the deleted dictionary's words must be dropped explicitly.
				_wordTrainerService.SetScope(DictionaryScope.All);
				_wordTrainerService.ResetWords();
			});
		}
	}
}
