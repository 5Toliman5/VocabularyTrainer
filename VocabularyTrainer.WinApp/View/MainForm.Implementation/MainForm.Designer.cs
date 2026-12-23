using VocabularyTrainer.WinApp.View;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp
{
	partial class MainForm
	{
		private System.ComponentModel.IContainer components;

		protected override void Dispose(bool disposing)
		{
			if (disposing) components?.Dispose();
			base.Dispose(disposing);
		}

		private void InitializeComponent()
		{
			components = new System.ComponentModel.Container();
			var resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
			SuspendLayout();

			AutoScaleDimensions = new SizeF(96F, 96F);
			AutoScaleMode = AutoScaleMode.Dpi;
			UiTheme.StyleForm(this);
			ClientSize = new Size(1080, 660);
			UiTheme.SetMinimumSize(this, new Size(850, 500));
			StartPosition = FormStartPosition.CenterScreen;
			Icon = (Icon)resources.GetObject("$this.Icon");
			Name = "MainForm";
			Text = Constants.AppTitle;

			MainTabControl = new PageTabs { Name = nameof(MainTabControl), Dock = DockStyle.Fill, TabStop = false };
			TrainYourselfPage = new TabPage("Train yourself") { Name = nameof(TrainYourselfPage) };
			AddNewWordsPage = new TabPage("Add new words") { Name = nameof(AddNewWordsPage) };
			MyDictionariesPage = new TabPage(Constants.MyDecks) { Name = nameof(MyDictionariesPage) };
			MyWordsPage = new TabPage("My words") { Name = nameof(MyWordsPage) };
			UserPage = new TabPage("Account") { Name = nameof(UserPage) };
			AppearancePage = new TabPage(Constants.Appearance) { Name = nameof(AppearancePage) };
			MainTabControl.TabPages.AddRange([TrainYourselfPage, MyDictionariesPage, MyWordsPage, AppearancePage, UserPage]);

			DisplayWordTextBox = CreateTrainingTextBox(nameof(DisplayWordTextBox));
			DisplayTranslationTextBox = CreateTrainingTextBox(nameof(DisplayTranslationTextBox));
			DisplayWordTextBox.KeyDown += TextBox_SwitchFocus;
			DisplayTranslationTextBox.KeyDown += TextBox_SwitchFocus;
			ShowTranslationButton = new DarkButton { Name = nameof(ShowTranslationButton), Text = Constants.ShowFlashcardTranslation };
			ShowNextButton = new DarkButton { Name = nameof(ShowNextButton), Text = Constants.DefaultShowNextButtonText };
			DeleteWordButton = new DarkButton { Name = nameof(DeleteWordButton), Text = "Delete word…", Enabled = false };
			ShowTranslationButton.Click += ShowTranslation;
			ShowNextButton.Click += ShowNextWord;
			DeleteWordButton.Click += DeleteWord;

			DictionaryAddingLabel = new Label { Name = nameof(DictionaryAddingLabel), Text = Constants.DeckLabel };
			DictionaryAddingComboBox = new ComboBox { Name = nameof(DictionaryAddingComboBox), DropDownStyle = ComboBoxStyle.DropDownList };
			WordToLearnLabel = new Label { Name = nameof(WordToLearnLabel), Text = Constants.WordLabel };
			InputWordTextBox = new TextBox { Name = nameof(InputWordTextBox), Tag = "word to learn", MaxLength = 200 };
			TranslationsLabel = new Label { Name = nameof(TranslationsLabel), Text = "Translations" };
			TranslationsPanel = new FlowLayoutPanel { Name = nameof(TranslationsPanel), AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
			AddMoreInfoButton = new DarkButton { Name = nameof(AddMoreInfoButton), Text = "+ Add" };
			PinTranslationsButton = new DarkCheckBox { Name = nameof(PinTranslationsButton), Text = "Pin", AutoSize = true };
			AddDataButton = new DarkButton { Name = nameof(AddDataButton), Text = "Add word" };
			AddMoreInfoButton.Click += AddMoreInfoButton_Click;
			PinTranslationsButton.CheckedChanged += PinTranslationsButton_CheckedChanged;
			AddDataButton.Click += AddNewWord;

			DictionariesListBox = new ListBox { Name = nameof(DictionariesListBox), IntegralHeight = false, HorizontalScrollbar = true };
			DictionariesListBox.SelectedIndexChanged += DictionariesListBox_SelectedIndexChanged;
			DictNameLabel = new Label { Name = nameof(DictNameLabel), Text = "Name" };
			DictionaryNameInputTextBox = new TextBox { Name = nameof(DictionaryNameInputTextBox), MaxLength = 50 };
			DictLanguageLabel = new Label { Name = nameof(DictLanguageLabel), Text = "Language" };
			LanguageComboBox = new ComboBox { Name = nameof(LanguageComboBox) };
			DictAlgorithmLabel = new Label { Name = nameof(DictAlgorithmLabel), Text = "Algorithm" };
			MyDictionariesAlgorithmComboBox = new ComboBox { Name = nameof(MyDictionariesAlgorithmComboBox), DropDownStyle = ComboBoxStyle.DropDownList };
			WordCountLabel = new Label { Name = nameof(WordCountLabel) };
			AddDictionaryButton = new DarkButton { Name = nameof(AddDictionaryButton), Text = "Add new..." };
			UpdateDictionaryButton = new DarkButton { Name = nameof(UpdateDictionaryButton), Text = "Save", Enabled = false };
			DeleteDictionaryButton = new DarkButton { Name = nameof(DeleteDictionaryButton), Text = "Delete", Enabled = false };
			AddDictionaryButton.Click += AddDictionary;
			UpdateDictionaryButton.Click += UpdateDictionary;
			DeleteDictionaryButton.Click += DeleteDictionary;

			MyWordsDictionaryCombo = new ComboBox { Name = nameof(MyWordsDictionaryCombo), DropDownStyle = ComboBoxStyle.DropDownList };
			MyWordsLanguageCombo = new ComboBox { Name = nameof(MyWordsLanguageCombo), DropDownStyle = ComboBoxStyle.DropDownList };
			MyWordsSearchBox = new TextBox { Name = nameof(MyWordsSearchBox), PlaceholderText = Constants.SearchWords };
			MyWordsFromLabel = new Label { Name = nameof(MyWordsFromLabel), Text = "From" };
			MyWordsToLabel = new Label { Name = nameof(MyWordsToLabel), Text = "To" };
			MyWordsDateFromPicker = new DarkDateTimePicker { Name = nameof(MyWordsDateFromPicker), ShowCheckBox = true, Checked = false };
			MyWordsDateToPicker = new DarkDateTimePicker { Name = nameof(MyWordsDateToPicker), ShowCheckBox = true, Checked = false };
			MyWordsApplyButton = new DarkButton { Name = nameof(MyWordsApplyButton), Text = "Search" };
			MyWordsResetButton = new DarkButton { Name = nameof(MyWordsResetButton), Text = "Reset" };
			MyWordsGrid = new DataGridView { Name = nameof(MyWordsGrid), AllowUserToOrderColumns = true, AllowUserToResizeRows = false };
			MyWordsPrevButton = new DarkButton { Name = nameof(MyWordsPrevButton), Text = "‹", AccessibleName = "Previous page", Enabled = false };
			MyWordsNextButton = new DarkButton { Name = nameof(MyWordsNextButton), Text = "›", AccessibleName = "Next page", Enabled = false };
			MyWordsPageLabel = new Label { Name = nameof(MyWordsPageLabel), Text = "Page 1 of 1", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleCenter };
			MyWordsDeleteButton = new DarkButton { Name = nameof(MyWordsDeleteButton), Text = "Delete selected", Enabled = false };
			MyWordsApplyButton.Click += MyWordsApplyButton_Click;
			MyWordsResetButton.Click += MyWordsResetButton_Click;
			MyWordsPrevButton.Click += MyWordsPrevButton_Click;
			MyWordsNextButton.Click += MyWordsNextButton_Click;
			MyWordsDeleteButton.Click += MyWordsDeleteButton_Click;

			AddWordsErrorProvider = new ErrorProvider(components) { ContainerControl = this };
		}

		private static TrainingTextBox CreateTrainingTextBox(string name)
		{
			return new TrainingTextBox { Name = name };
		}

		private PageTabs MainTabControl;
		private TabPage TrainYourselfPage;
		private TabPage AddNewWordsPage;
		private TabPage MyDictionariesPage;
		private TabPage MyWordsPage;
		private TabPage UserPage;
		private TabPage AppearancePage;
		// Train yourself
		private TrainingTextBox DisplayWordTextBox;
		private TrainingTextBox DisplayTranslationTextBox;
		private Button ShowTranslationButton;
		private Button ShowNextButton;
		private Button DeleteWordButton;
		// Add new words
		private Label DictionaryAddingLabel;
		private ComboBox DictionaryAddingComboBox;
		private Button AddDataButton;
		private Label TranslationsLabel;
		private Label WordToLearnLabel;
		private FlowLayoutPanel TranslationsPanel;
		private Button AddMoreInfoButton;
		private CheckBox PinTranslationsButton;
		private TextBox InputWordTextBox;
		// My dictionaries
		private ListBox DictionariesListBox;
		private Label WordCountLabel;
		private Label DictNameLabel;
		private TextBox DictionaryNameInputTextBox;
		private Label DictLanguageLabel;
		private ComboBox LanguageComboBox;
		private Label DictAlgorithmLabel;
		private ComboBox MyDictionariesAlgorithmComboBox;
		private Button AddDictionaryButton;
		private Button UpdateDictionaryButton;
		private Button DeleteDictionaryButton;
		// My words browser
		private ComboBox MyWordsDictionaryCombo;
		private ComboBox MyWordsLanguageCombo;
		private TextBox MyWordsSearchBox;
		private Button MyWordsApplyButton;
		private Label MyWordsFromLabel;
		private DateTimePicker MyWordsDateFromPicker;
		private Label MyWordsToLabel;
		private DateTimePicker MyWordsDateToPicker;
		private DataGridView MyWordsGrid;
		private Button MyWordsPrevButton;
		private Label MyWordsPageLabel;
		private Button MyWordsNextButton;
		private Button MyWordsDeleteButton;
		private Button MyWordsResetButton;
		// Shared
		private ErrorProvider AddWordsErrorProvider;
	}
}
