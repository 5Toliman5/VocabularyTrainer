using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		private CardEditorSurface _cardEditorHost;
		private DeckPreview _deckPreview;
		private Label _deckTitle;
		private Label _deckMetadata;
		private Button _deckSettingsButton;
		private Form _deckSettings;
		private bool _settingsSaved;
		private bool _settingsStyled;
		private Color _settingsColor;
		public int SelectedDictionaryColorRgb => _settingsColor.ToArgb() & 0xFFFFFF;
		private CardSavedAnimation _savedAnimation;
		private bool _focusAfterCardSave;
		private bool _deckWorkspaceLocked;

		private void InitializeDeckList()
		{
			DictionariesListBox.DrawMode = DrawMode.OwnerDrawFixed;
			DictionariesListBox.HorizontalScrollbar = false;
			DictionariesListBox.ItemHeight = 140 * DeviceDpi / 96;
			DictionariesListBox.SizeChanged += ResizeDeckItems;
			DictionariesListBox.DrawItem += DrawDeckItem;
			DictionariesListBox.AccessibleName = "Choose a deck for the new card";
		}

		private void ResizeDeckItems(object sender, EventArgs args)
		{
			var scale = DeviceDpi / 96f;
			var width = DictionariesListBox.Width - SystemInformation.VerticalScrollBarWidth;
			var height = Math.Min(250, (int)Math.Clamp(width * .85f, 85 * scale, 220 * scale));
			if (DictionariesListBox.ItemHeight != height) DictionariesListBox.ItemHeight = height;

			var factor = DeckVisuals.LayoutFactor(width, 180, DeviceDpi);
			AddDictionaryButton.Font = DeckVisuals.ScaledFont(UiTheme.Small, factor);
			if (DictionariesListBox.Parent is TableLayoutPanel list) SetRowHeight(list, 1, 48 * scale * factor);
		}

		private void UpdateDeckButtonStyle(object sender, EventArgs args)
		{
			if (sender is not Button button || !button.Enabled) return;

			if (button == AddDataButton)
			{
				button.BackColor = UiTheme.Palette.Action;
			button.ForeColor = UiTheme.OnPrimary;
				button.FlatAppearance.BorderColor = UiTheme.Palette.ActionBorder;
			}
			else
			{
				button.BackColor = UiTheme.Canvas;
				button.ForeColor = UiTheme.Ink;
				button.FlatAppearance.BorderColor = UiTheme.Accent;
			}
		}

		private void DrawDeckItem(object sender, DrawItemEventArgs e)
		{
			e.DrawBackground();
			if (e.Index < 0 || DictionariesListBox.Items[e.Index] is not DictionaryDto deck) return;

			var selected = (e.State & DrawItemState.Selected) != 0;
			using var background = new SolidBrush(UiTheme.Canvas);
			e.Graphics.FillRectangle(background, e.Bounds);
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (selected)
			{
				using var outline = new Pen(UiTheme.Accent, Math.Max(1, DeviceDpi / 96f));
				var border = Rectangle.Inflate(e.Bounds, -3, -3);
				using var path = DeckVisuals.Rounded(border, 9);
				e.Graphics.DrawPath(outline, path);
			}

			var area = RectangleF.Inflate(e.Bounds, -5 * DeviceDpi / 96f, -9 * DeviceDpi / 96f);
			DeckIllustration.Draw(e.Graphics, area, _deckColors.Get(deck.Id), deck.Name, deck.WordCount);
			e.DrawFocusRectangle();
		}

		private void UpdateDeckPreview(DictionaryDto deck)
		{
			if (_deckPreview is null) return;

			_deckTitle.Text = deck?.Name ?? "Choose a deck";
			_deckMetadata.Text = deck is null
				? "Create a deck to add cards"
				: $"{GetDeckLanguageName(deck.LanguageCode)}\n{DeckVisuals.AlgorithmName(deck.AlgorithmCode)}";
			var color = deck is null
				? UiTheme.Primary
				: _deckColors.Get(deck.Id);
			_deckPreview.SetDeck(color, deck?.Name ?? string.Empty, deck?.WordCount ?? 0);
			AddDataButton.Enabled = deck is not null && !_deckWorkspaceLocked;
			_deckSettingsButton.Enabled = deck is not null && !_deckWorkspaceLocked;
		}

		private static string GetDeckLanguageName(string code)
		{
			if (string.IsNullOrWhiteSpace(code)) return "No language";

			try
			{
				return System.Globalization.CultureInfo.GetCultureInfo(code).EnglishName;
			}
			catch (System.Globalization.CultureNotFoundException)
			{
				return code;
			}
		}

		public void SelectDeck(int id)
		{
			for (var index = 0; index < DictionariesListBox.Items.Count; index++)
			{
				if (DictionariesListBox.Items[index] is not DictionaryDto deck || deck.Id != id) continue;

				DictionariesListBox.SelectedIndex = index;
				return;
			}
		}

		private void SetDeckWorkspaceBusy(bool busy)
		{
			if (_cardEditorHost is null) return;

			_deckWorkspaceLocked = busy || _savedAnimation is not null;
			InputWordTextBox.ReadOnly = _deckWorkspaceLocked;
			foreach (var row in GetTranslationRows())
			{
				row.TextBox.ReadOnly = _deckWorkspaceLocked;
				row.Combo.Enabled = !_deckWorkspaceLocked;
				row.RemoveButton.Enabled = !_deckWorkspaceLocked;
			}

			AddDataButton.Enabled = !_deckWorkspaceLocked && SelectedMyWordsDictionaryId.HasValue;
			RefreshPinButton();
			RefreshAddMoreInfoButton();
			DictionariesListBox.Enabled = !_deckWorkspaceLocked;
			AddDictionaryButton.Enabled = !_deckWorkspaceLocked;
			_deckSettingsButton.Enabled = !_deckWorkspaceLocked && SelectedMyWordsDictionaryId.HasValue;
			if (_deckSettings is not null) _deckSettings.Enabled = !busy;
			if (!busy && _savedAnimation is null && _focusAfterCardSave)
			{
				_focusAfterCardSave = false;
				if (MainTabControl.SelectedTab == MyDictionariesPage) InputWordTextBox.Focus();
			}
		}

		private void OpenDeckSettings(object sender, EventArgs args)
		{
			if (DictionariesListBox.SelectedItem is not DictionaryDto deck) return;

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
			var content = Stack(
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 25), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Percent, 100)
			);
			content.Padding = new Padding(20);
			PutField(content, DictNameLabel, DictionaryNameInputTextBox, 0);
			PutField(content, DictLanguageLabel, LanguageComboBox, 2);
			PutField(content, DictAlgorithmLabel, MyDictionariesAlgorithmComboBox, 4);
			var colorLabel = new Label { Text = "Deck color" };
			var colorButton = new DarkButton { Text = ColorLabel(_settingsColor) };
			colorButton.Click += ChooseDeckSettingsColor;
			UiTheme.StyleButton(colorButton);
			PutField(content, colorLabel, colorButton, 6);
			var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
			UpdateDictionaryButton.Size = DeleteDictionaryButton.Size = new Size(110, 38);
			actions.Controls.AddRange([UpdateDictionaryButton, DeleteDictionaryButton]);
			Put(content, actions, 0, 8);
			dialog.Controls.Add(content);
			dialog.FormClosing += ConfirmSettingsClose;
			if (!_settingsStyled)
			{
				UiTheme.StyleControls(dialog, [UpdateDictionaryButton], [DeleteDictionaryButton]);
				_settingsStyled = true;
			}
			dialog.ShowDialog(this);
			_deckSettings = null;
			content.Controls.Remove(DictNameLabel);
			content.Controls.Remove(DictionaryNameInputTextBox);
			content.Controls.Remove(DictLanguageLabel);
			content.Controls.Remove(LanguageComboBox);
			content.Controls.Remove(DictAlgorithmLabel);
			content.Controls.Remove(MyDictionariesAlgorithmComboBox);
			actions.Controls.Remove(UpdateDictionaryButton);
			actions.Controls.Remove(DeleteDictionaryButton);
			DictionariesListBox_SelectedIndexChanged(this, EventArgs.Empty);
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
			if (_trainingBusy && !_settingsSaved)
			{
				args.Cancel = true;
				return;
			}

			if (_settingsSaved || DictionariesListBox.SelectedItem is not DictionaryDto deck) return;

			var changed = InputDictionaryName != deck.Name || InputLanguageCode != deck.LanguageCode
				|| SelectedDictionaryAlgorithmCode != deck.AlgorithmCode
				|| SelectedDictionaryColorRgb != (_deckColors.Get(deck.Id).ToArgb() & 0xFFFFFF);
			if (!changed) return;

			args.Cancel = MessageBox.Show(this, "Discard unsaved deck settings?", "Deck settings",
				MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes;
		}

		public void CloseDeckSettings()
		{
			_settingsSaved = true;
			_deckSettings?.Close();
		}

		private async Task StartCardSavedAnimationAsync(string word)
		{
			if (IsDisposed || Disposing || MainTabControl.SelectedTab != MyDictionariesPage || !CardSavedAnimation.AnimationsEnabled) return;

			var page = MyDictionariesPage;
			var source = page.RectangleToClient(_cardEditorHost.RectangleToScreen(_cardEditorHost.ClientRectangle));
			var destination = page.RectangleToClient(_deckPreview.RectangleToScreen(_deckPreview.ClientRectangle));
			if (source.Width < 30 || source.Height < 30 || destination.Width < 30) return;


			var overlay = Rectangle.Union(source, destination);
			overlay = Rectangle.Intersect(page.ClientRectangle, Rectangle.FromLTRB(overlay.Left - 8, Math.Max(0, source.Top - 8), overlay.Right, Math.Min(page.Height, source.Bottom + source.Height + 30)));
			var backdrop = new Bitmap(overlay.Width, overlay.Height);
			var editor = new Bitmap(source.Width, source.Height);
			_cardEditorHost.DrawToBitmap(editor, _cardEditorHost.ClientRectangle);
			using (var graphics = Graphics.FromImage(backdrop))
			{
				graphics.Clear(UiTheme.Canvas);
				using var preview = new Bitmap(destination.Width, destination.Height);
				_deckPreview.DrawToBitmap(preview, _deckPreview.ClientRectangle);
				graphics.DrawImageUnscaled(preview, destination.X - overlay.X, destination.Y - overlay.Y);
			}

			source.Offset(-overlay.X, -overlay.Y);
			destination.Offset(-overlay.X, -overlay.Y);
			var animation = new CardSavedAnimation(word, backdrop, editor, source, destination) { Bounds = overlay };
			var travelArea = new Rectangle(0, 0, overlay.Width, Math.Max(source.Bottom, destination.Bottom));
			var arrivalArea = new Rectangle(source.Left, source.Top, source.Width, overlay.Height - source.Top);
			var animationRegion = new Region(travelArea);
			animationRegion.Union(arrivalArea);
			animation.Region = animationRegion;
			_savedAnimation = animation;
			page.Controls.Add(animation);
			animation.BringToFront();
			page.SizeChanged += OnSavedAnimationSizeChanged;
			SetDeckWorkspaceBusy(true);
			await animation.StartAsync(FinishSavedAnimation);
		}

		private void OnSavedAnimationSizeChanged(object sender, EventArgs args)
		{
			if (_savedAnimation is not null && _savedAnimation.Width > 0) FinishSavedAnimation();
		}

		private void FinishSavedAnimation()
		{
			var animation = _savedAnimation;
			_savedAnimation = null;
			MyDictionariesPage.SizeChanged -= OnSavedAnimationSizeChanged;
			animation?.Dispose();
			if (IsDisposed || Disposing) return;

			SetDeckWorkspaceBusy(_trainingBusy);
			if (!_trainingBusy && MainTabControl.SelectedTab == MyDictionariesPage) InputWordTextBox.Focus();
		}
	}

	internal sealed class CardEditorSurface : Panel
	{
		private Bitmap _surface;

		public CardEditorSurface()
		{
			DoubleBuffered = true;
			BackColor = UiTheme.Canvas;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
		}

		public void ResetSurface()
		{
			_surface?.Dispose();
			_surface = null;
			Invalidate(true);
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			if (Width < 25 || Height < 29)
			{
				base.OnPaintBackground(e);
				return;
			}

			if (_surface is null || _surface.Size != ClientSize)
			{
				_surface?.Dispose();
				_surface = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
				using var graphics = Graphics.FromImage(_surface);
				graphics.Clear(BackColor);
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				var area = new RectangleF(8, 8, Width - 24, Height - 28);
				var shadow = area;
				shadow.Offset(7, 12);
				DeckArtwork.FillRounded(graphics, shadow, 14, Color.FromArgb(110, Color.Black));
				shadow.Offset(-4, -5);
				var scale = DeviceDpi / 96f;
				CardStyle.Draw(graphics, shadow, false, 14, scale);
				var rear = area;
				rear.Offset(-4, 4);
				CardStyle.Draw(graphics, rear, false, 14, scale);
				CardStyle.Draw(graphics, area, false, 13, scale);
			}

			e.Graphics.DrawImageUnscaled(_surface, 0, 0);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) _surface?.Dispose();
			base.Dispose(disposing);
		}
	}

	internal static class DeckIllustration
	{
		public static void Draw(Graphics graphics, RectangleF bounds, Color color, string name, int count)
		{
			if (bounds.Width < 30 || bounds.Height < 30) return;

			DeckVisuals.Stack(graphics, bounds, color, name, count);
		}
	}

	internal sealed class DeckPreview : Control
	{
		private int _count;
		private string _name = string.Empty;
		public Color DeckColor { get; private set; } = UiTheme.Primary;

		public DeckPreview() => DoubleBuffered = true;

		public void SetDeck(Color color, string name, int count)
		{
			var changed = DeckColor != color || _name != name || (_count == 0) != (count == 0);
			DeckColor = color;
			_name = name;
			_count = count;
			if (changed) Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (Width < 30 || Height < 30 || string.IsNullOrEmpty(_name)) return;

			DeckIllustration.Draw(e.Graphics, ClientRectangle, DeckColor, _name, _count);
		}
	}

}
