using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		// Field initializer, not the constructor: translation rows created during construction already use it.
		private readonly ToolTip _toolTip = new()
		{
			AutoPopDelay = 15000,
			InitialDelay = 500,
			ReshowDelay = 200,
			ShowAlways = true,
		};

		private void InitializeToolTips()
		{
			components.Add(_toolTip);
			UiTheme.StyleToolTip(_toolTip);

			// Add new words
			_toolTip.SetToolTip(DictionaryAddingComboBox, "Deck the new word will be added to.");
			_toolTip.SetToolTip(InputWordTextBox, "The word or phrase you want to learn, in the deck's language.");
			_toolTip.SetToolTip(TranslationsPanel, "Training shows all entries. The first translation appears in My words.");
			_toolTip.SetToolTip(AddMoreInfoButton, "Add another row: one more translation, an explanation or a mnemonic.");
			_toolTip.SetToolTip(PinTranslationsButton, "Keep the extra rows after adding a word, so the next word starts with the same row layout.");
			_toolTip.SetToolTip(AddDataButton, "Save the word with its translations to the selected deck.");

			// My decks
			_toolTip.SetToolTip(DictionariesListBox, "Your decks. Select one to edit or delete it.");
			_toolTip.SetToolTip(DictionaryNameInputTextBox, "Name of the selected deck; must be unique among your decks.");
			_toolTip.SetToolTip(LanguageComboBox, "Language of the words in this deck.");
			_toolTip.SetToolTip(MyDictionariesAlgorithmComboBox, "How words are picked for training. Switching keeps the progress of the other algorithm.");
			_toolTip.SetToolTip(AddDictionaryButton, "Create a new deck.");
			_toolTip.SetToolTip(UpdateDictionaryButton, "Save name, language and algorithm of the selected deck.");
			_toolTip.SetToolTip(DeleteDictionaryButton, "Delete the selected deck together with all its words and their training progress. Your last deck cannot be deleted.");

			// My words
			_toolTip.SetToolTip(MyWordsDictionaryCombo, "Show words from this deck only.");
			_toolTip.SetToolTip(MyWordsLanguageCombo, "Show words in this language only.");
			_toolTip.SetToolTip(MyWordsSearchBox, "Search in words and translations. Press Enter to apply filters.");
			_toolTip.SetToolTip(MyWordsDateFromPicker, "Show words added on or after this date.");
			_toolTip.SetToolTip(MyWordsDateToPicker, "Show words added on or before this date.");
			_toolTip.SetToolTip(_myWordsQuickDates, "Choose a date range, then select Search to apply it.");
			_toolTip.SetToolTip(MyWordsApplyButton, "Apply the filters above.");
			_toolTip.SetToolTip(MyWordsResetButton, "Clear all filters and sorting.");
			_toolTip.SetToolTip(MyWordsGrid, "Scroll to load more. Double-click a word to edit it; click a column header to sort.");
			_toolTip.SetToolTip(_loadMoreWordsButton, "Load more words without changing the current selection.");
			_toolTip.SetToolTip(MyWordsDeleteButton, "Delete the selected word for good.");
		}
	}
}
