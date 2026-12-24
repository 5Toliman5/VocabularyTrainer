using Common;
using System.Globalization;
using System.Linq;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Shared;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Decks.NewDeck
{
	internal sealed class AddDictionaryForm : Form, IAddDictionaryFormView
	{
		private readonly TextBox _nameTextBox;
		private readonly ComboBox _languageComboBox;
		private readonly ComboBox _algorithmComboBox;
		private readonly Button _colorButton;
		private Color _dictionaryColor = Color.FromArgb(56, 83, 145);
		public Color DictionaryColor => _dictionaryColor;
		private readonly ToolTip _toolTip = new() { AutoPopDelay = 15000, InitialDelay = 500, ShowAlways = true };
		private CultureInfo[] _neutralCultures = [];

		public event EventHandler? ConfirmRequested;

		public string DictionaryName => _nameTextBox.Text.Trim();

		public string DictionaryLanguageCode
		{
			get
			{
				var text = _languageComboBox.Text;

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

		public string DictionaryAlgorithmCode
		{
			get
			{
				return _algorithmComboBox.SelectedItem is AlgorithmComboItem item
					? item.Code
					: AlgorithmCodes.Default;
			}
		}

		public AddDictionaryForm()
		{
			SuspendLayout();
			AutoScaleDimensions = new SizeF(96, 96);
			AutoScaleMode = AutoScaleMode.Dpi;
			UiTheme.StyleForm(this);
			UiTheme.StyleToolTip(_toolTip);

			Text = Constants.AddDictionaryDialogTitle;
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MaximizeBox = false;
			MinimizeBox = false;
			StartPosition = FormStartPosition.CenterParent;
			ClientSize = new Size(480, 330);
			Padding = new Padding(16);

			var grid = new DialogGrid();
			_nameTextBox = new TextBox { MaxLength = ValidationLimits.DictionaryNameLength };

			_languageComboBox = new ComboBox
			{
				AutoCompleteMode = AutoCompleteMode.SuggestAppend,
				AutoCompleteSource = AutoCompleteSource.ListItems
			};

			_algorithmComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

			grid.AddField(0, "Name", _nameTextBox);
			grid.AddField(1, "Language", _languageComboBox);
			grid.AddField(2, "Algorithm", _algorithmComboBox);
			_colorButton = new DarkButton { Text = "Color: #385391…" };
			_colorButton.Click += ChooseColor;
			grid.AddField(3, "Deck color", _colorButton);

			var addButton = new DarkButton { Text = "Add", AutoSize = true, Padding = new Padding(14, 4, 14, 4) };
			var cancelButton = new DarkButton { Text = "Cancel", AutoSize = true, Padding = new Padding(14, 4, 14, 4), DialogResult = DialogResult.Cancel };

			addButton.Click += (_, _) => ConfirmRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(cancelButton, "Close without adding a deck.");

			var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };

			actions.Controls.AddRange([addButton, cancelButton]);
			grid.AddAction(4, actions);
			Controls.Add(grid);
			UiTheme.StyleControls(this, [addButton]);

			AcceptButton = addButton;
			CancelButton = cancelButton;
			ResumeLayout(true);

			_toolTip.SetToolTip(_nameTextBox, "Name of the new deck, e.g. \"English B2\". Must be unique among your decks.");
			_toolTip.SetToolTip(_languageComboBox, "Language of the words you will add. Start typing to find it.");
			_toolTip.SetToolTip(_colorButton, "Choose the color for this deck on this computer.");
			_toolTip.SetToolTip(_algorithmComboBox, "How words are picked for training. Weight-based: words you forget come back more often. SM-2: spaced repetition by due dates.");
			_toolTip.SetToolTip(addButton, "Create the deck.");
		}

		private void ChooseColor(object sender, EventArgs args)
		{
			using var dialog = new ColorDialog { Color = _dictionaryColor, FullOpen = true };
			if (dialog.ShowDialog(this) != DialogResult.OK) return;

			_dictionaryColor = dialog.Color;
			_colorButton.Text = $"Color: #{_dictionaryColor.R:X2}{_dictionaryColor.G:X2}{_dictionaryColor.B:X2}";
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_toolTip.Dispose();
			}

			base.Dispose(disposing);
		}

		public void Initialize(IReadOnlyList<CultureInfo> neutralCultures, IReadOnlyList<AlgorithmInfo> algorithms)
		{
			_neutralCultures = neutralCultures is CultureInfo[] existingArray
				? existingArray
				: neutralCultures.ToArray();

			_languageComboBox.Items.Clear();

			foreach (var culture in _neutralCultures)
			{
				_languageComboBox.Items.Add(culture.EnglishName);
			}

			_algorithmComboBox.Items.Clear();

			if (algorithms is { Count: > 0 })
			{
				foreach (var algorithm in algorithms)
				{
					_algorithmComboBox.Items.Add(new AlgorithmComboItem(algorithm.Code, algorithm.DisplayName));
				}

				_algorithmComboBox.SelectedIndex = FindDefaultAlgorithmIndex();
			}
			else
			{
				_algorithmComboBox.Items.Add(new AlgorithmComboItem(AlgorithmCodes.Default, Constants.TrainingAlgorithmWeight));
				_algorithmComboBox.SelectedIndex = 0;
			}
		}

		private int FindDefaultAlgorithmIndex()
		{
			for (int i = 0; i < _algorithmComboBox.Items.Count; i++)
			{
				if (_algorithmComboBox.Items[i] is AlgorithmComboItem item
					&& string.Equals(item.Code, AlgorithmCodes.Default, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}

			return 0;
		}

		public void ShowValidationError(string message)
		{
			MessageBox.Show(this, message, Constants.ValidationCaption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}

		public void CompleteSuccessfully()
		{
			DialogResult = DialogResult.OK;
			Close();
		}
	}
}
