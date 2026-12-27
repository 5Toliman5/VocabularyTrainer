using Common;
using System.Globalization;
using System.Linq;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Decks.NewDeck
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
					if (culture.DisplayName.Equals(text, StringComparison.OrdinalIgnoreCase))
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
			ClientSize = new Size(520, 330);
			Padding = new Padding(16);

			var grid = new DialogGrid();
			_nameTextBox = new TextBox { MaxLength = ValidationLimits.DictionaryNameLength };

			_languageComboBox = new ComboBox
			{
				AutoCompleteMode = AutoCompleteMode.SuggestAppend,
				AutoCompleteSource = AutoCompleteSource.ListItems
			};

			_algorithmComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

			grid.AddField(0, Constants.NameLabel, _nameTextBox);
			grid.AddField(1, Constants.LanguageLabel, _languageComboBox);
			grid.AddField(2, Constants.AlgorithmLabel, _algorithmComboBox);
			_colorButton = new DarkButton { Text = string.Format(Constants.ColorButton, "#385391…") };
			_colorButton.Click += ChooseColor;
			grid.AddField(3, Constants.DeckColor, _colorButton);

			var addButton = new DarkButton { Text = Constants.Add, AutoSize = true, Padding = new Padding(14, 4, 14, 4) };
			var cancelButton = new DarkButton { Text = Constants.Cancel, AutoSize = true, Padding = new Padding(14, 4, 14, 4), DialogResult = DialogResult.Cancel };

			addButton.Click += (_, _) => ConfirmRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(cancelButton, Constants.CancelDeckHint);

			var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };

			actions.Controls.AddRange([addButton, cancelButton]);
			grid.AddAction(4, actions);
			Controls.Add(grid);
			UiTheme.StyleControls(this, [addButton]);

			AcceptButton = addButton;
			CancelButton = cancelButton;
			ResumeLayout(true);

			_toolTip.SetToolTip(_nameTextBox, Constants.NewDeckNameHint);
			_toolTip.SetToolTip(_languageComboBox, Constants.NewDeckLanguageHint);
			_toolTip.SetToolTip(_colorButton, Constants.ColorHint);
			_toolTip.SetToolTip(_algorithmComboBox, Constants.NewDeckAlgorithmHint);
			_toolTip.SetToolTip(addButton, Constants.CreateDeckHint);
		}

		private void ChooseColor(object sender, EventArgs args)
		{
			using var dialog = new ColorDialog { Color = _dictionaryColor, FullOpen = true };
			if (dialog.ShowDialog(this) != DialogResult.OK) return;

			_dictionaryColor = dialog.Color;
			_colorButton.Text = string.Format(Constants.ColorButton, $"#{_dictionaryColor.R:X2}{_dictionaryColor.G:X2}{_dictionaryColor.B:X2}");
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
				_languageComboBox.Items.Add(culture.DisplayName);
			}

			_algorithmComboBox.Items.Clear();

			if (algorithms is { Count: > 0 })
			{
				foreach (var algorithm in algorithms)
				{
					_algorithmComboBox.Items.Add(new AlgorithmComboItem(algorithm.Code, AlgorithmPresentation.Find(algorithm.Code)?.Name ?? algorithm.DisplayName));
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
