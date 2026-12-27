using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Decks.NewDeck;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	public class DecksPresenter
	{
		private readonly IDecksView _view;
		private readonly IShellView _shell;
		private readonly IDictionariesClient _dictionariesClient;
		private readonly IAlgorithmCatalog _algorithmCatalog;
		private readonly IAddDictionaryPrompt _addDictionaryPrompt;
		private readonly IWordTrainerService _wordTrainerService;
		private readonly DeckCatalog _decks;
		private readonly ViewActionRunner _runner;

		private IReadOnlyList<AlgorithmInfo> _algorithms = [];

		public DecksPresenter(
			IDecksView view,
			IShellView shell,
			IDictionariesClient dictionariesClient,
			IAlgorithmCatalog algorithmCatalog,
			IAddDictionaryPrompt addDictionaryPrompt,
			IWordTrainerService wordTrainerService,
			DeckCatalog decks,
			ViewActionRunner runner)
		{
			_view = view;
			_shell = shell;
			_dictionariesClient = dictionariesClient;
			_algorithmCatalog = algorithmCatalog;
			_addDictionaryPrompt = addDictionaryPrompt;
			_wordTrainerService = wordTrainerService;
			_decks = decks;
			_runner = runner;

			_view.MyDictionariesPageEntered += OnMyDictionariesPageEntered;
			_view.AddDictionaryClickRequested += OnAddDictionaryClickRequested;
			_view.UpdateDictionaryRequested += OnUpdateDictionaryRequested;
			_view.DeleteDictionaryRequested += OnDeleteDictionaryRequested;
		}

		private async void OnMyDictionariesPageEntered(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				await EnsureAlgorithmsLoadedAsync();

				await _decks.RefreshAsync();
			});
		}

		private async void OnAddDictionaryClickRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				await EnsureAlgorithmsLoadedAsync();

				var input = _addDictionaryPrompt.ShowModal(
					_view.DialogOwner,
					_view.NeutralCultures,
					_algorithms
				);

				if (input is null) return;

				var request = new AddDictionaryRequest(input.Name, input.LanguageCode, input.AlgorithmCode, input.Color.ToArgb() & 0xFFFFFF);
				var result = await _dictionariesClient.AddAsync(request);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorKind == ResultErrorKind.Conflict
						? Constants.DuplicateDictionaryName
						: ResultMessages.DisplayError(result)
					);
					return;
				}

				await _decks.RefreshAsync();
				_view.EnsureDeckSelected();
				_view.SelectDeck(result.Value.Id);
			});
		}

		private async void OnUpdateDictionaryRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				var dictionaryId = _view.SelectedDeckId;
				if (dictionaryId is null) return;

				var name = _view.InputDictionaryName.Trim();
				if (string.IsNullOrEmpty(name))
				{
					_shell.ShowError(Constants.DictionaryNameRequired);
					return;
				}

				var algorithmCode = ResolveAlgorithmCodeForUpdate(dictionaryId.Value);

				var request = new UpdateDictionaryRequest(dictionaryId.Value, name, _view.InputLanguageCode, algorithmCode, _view.SelectedDictionaryColorRgb, _view.SelectedNewWordsPerDay);
				var result = await _dictionariesClient.UpdateAsync(request);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorKind == ResultErrorKind.Conflict
						? Constants.DuplicateDictionaryName
						: ResultMessages.DisplayError(result)
					);
					return;
				}

				_wordTrainerService.ResetWords();
				await _decks.RefreshAsync();
				_view.CloseDeckSettings();
			});
		}

		private async void OnDeleteDictionaryRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				var dictionaryId = _view.SelectedDeckId;
				if (dictionaryId is null) return;

				if (_decks.Decks.Count <= 1)
				{
					_shell.ShowError(Constants.CannotDeleteLastDictionary);
					return;
				}

				var dictionary = _decks.Find(dictionaryId.Value);

				if (dictionary is not null)
				{
					var confirmation = string.Format(Constants.DeleteDictionaryConfirmation, dictionary.Name, dictionary.WordCount);

					if (!_shell.Confirm(confirmation)) return;
				}

				var deletion = await _dictionariesClient.DeleteAsync(dictionaryId.Value);

				if (!deletion.Successful)
				{
					_shell.ShowError(ResultMessages.DisplayError(deletion));
					return;
				}

				await _decks.RefreshAsync();
				_view.EnsureDeckSelected();
				_view.CloseDeckSettings();

				// SetScope is a no-op when the scope is already All, so the deleted dictionary's words must be dropped explicitly.
				_wordTrainerService.SetScope(DictionaryScope.All);
				_wordTrainerService.ResetWords();
			});
		}

		private async Task EnsureAlgorithmsLoadedAsync()
		{
			if (_algorithms.Count > 0) return;

			_algorithms = await _algorithmCatalog.GetAllAsync();
			_view.LoadAlgorithms(_algorithms);
		}

		private string ResolveAlgorithmCodeForUpdate(int dictionaryId)
		{
			var selected = _view.SelectedDictionaryAlgorithmCode;
			if (!string.IsNullOrEmpty(selected)) return selected;

			return _decks.Find(dictionaryId)?.AlgorithmCode ?? AlgorithmCodes.Default;
		}
	}
}
