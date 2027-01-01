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
		private readonly IDecksClient _decksClient;
		private readonly IAlgorithmCatalog _algorithmCatalog;
		private readonly IAddDeckPrompt _addDeckPrompt;
		private readonly IWordTrainerService _wordTrainerService;
		private readonly DeckCatalog _decks;
		private readonly ViewActionRunner _runner;

		private IReadOnlyList<AlgorithmInfo> _algorithms = [];

		public DecksPresenter(
			IDecksView view,
			IShellView shell,
			IDecksClient decksClient,
			IAlgorithmCatalog algorithmCatalog,
			IAddDeckPrompt addDeckPrompt,
			IWordTrainerService wordTrainerService,
			DeckCatalog decks,
			ViewActionRunner runner)
		{
			_view = view;
			_shell = shell;
			_decksClient = decksClient;
			_algorithmCatalog = algorithmCatalog;
			_addDeckPrompt = addDeckPrompt;
			_wordTrainerService = wordTrainerService;
			_decks = decks;
			_runner = runner;

			_view.MyDecksPageEntered += OnMyDecksPageEntered;
			_view.AddDeckClickRequested += OnAddDeckClickRequested;
			_view.UpdateDeckRequested += OnUpdateDeckRequested;
			_view.DeleteDeckRequested += OnDeleteDeckRequested;
		}

		private async void OnMyDecksPageEntered(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				await EnsureAlgorithmsLoadedAsync();

				await _decks.RefreshAsync();
			});
		}

		private async void OnAddDeckClickRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				await EnsureAlgorithmsLoadedAsync();

				var input = _addDeckPrompt.ShowModal(
					_view.DialogOwner,
					_view.NeutralCultures,
					_algorithms
				);

				if (input is null) return;

				var request = new AddDeckRequest(input.Name, input.LanguageCode, input.AlgorithmCode, input.Color.ToArgb() & 0xFFFFFF);
				var result = await _decksClient.AddAsync(request);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorKind == ResultErrorKind.Conflict
						? Constants.DuplicateDeckName
						: ResultMessages.DisplayError(result)
					);
					return;
				}

				await _decks.RefreshAsync();
				_view.EnsureDeckSelected();
				_view.SelectDeck(result.Value.Id);
			});
		}

		private async void OnUpdateDeckRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				var deckId = _view.SelectedDeckId;
				if (deckId is null) return;

				var name = _view.InputDeckName.Trim();
				if (string.IsNullOrEmpty(name))
				{
					_shell.ShowError(Constants.DeckNameRequired);
					return;
				}

				var algorithmCode = ResolveAlgorithmCodeForUpdate(deckId.Value);

				var request = new UpdateDeckRequest(deckId.Value, name, _view.InputLanguageCode, algorithmCode, _view.SelectedDeckColorRgb, _view.SelectedNewWordsPerDay);
				var result = await _decksClient.UpdateAsync(request);

				if (!result.Successful)
				{
					_shell.ShowError(result.ErrorKind == ResultErrorKind.Conflict
						? Constants.DuplicateDeckName
						: ResultMessages.DisplayError(result)
					);
					return;
				}

				_wordTrainerService.ResetWords();
				await _decks.RefreshAsync();
				_view.CloseDeckSettings();
			});
		}

		private async void OnDeleteDeckRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				var deckId = _view.SelectedDeckId;
				if (deckId is null) return;

				var deck = _decks.Find(deckId.Value);

				if (deck is not null)
				{
					var confirmation = string.Format(Constants.DeleteDeckConfirmation, deck.Name, deck.WordCount);

					if (!_shell.Confirm(confirmation)) return;
				}

				var deletion = await _decksClient.DeleteAsync(deckId.Value);

				if (!deletion.Successful)
				{
					_shell.ShowError(ResultMessages.DisplayError(deletion));
					return;
				}

				await _decks.RefreshAsync();
				_view.EnsureDeckSelected();
				_view.CloseDeckSettings();

				// SetScope is a no-op when the scope is already All, so the deleted deck's words must be dropped explicitly.
				_wordTrainerService.SetScope(DeckScope.All);
				_wordTrainerService.ResetWords();
			});
		}

		private async Task EnsureAlgorithmsLoadedAsync()
		{
			if (_algorithms.Count > 0) return;

			_algorithms = await _algorithmCatalog.GetAllAsync();
			_view.LoadAlgorithms(_algorithms);
		}

		private string ResolveAlgorithmCodeForUpdate(int deckId)
		{
			var selected = _view.SelectedDeckAlgorithmCode;
			if (!string.IsNullOrEmpty(selected)) return selected;

			return _decks.Find(deckId)?.AlgorithmCode ?? AlgorithmCodes.Default;
		}
	}
}
