using System.Globalization;
using System.Linq;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.View
{
	internal sealed class AddDictionaryForm : Form, IAddDictionaryFormView
	{
		private readonly TextBox _nameTextBox;
		private readonly ComboBox _languageComboBox;
		private readonly ComboBox _algorithmComboBox;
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

			Text = Constants.AddDictionaryDialogTitle;
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MaximizeBox = false;
			MinimizeBox = false;
			StartPosition = FormStartPosition.CenterParent;
			ClientSize = new Size(420, 220);

			var grid = new DialogGrid();
			_nameTextBox = new TextBox { MaxLength = 50 };

			_languageComboBox = new ComboBox
			{
				AutoCompleteMode = AutoCompleteMode.SuggestAppend,
				AutoCompleteSource = AutoCompleteSource.ListItems
			};

			_algorithmComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

			grid.AddField(0, "Name", _nameTextBox);
			grid.AddField(1, "Language", _languageComboBox);
			grid.AddField(2, "Algorithm", _algorithmComboBox);

			var addButton = new Button { Text = "Add", AutoSize = true };
			var cancelButton = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };

			addButton.Click += (_, _) => ConfirmRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(cancelButton, "Close without adding a dictionary.");

			var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };

			actions.Controls.AddRange([addButton, cancelButton]);
			grid.AddAction(3, actions);
			Controls.Add(grid);

			AcceptButton = addButton;
			CancelButton = cancelButton;
			ResumeLayout(true);

			_toolTip.SetToolTip(_nameTextBox, "Name of the new dictionary, e.g. \"English B2\". Must be unique among your dictionaries.");
			_toolTip.SetToolTip(_languageComboBox, "Language of the words you will add. Start typing to find it.");
			_toolTip.SetToolTip(_algorithmComboBox, "How words are picked for training. Weight-based: words you forget come back more often. SM-2: spaced repetition by due dates.");
			_toolTip.SetToolTip(addButton, "Create the dictionary.");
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
				_algorithmComboBox.Items.Add(new AlgorithmComboItem(AlgorithmCodes.Default, "Weight-based"));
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
