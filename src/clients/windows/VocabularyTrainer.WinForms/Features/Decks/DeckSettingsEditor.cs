using VocabularyTrainer.WinForms.Shared;
using Common;
using System.Globalization;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Features.Decks.NewDeck;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	// The Constants.DeckSettings dialog. Its inputs live as long as the page, so the dialog only hosts them while open.
	internal sealed class DeckSettingsEditor
	{
		private readonly DeckColors _deckColors;
		private readonly Label DictNameLabel = new() { Name = nameof(DictNameLabel), Text = Constants.NameLabel };
		private readonly TextBox DictionaryNameInputTextBox = new() { Name = nameof(DictionaryNameInputTextBox), MaxLength = ValidationLimits.DictionaryNameLength };
		private readonly Label DictLanguageLabel = new() { Name = nameof(DictLanguageLabel), Text = Constants.LanguageLabel };
		private readonly ComboBox LanguageComboBox = new() { Name = nameof(LanguageComboBox) };
		private readonly Label DictAlgorithmLabel = new() { Name = nameof(DictAlgorithmLabel), Text = Constants.AlgorithmLabel };
		private readonly ComboBox MyDictionariesAlgorithmComboBox = new() { Name = nameof(MyDictionariesAlgorithmComboBox), DropDownStyle = ComboBoxStyle.DropDownList };
		private readonly Button UpdateDictionaryButton = new DarkButton { Name = nameof(UpdateDictionaryButton), Text = Constants.Save, Enabled = false };
		private readonly Button DeleteDictionaryButton = new DarkButton { Name = nameof(DeleteDictionaryButton), Text = Constants.Delete, Enabled = false };
		private readonly Label NewWordsLabel = new() { Name = nameof(NewWordsLabel), Text = Constants.NewWordsPerDay };
		private readonly NumericUpDown NewWordsInput = new() { Name = nameof(NewWordsInput), Maximum = ValidationLimits.MaxNewWordsPerDay };
		private DictionaryDto? _editedDeck;
		private bool _busy;

		public DeckSettingsEditor(CultureInfo[] neutralCultures, DeckColors deckColors, ToolTip toolTip)
		{
			_neutralCultures = neutralCultures;
			_deckColors = deckColors;
			InitializeLanguageComboBox();
			UpdateDictionaryButton.Click += (_, _) => SaveRequested?.Invoke(this, EventArgs.Empty);
			DeleteDictionaryButton.Click += (_, _) => DeleteRequested?.Invoke(this, EventArgs.Empty);
			toolTip.SetToolTip(DictionaryNameInputTextBox, Constants.DeckNameHint);
			toolTip.SetToolTip(LanguageComboBox, Constants.DeckLanguageHint);
			toolTip.SetToolTip(MyDictionariesAlgorithmComboBox, Constants.DeckAlgorithmHint);
			toolTip.SetToolTip(UpdateDictionaryButton, Constants.UpdateDeckHint);
			toolTip.SetToolTip(DeleteDictionaryButton, Constants.DeleteDeckHint);
			toolTip.SetToolTip(NewWordsInput, Constants.NewWordsPerDayHint);
			MyDictionariesAlgorithmComboBox.SelectedIndexChanged += (_, _) => ShowNewWordsInput();
		}

		public event EventHandler? SaveRequested;
		public event EventHandler? DeleteRequested;

		public void Show(DictionaryDto? selected)
		{
			UpdateDictionaryButton.Enabled = selected is not null;
			DeleteDictionaryButton.Enabled = selected is not null;
			if (selected is null) return;

			DictionaryNameInputTextBox.Text = selected.Name;
			LanguageComboBox.Text = Array.Find(_neutralCultures, c => c.Name == selected.LanguageCode)?.DisplayName ?? string.Empty;
			SelectAlgorithmByCode(selected.AlgorithmCode);
			NewWordsInput.Value = selected.NewWordsPerDay;
		}

		private void ShowNewWordsInput()
		{
			var scheduled = AlgorithmPresentation.Find(SelectedDictionaryAlgorithmCode)?.HasSchedule == true;
			NewWordsLabel.Visible = NewWordsInput.Visible = scheduled;
		}

		public void SetBusy(bool busy)
		{
			_busy = busy;
			if (_deckSettings is not null) _deckSettings.Enabled = !busy;
		}

		private readonly CultureInfo[] _neutralCultures;

		private Form _deckSettings;

		private bool _settingsSaved;

		private bool _settingsStyled;

		private Color _settingsColor;

		public int SelectedDictionaryColorRgb => _settingsColor.ToArgb() & 0xFFFFFF;

		public int SelectedNewWordsPerDay => (int)NewWordsInput.Value;

		public string InputDictionaryName => DictionaryNameInputTextBox.Text;

		public string SelectedDictionaryAlgorithmCode
		{
			get
			{
				return MyDictionariesAlgorithmComboBox.SelectedItem is AlgorithmComboItem item
					? item.Code
					: null;
			}
		}

		public string InputLanguageCode
		{
			get
			{
				var text = LanguageComboBox.Text;

				if (string.IsNullOrWhiteSpace(text))
				{
					return null;
				}

				CultureInfo matchedCulture = null;

				foreach (var culture in _neutralCultures)
				{
					if (culture.DisplayName.Equals(text, StringComparison.OrdinalIgnoreCase))
					{
						matchedCulture = culture;
						break;
					}
				}

				return matchedCulture?.Name;
			}
		}

		public void LoadAlgorithms(IReadOnlyList<AlgorithmInfo> algorithms, string? deckAlgorithmCode)
		{
			// The deck may have been selected before the algorithms arrived.
			var previousCode = SelectedDictionaryAlgorithmCode ?? deckAlgorithmCode;

			MyDictionariesAlgorithmComboBox.Items.Clear();

			foreach (var algorithm in algorithms)
			{
				MyDictionariesAlgorithmComboBox.Items.Add(new AlgorithmComboItem(algorithm.Code, AlgorithmPresentation.Find(algorithm.Code)?.Name ?? algorithm.DisplayName));
			}

			if (previousCode is not null)
			{
				SelectAlgorithmByCode(previousCode);
			}
		}

		private void SelectAlgorithmByCode(string code)
		{
			for (int i = 0; i < MyDictionariesAlgorithmComboBox.Items.Count; i++)
			{
				if (MyDictionariesAlgorithmComboBox.Items[i] is AlgorithmComboItem item
					&& string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase))
				{
					MyDictionariesAlgorithmComboBox.SelectedIndex = i;
					return;
				}
			}

			MyDictionariesAlgorithmComboBox.SelectedIndex = -1;
		}

		private void InitializeLanguageComboBox()
		{
			foreach (var culture in _neutralCultures)
			{
				LanguageComboBox.Items.Add(culture.DisplayName);
			}

			LanguageComboBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
			LanguageComboBox.AutoCompleteSource = AutoCompleteSource.ListItems;
		}

		public void ShowDialog(DictionaryDto deck, IWin32Window owner)
		{
			_editedDeck = deck;
			_settingsSaved = false;
			_settingsColor = _deckColors.Get(deck.Id);
			using var dialog = new Form
			{
				Text = Constants.DeckSettings,
				StartPosition = FormStartPosition.CenterParent,
				ClientSize = new Size(440, 495),
				MinimumSize = new Size(380, 490),
				ShowInTaskbar = false
			};
			UiTheme.StyleForm(dialog);
			_deckSettings = dialog;
			var content = PageControl.Stack(
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Percent, 100)
			);
			content.Padding = new Padding(20);
			PageControl.PutField(content, DictNameLabel, DictionaryNameInputTextBox, 0);
			PageControl.PutField(content, DictLanguageLabel, LanguageComboBox, 2);
			PageControl.PutField(content, DictAlgorithmLabel, MyDictionariesAlgorithmComboBox, 4);
			var colorLabel = new Label { Text = Constants.DeckColor };
			var colorButton = new DarkButton { Text = ColorLabel(_settingsColor) };
			colorButton.Click += ChooseDeckSettingsColor;
			UiTheme.StyleButton(colorButton);
			PageControl.PutField(content, colorLabel, colorButton, 6);
			PageControl.PutField(content, NewWordsLabel, NewWordsInput, 8);
			NewWordsInput.BackColor = UiTheme.Input;
			NewWordsInput.ForeColor = UiTheme.Ink;
			ShowNewWordsInput();
			var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
			UpdateDictionaryButton.Size = DeleteDictionaryButton.Size = new Size(110, 38);
			actions.Controls.AddRange([UpdateDictionaryButton, DeleteDictionaryButton]);
			PageControl.Put(content, actions, 0, 10);
			dialog.Controls.Add(content);
			dialog.FormClosing += ConfirmSettingsClose;
			if (!_settingsStyled)
			{
				UiTheme.StyleControls(dialog, [UpdateDictionaryButton], [DeleteDictionaryButton]);
				_settingsStyled = true;
			}
			dialog.ShowDialog(owner);
			_deckSettings = null;
			content.Controls.Remove(DictNameLabel);
			content.Controls.Remove(DictionaryNameInputTextBox);
			content.Controls.Remove(DictLanguageLabel);
			content.Controls.Remove(LanguageComboBox);
			content.Controls.Remove(DictAlgorithmLabel);
			content.Controls.Remove(MyDictionariesAlgorithmComboBox);
			content.Controls.Remove(NewWordsLabel);
			content.Controls.Remove(NewWordsInput);
			actions.Controls.Remove(UpdateDictionaryButton);
			actions.Controls.Remove(DeleteDictionaryButton);
		}

		private static string ColorLabel(Color color) => string.Format(Constants.ColorButton, $"#{color.R:X2}{color.G:X2}{color.B:X2}…");

		private void ChooseDeckSettingsColor(object sender, EventArgs args)
		{
			using var dialog = new ColorDialog { Color = _settingsColor, FullOpen = true };
			if (dialog.ShowDialog(_deckSettings) != DialogResult.OK) return;

			_settingsColor = dialog.Color;
			if (sender is Button button) button.Text = ColorLabel(_settingsColor);
		}

		private void ConfirmSettingsClose(object sender, FormClosingEventArgs args)
		{
			if (_busy && !_settingsSaved)
			{
				args.Cancel = true;
				return;
			}

			if (_settingsSaved || _editedDeck is not { } deck) return;

			var changed = InputDictionaryName != deck.Name || InputLanguageCode != deck.LanguageCode
				|| SelectedDictionaryAlgorithmCode != deck.AlgorithmCode
				|| SelectedNewWordsPerDay != deck.NewWordsPerDay
				|| SelectedDictionaryColorRgb != (_deckColors.Get(deck.Id).ToArgb() & 0xFFFFFF);
			if (!changed) return;

			args.Cancel = MessageBox.Show(_deckSettings, Constants.DiscardDeckSettings, Constants.DeckSettings,
				MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes;
		}

		public void Close()
		{
			_settingsSaved = true;
			_deckSettings?.Close();
		}
	}
}
