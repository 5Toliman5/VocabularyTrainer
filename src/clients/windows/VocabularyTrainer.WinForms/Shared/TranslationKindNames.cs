using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Shared
{
	internal static class TranslationKindNames
	{
		public static string Of(TranslationKind kind) => kind switch
		{
			TranslationKind.Explanation => Constants.ExplanationLabel,
			TranslationKind.Mnemonic => Constants.MnemonicLabel,
			_ => Constants.TranslationHeading,
		};

		// For combo boxes whose items are the enum values themselves.
		public static void FormatItem(object? sender, ListControlConvertEventArgs e)
		{
			if (e.ListItem is TranslationKind kind) e.Value = Of(kind);
		}
	}
}
