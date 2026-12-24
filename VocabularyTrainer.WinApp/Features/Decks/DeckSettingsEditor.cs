using Common;
using System.Globalization;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Features.Decks.NewDeck;
using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Decks
{
	// The "Deck settings" dialog. Its inputs live as long as the page, so the dialog only hosts them while open.
	internal sealed class DeckSettingsEditor
	{
		private readonly DeckColors _deckColors;
		private readonly Label DictNameLabel = new() { Name = nameof(DictNameLabel), Text = "Name" };
		private readonly TextBox DictionaryNameInputTextBox = new() { Name = nameof(DictionaryNameInputTextBox), MaxLength = ValidationLimits.DictionaryNameLength };
		private readonly Label DictLanguageLabel = new() { Name = nameof(DictLanguageLabel), Text = "Language" };
		private readonly ComboBox LanguageComboBox = new() { Name = nameof(LanguageComboBox) };
		private readonly Label DictAlgorithmLabel = new() { Name = nameof(DictAlgorithmLabel), Text = "Algorithm" };
		private readonly ComboBox MyDictionariesAlgorithmComboBox = new() { Name = nameof(MyDictionariesAlgorithmComboBox), DropDownStyle = ComboBoxStyle.DropDownList };
		private readonly Button UpdateDictionaryButton = new DarkButton { Name = nameof(UpdateDictionaryButton), Text = "Save", Enabled = false };
		private readonly Button DeleteDictionaryButton = new DarkButton { Name = nameof(DeleteDictionaryButton), Text = "Delete", Enabled = false };
		private DictionaryDto? _editedDeck;
		private bool _busy;

		public DeckSettingsEditor(CultureInfo[] neutralCultures, DeckColors deckColors, ToolTip toolTip)
		{
			_neutralCultures = neutralCultures;
			_deckColors = deckColors;
			InitializeLanguageComboBox();
			UpdateDictionaryButton.Click += (_, _) => SaveRequested?.Invoke(this, EventArgs.Empty);
			DeleteDictionaryButton.Click += (_, _) => DeleteRequested?.Invoke(this, EventArgs.Empty);
			toolTip.SetToolTip(DictionaryNameInputTextBox, "Name of the selected deck; must be unique among your decks.");
			toolTip.SetToolTip(LanguageComboBox, "Language of the words in this deck.");
			toolTip.SetToolTip(MyDictionariesAlgorithmComboBox, "How words are picked for training. Switching keeps the progress of the other algorithm.");
			toolTip.SetToolTip(UpdateDictionaryButton, "Save name, language and algorithm of the selected deck.");
			toolTip.SetToolTip(DeleteDictionaryButton, "Delete the selected deck together with all its words and their training progress. Your last deck cannot be deleted.");
		}

		public event EventHandler? SaveRequested;
		public event EventHandler? DeleteRequested;

		public void Show(DictionaryDto? selected)
		{
			UpdateDictionaryButton.Enabled = selected is not null;
			DeleteDictionaryButton.Enabled = selected is not null;
			if (selected is null) return;

			DictionaryNameInputTextBox.Text = selected.Name;
			LanguageComboBox.Text = Array.Find(_neutralCultures, c => c.Name == selected.LanguageCode)?.EnglishName ?? string.Empty;
			SelectAlgorithmByCode(selected.AlgorithmCode);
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
					if (culture.EnglishName.Equals(text, StringComparison.OrdinalIgnoreCase))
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
				MyDictionariesAlgorithmComboBox.Items.Add(new AlgorithmComboItem(algorithm.Code, algorithm.DisplayName));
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
				LanguageComboBox.Items.Add(culture.EnglishName);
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
				Text = "Deck settings",
				StartPosition = FormStartPosition.CenterParent,
				ClientSize = new Size(440, 425),
				MinimumSize = new Size(380, 420),
				ShowInTaskbar = false
			};
			UiTheme.StyleForm(dialog);
			_deckSettings = dialog;
			var content = PageControl.Stack(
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
			var colorLabel = new Label { Text = "Deck color" };
			var colorButton = new DarkButton { Text = ColorLabel(_settingsColor) };
			colorButton.Click += ChooseDeckSettingsColor;
			UiTheme.StyleButton(colorButton);
			PageControl.PutField(content, colorLabel, colorButton, 6);
			var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
			UpdateDictionaryButton.Size = DeleteDictionaryButton.Size = new Size(110, 38);
			actions.Controls.AddRange([UpdateDictionaryButton, DeleteDictionaryButton]);
			PageControl.Put(content, actions, 0, 8);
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
			actions.Controls.Remove(UpdateDictionaryButton);
			actions.Controls.Remove(DeleteDictionaryButton);
		}

		private static string ColorLabel(Color color) => $"Color: #{color.R:X2}{color.G:X2}{color.B:X2}…";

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
				|| SelectedDictionaryColorRgb != (_deckColors.Get(deck.Id).ToArgb() & 0xFFFFFF);
			if (!changed) return;

			args.Cancel = MessageBox.Show(_deckSettings, "Discard unsaved deck settings?", "Deck settings",
				MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes;
		}

		public void Close()
		{
			_settingsSaved = true;
			_deckSettings?.Close();
		}
	}
}
