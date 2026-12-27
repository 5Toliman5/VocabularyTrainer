using VocabularyTrainer.WinForms.Shared;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	// The translation, explanation and mnemonic rows of the card being added.
	internal sealed class TranslationRowsEditor
	{
		private readonly FlowLayoutPanel TranslationsPanel;
		private readonly CheckBox PinTranslationsButton;
		private readonly Button AddMoreInfoButton;
		private readonly ToolTip _toolTip;
		private readonly Func<Font> _textFont;
		private readonly Func<Font> _comboFont;
		private readonly Action _rowAdded;
		private bool _locked;

		public TranslationRowsEditor(FlowLayoutPanel panel, CheckBox pinButton, Button addButton, ToolTip toolTip,
			Func<Font> textFont, Func<Font> comboFont, Action rowAdded)
		{
			TranslationsPanel = panel;
			PinTranslationsButton = pinButton;
			AddMoreInfoButton = addButton;
			_toolTip = toolTip;
			_textFont = textFont;
			_comboFont = comboFont;
			_rowAdded = rowAdded;
			AddMoreInfoButton.Click += AddMoreInfoButton_Click;
			PinTranslationsButton.CheckedChanged += PinTranslationsButton_CheckedChanged;
		}

		public void SetLocked(bool locked)
		{
			_locked = locked;
			foreach (var row in GetTranslationRows())
			{
				row.TextBox.ReadOnly = locked;
				row.Combo.Enabled = !locked;
				row.RemoveButton.Enabled = !locked;
			}

			RefreshPinButton();
			RefreshAddMoreInfoButton();
		}

		private static readonly TranslationKind[] AllTranslationKinds =
		[
			TranslationKind.Translation,
			TranslationKind.Explanation,
			TranslationKind.Mnemonic,
		];

		private const int MaxTranslationCount = 3;

		private const int MaxExplanationCount = 1;

		private const int MaxMnemonicCount = 1;

		// Suppresses cascade refreshes while we re-populate combo items in code,
		// otherwise SelectedIndexChanged on one row would fire RefreshKindCombos
		// which mutates the others mid-iteration.
		private bool _suppressTranslationRowEvents;

		public IReadOnlyList<WordTranslationDto> InputTranslations
		{
			get
			{
				var rows = GetTranslationRows();
				var result = new List<WordTranslationDto>(rows.Count);

				foreach (var row in rows)
				{
					var text = row.TextBox.Text?.Trim() ?? string.Empty;

					if (text.Length == 0)
					{
						continue;
					}

					result.Add(new WordTranslationDto(text, row.Kind));
				}

				return result;
			}
		}

		private void PinTranslationsButton_CheckedChanged(object? sender, EventArgs e)
		{
			PinTranslationsButton.Text = PinTranslationsButton.Checked ? Constants.Pinned : Constants.Pin;
		}

		private void RefreshPinButton()
		{
			var hasExtraRows = GetTranslationRows().Count > 1;

			PinTranslationsButton.Enabled = hasExtraRows && !_locked;
			PinTranslationsButton.Visible = hasExtraRows;

			if (!hasExtraRows && PinTranslationsButton.Checked)
			{
				PinTranslationsButton.Checked = false;
			}
		}

		public void ClearTexts()
		{
			foreach (var row in GetTranslationRows())
			{
				row.TextBox.Text = string.Empty;
			}
		}

		public void Initialize()
		{
			TranslationsPanel.SizeChanged += Resize;
			AddTranslationRow(TranslationKind.Translation);
			RefreshAddMoreInfoButton();
		}

		public void Reset()
		{
			TranslationsPanel.SuspendLayout();

			while (TranslationsPanel.Controls.Count > 0)
			{
				TranslationsPanel.Controls[0].Dispose();
			}

			TranslationsPanel.ResumeLayout();

			AddTranslationRow(TranslationKind.Translation);
			RefreshAddMoreInfoButton();
		}

		private void AddTranslationRow(TranslationKind kind)
		{
			var row = new Panel
			{
				Margin = new Padding(0, 0, 0, 8),
			};

			var textBox = new TextBox { MaxLength = ValidationLimits.TranslationLength, ReadOnly = _locked, Font = _textFont() };

			var kindCombo = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = _comboFont(),
			};
			kindCombo.FormattingEnabled = true;
			kindCombo.Format += TranslationKindNames.FormatItem;
			kindCombo.SelectedIndexChanged += KindCombo_SelectedIndexChanged;

			var removeButton = new DarkButton
			{
				Text = "−",
				TabStop = false,
			};
			removeButton.Click += RemoveTranslationRow_Click;

			_toolTip.SetToolTip(textBox, Constants.RowTextHint);
			_toolTip.SetToolTip(kindCombo, Constants.RowKindHint);
			_toolTip.SetToolTip(removeButton, Constants.RemoveRowHint);

			var frame = new DeckInputFrame(textBox);
			row.Tag = new TranslationRowTag(textBox, frame, kindCombo, removeButton, kind);
			row.Controls.Add(frame);
			row.Controls.Add(kindCombo);
			row.Controls.Add(removeButton);

			TranslationsPanel.Controls.Add(row);
			UiTheme.StyleControls(row, danger: [removeButton]);
			LayoutTranslationRow(row);
			_rowAdded();

			RefreshKindCombos();
			RefreshRemoveButtonsVisibility();
			RefreshPinButton();
		}

		public void Resize(object? sender, EventArgs args)
		{
			foreach (Control row in TranslationsPanel.Controls)
			{
				LayoutTranslationRow(row);
			}

			TranslationsPanel.PerformLayout();
		}

		private void LayoutTranslationRow(Control row)
		{
			if (row.Tag is not TranslationRowTag fields) return;

			var gap = 6 * TranslationsPanel.DeviceDpi / 96;
			var reserve = TranslationsPanel.Controls.Count > 1
				? SystemInformation.VerticalScrollBarWidth + gap
				: 0;
			var width = TranslationsPanel.ClientSize.Width - reserve;
			row.Width = Math.Max(width, 1);
			var side = Math.Max(fields.TextBox.PreferredHeight + 10 * TranslationsPanel.DeviceDpi / 96, fields.Combo.PreferredHeight);
			var kindWidth = AllTranslationKinds.Max(kind => TextRenderer.MeasureText(TranslationKindNames.Of(kind), TranslationsPanel.Font).Width) + side;
			var showRemove = TranslationsPanel.Controls.Count > 1;
			var showKind = showRemove || fields.Kind != TranslationKind.Translation;
			fields.Combo.Visible = showKind;

			if (!showKind)
			{
				row.Height = side + 4;
				fields.Frame.SetBounds(0, 2, row.Width, side);
				return;
			}

			if (row.Width < 320 * TranslationsPanel.DeviceDpi / 96)
			{
				row.Height = side * 2 + gap + 4;
				fields.Frame.SetBounds(0, 2, row.Width, side);
				fields.RemoveButton.SetBounds(row.Width - side, side + gap + 2, side, side);
				var available = showRemove
					? row.Width - side - gap
					: row.Width;
				fields.Combo.SetBounds(0, side + gap + 2, Math.Max(1, Math.Min(kindWidth, available)), side);
			}
			else
			{
				row.Height = side + 4;
				fields.RemoveButton.SetBounds(row.Width - side, 2, side, side);
				var right = showRemove
					? fields.RemoveButton.Left - gap
					: row.Width;
				fields.Combo.SetBounds(right - kindWidth, 2, kindWidth, side);
				fields.Frame.SetBounds(0, 2, Math.Max(1, fields.Combo.Left - gap), side);
			}
		}

		private void KindCombo_SelectedIndexChanged(object? sender, EventArgs e)
		{
			if (_suppressTranslationRowEvents)
			{
				return;
			}

			if (sender is not ComboBox combo || combo.SelectedItem is not TranslationKind newKind)
			{
				return;
			}

			var row = combo.Parent;

			if (row?.Tag is TranslationRowTag tag)
			{
				row.Tag = tag with { Kind = newKind };
			}

			RefreshKindCombos();
			Resize(this, EventArgs.Empty);
		}

		private void RemoveTranslationRow_Click(object? sender, EventArgs e)
		{
			if (sender is not Button button || button.Parent is not Panel row)
			{
				return;
			}

			TranslationsPanel.Controls.Remove(row);
			row.Dispose();

			RefreshKindCombos();
			RefreshRemoveButtonsVisibility();
			RefreshAddMoreInfoButton();
			RefreshPinButton();
		}

		private void AddMoreInfoButton_Click(object? sender, EventArgs e)
		{
			var nextKind = FindFirstAvailableKind();

			if (nextKind is null)
			{
				return;
			}

			AddTranslationRow(nextKind.Value);
			GetTranslationRows()[^1].TextBox.Focus();
			RefreshAddMoreInfoButton();
		}

		// Each row's combo lists every kind whose per-kind cap (Translation: 3,
		// Explanation/Mnemonic: 1) isn't yet reached, plus the row's own current
		// selection — so a row can always keep the kind it already has.
		private void RefreshKindCombos()
		{
			_suppressTranslationRowEvents = true;
			try
			{
				var rows = GetTranslationRows();
				var counts = CountKinds(rows);

				foreach (var row in rows)
				{
					var available = AllTranslationKinds
						.Where(k => k == row.Kind || counts.GetValueOrDefault(k) < MaxCountFor(k))
						.ToArray();

					var combo = row.Combo;
					var previous = row.Kind;

					combo.BeginUpdate();
					combo.Items.Clear();

					foreach (var kind in available)
					{
						combo.Items.Add(kind);
					}

					combo.SelectedItem = previous;
					combo.EndUpdate();
				}
			}
			finally
			{
				_suppressTranslationRowEvents = false;
			}
		}

		private void RefreshRemoveButtonsVisibility()
		{
			var rows = GetTranslationRows();
			var hideRemove = rows.Count <= 1;
			TranslationsPanel.AutoScroll = !hideRemove;

			foreach (var row in rows)
			{
				row.RemoveButton.Visible = !hideRemove;
				row.Frame.Parent.Margin = hideRemove ? Padding.Empty : new Padding(0, 0, 0, 6);
				LayoutTranslationRow(row.Frame.Parent);
			}
		}

		private void RefreshAddMoreInfoButton()
		{
			AddMoreInfoButton.Enabled = !_locked && FindFirstAvailableKind() is not null;
		}

		// Picks the next kind to add when "+ Add a translation" is clicked.
		// Iterates AllTranslationKinds in declaration order so Translation
		// (which has the largest cap) is preferred until full.
		private TranslationKind? FindFirstAvailableKind()
		{
			var counts = CountKinds(GetTranslationRows());

			foreach (var kind in AllTranslationKinds)
			{
				if (counts.GetValueOrDefault(kind) < MaxCountFor(kind))
				{
					return kind;
				}
			}

			return null;
		}

		private static Dictionary<TranslationKind, int> CountKinds(IReadOnlyList<TranslationRowTag> rows)
		{
			var counts = new Dictionary<TranslationKind, int>();

			foreach (var row in rows)
			{
				counts[row.Kind] = counts.GetValueOrDefault(row.Kind) + 1;
			}

			return counts;
		}

		private static int MaxCountFor(TranslationKind kind) => kind switch
		{
			TranslationKind.Translation => MaxTranslationCount,
			TranslationKind.Explanation => MaxExplanationCount,
			TranslationKind.Mnemonic => MaxMnemonicCount,
			_ => 0,
		};

		public List<TranslationRowTag> GetTranslationRows()
		{
			var result = new List<TranslationRowTag>(TranslationsPanel.Controls.Count);

			foreach (Control control in TranslationsPanel.Controls)
			{
				if (control.Tag is TranslationRowTag tag)
				{
					result.Add(tag);
				}
			}

			return result;
		}

		// Holds the controls of one translation row plus its current Kind.
		public sealed record TranslationRowTag(
			TextBox TextBox,
			DeckInputFrame Frame,
			ComboBox Combo,
			Button RemoveButton,
			TranslationKind Kind);
	}
}
