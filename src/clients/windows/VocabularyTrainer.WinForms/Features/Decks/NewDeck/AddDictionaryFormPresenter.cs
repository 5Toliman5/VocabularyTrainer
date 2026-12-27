using System.Globalization;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Decks.NewDeck
{
	public sealed class AddDictionaryFormPresenter : IAddDictionaryPrompt
	{
		public DictionaryInputEventArgs? ShowModal(
			IWin32Window owner,
			IReadOnlyList<CultureInfo> cultures,
			IReadOnlyList<AlgorithmInfo> algorithms)
		{
			using var form = new AddDictionaryForm();
			form.Initialize(cultures, algorithms);

			void OnConfirm(object? sender, EventArgs e)
			{
				if (string.IsNullOrWhiteSpace(form.DictionaryName))
				{
					form.ShowValidationError(Constants.DictionaryNameRequired);
					return;
				}

				form.CompleteSuccessfully();
			}

			form.ConfirmRequested += OnConfirm;

			try
			{
				return form.ShowDialog(owner) == DialogResult.OK
					? new DictionaryInputEventArgs(form.DictionaryName, form.DictionaryLanguageCode, form.DictionaryAlgorithmCode, form.DictionaryColor)
					: null;
			}
			finally
			{
				form.ConfirmRequested -= OnConfirm;
			}
		}
	}
}
