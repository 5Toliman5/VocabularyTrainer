using System.Globalization;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Decks.NewDeck
{
	public sealed class AddDeckFormPresenter : IAddDeckPrompt
	{
		public DeckInputEventArgs? ShowModal(
			IWin32Window owner,
			IReadOnlyList<CultureInfo> cultures,
			IReadOnlyList<AlgorithmInfo> algorithms)
		{
			using var form = new AddDeckForm();
			form.Initialize(cultures, algorithms);

			void OnConfirm(object? sender, EventArgs e)
			{
				if (string.IsNullOrWhiteSpace(form.DeckName))
				{
					form.ShowValidationError(Constants.DeckNameRequired);
					return;
				}

				form.CompleteSuccessfully();
			}

			form.ConfirmRequested += OnConfirm;

			try
			{
				return form.ShowDialog(owner) == DialogResult.OK
					? new DeckInputEventArgs(form.DeckName, form.DeckLanguageCode, form.DeckAlgorithmCode, form.DeckColor)
					: null;
			}
			finally
			{
				form.ConfirmRequested -= OnConfirm;
			}
		}
	}
}
