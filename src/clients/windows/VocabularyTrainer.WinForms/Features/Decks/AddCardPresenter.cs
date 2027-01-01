using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	public class AddCardPresenter
	{
		private readonly IAddCardView _view;
		private readonly IShellView _shell;
		private readonly IWordTrainerService _wordTrainerService;
		private readonly DeckCatalog _decks;
		private readonly ViewActionRunner _runner;

		public AddCardPresenter(
			IAddCardView view,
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

			_view.AddWordRequested += OnAddWordRequested;
		}

		private async void OnAddWordRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				if (!_view.ValidateAddWordInput()) return;

				var deckId = _view.SelectedDeckId;
				if (deckId is null)
				{
					_view.ShowAddingDeckError(Constants.NoDeckAvailable);
					return;
				}

				var request = new AddWordRequest(
					_view.InputWord,
					_view.InputTranslations,
					deckId.Value
				);

				var result = await _wordTrainerService.AddWordAsync(request);
				if (!result.Successful)
				{
					_shell.ShowError(ResultMessages.DisplayError(result) ?? Constants.AddWordFailed);
					return;
				}

				await _view.ClearAddWordInputAsync();
				_decks.CountAddedWord(deckId.Value);
			});
		}
	}
}
