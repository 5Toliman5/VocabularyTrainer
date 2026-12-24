using Common;
using System.Drawing.Drawing2D;
using System.Globalization;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Shared;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Decks
{
	// Adding cards to the deck selected on the left, and managing the decks themselves.
	internal sealed class DecksPage : PageControl, IDecksView, IAddCardView
	{
		private readonly DeckColors _deckColors;
		private readonly DeckSettingsEditor _settings;
		private readonly TranslationRowsEditor _rows;
		private readonly ErrorProvider _errors;
		private readonly Label WordToLearnLabel = new() { Name = nameof(WordToLearnLabel), Text = Constants.WordLabel };
		private readonly TextBox InputWordTextBox = new() { Name = nameof(InputWordTextBox), Tag = "word to learn", MaxLength = ValidationLimits.WordLength };
		private readonly Label TranslationsLabel = new() { Name = nameof(TranslationsLabel), Text = "Translations" };
		private readonly FlowLayoutPanel TranslationsPanel = new() { Name = nameof(TranslationsPanel), AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
		private readonly Button AddMoreInfoButton = new DarkButton { Name = nameof(AddMoreInfoButton), Text = "+ Add" };
		private readonly CheckBox PinTranslationsButton = new DarkCheckBox { Name = nameof(PinTranslationsButton), Text = "Pin", AutoSize = true };
		private readonly Button AddDataButton = new DarkButton { Name = nameof(AddDataButton), Text = "Add word" };
		private readonly ListBox DictionariesListBox = new() { Name = nameof(DictionariesListBox), IntegralHeight = false, HorizontalScrollbar = true };
		private readonly Label WordCountLabel = new() { Name = nameof(WordCountLabel) };
		private readonly Button AddDictionaryButton = new DarkButton { Name = nameof(AddDictionaryButton), Text = "Add new..." };

		public DecksPage(DeckColors deckColors)
		{
			_deckColors = deckColors;
			NeutralCultures = CultureInfo.GetCultures(CultureTypes.NeutralCultures)
				.Where(c => !string.IsNullOrEmpty(c.Name))
				.OrderBy(c => c.EnglishName)
				.ToArray();
			_settings = new DeckSettingsEditor((CultureInfo[])NeutralCultures, deckColors, _toolTip);
			_settings.SaveRequested += (_, _) => UpdateDictionaryRequested?.Invoke(this, EventArgs.Empty);
			_settings.DeleteRequested += (_, _) => DeleteDictionaryRequested?.Invoke(this, EventArgs.Empty);
			_rows = new TranslationRowsEditor(TranslationsPanel, PinTranslationsButton, AddMoreInfoButton, _toolTip,
				() => InputWordTextBox.Font, () => AddDataButton.Font, ApplyEditorTheme);
			_errors = new ErrorProvider(components) { ContainerControl = this };

			AddDataButton.Click += (_, _) => AddWordRequested?.Invoke(this, EventArgs.Empty);
			AddDictionaryButton.Click += (_, _) => AddDictionaryClickRequested?.Invoke(this, EventArgs.Empty);
			DictionariesListBox.SelectedIndexChanged += DictionariesListBox_SelectedIndexChanged;

			_toolTip.SetToolTip(InputWordTextBox, "The word or phrase you want to learn, in the deck's language.");
			_toolTip.SetToolTip(TranslationsPanel, "Training shows all entries. The first translation appears in My words.");
			_toolTip.SetToolTip(AddMoreInfoButton, "Add another row: one more translation, an explanation or a mnemonic.");
			_toolTip.SetToolTip(PinTranslationsButton, "Keep the extra rows after adding a word, so the next word starts with the same row layout.");
			_toolTip.SetToolTip(AddDataButton, "Save the word with its translations to the selected deck.");
			_toolTip.SetToolTip(DictionariesListBox, "Your decks. Select one to edit or delete it.");
			_toolTip.SetToolTip(AddDictionaryButton, "Create a new deck.");
		}

		public override IReadOnlyList<Button> PrimaryButtons => [AddDataButton, AddDictionaryButton];

		public IWin32Window DialogOwner => FindForm();
		public IReadOnlyList<CultureInfo> NeutralCultures { get; }
		public IReadOnlyList<WordTranslationDto> InputTranslations => _rows.InputTranslations;
		public string InputDictionaryName => _settings.InputDictionaryName;
		public string InputLanguageCode => _settings.InputLanguageCode;
		public string SelectedDictionaryAlgorithmCode => _settings.SelectedDictionaryAlgorithmCode;
		public int SelectedDictionaryColorRgb => _settings.SelectedDictionaryColorRgb;

		private DictionaryDto? SelectedDeck => DictionariesListBox.SelectedItem as DictionaryDto;

		public override void ApplyStyles()
		{
			DictionariesListBox.BackColor = UiTheme.Canvas;
			DictionariesListBox.BorderStyle = BorderStyle.None;
			AddDictionaryButton.BackColor = UiTheme.Canvas;
			AddDictionaryButton.ForeColor = UiTheme.Ink;
			AddDictionaryButton.FlatAppearance.BorderColor = UiTheme.Accent;
			_deckSettingsButton.FlatAppearance.BorderColor = UiTheme.Accent;
			AddDataButton.BackColor = UiTheme.Palette.Action;
			AddDataButton.ForeColor = UiTheme.OnPrimary;
			AddDataButton.FlatAppearance.BorderColor = UiTheme.Palette.ActionBorder;
			AddDataButton.EnabledChanged += UpdateDeckButtonStyle;
			AddDictionaryButton.EnabledChanged += UpdateDeckButtonStyle;
			_deckSettingsButton.EnabledChanged += UpdateDeckButtonStyle;
			foreach (var button in new[] { AddDictionaryButton, AddDataButton, AddMoreInfoButton, _deckSettingsButton })
			{
				if (button is DarkButton dark) dark.RoundedStyle = true;
			}

			ApplyEditorTheme();
		}

		// Translation rows are styled one by one as they are created, so this runs after the window-wide styling.
		public void InitializeRows() => _rows.Initialize();

		public void ApplyCardTheme()
		{
			ApplyEditorTheme();
			_cardEditorHost.ResetSurface();
		}

		public override void OnPageActivated() => MyDictionariesPageEntered?.Invoke(this, EventArgs.Empty);

		public void SetBusy(bool busy)
		{
			_busy = busy;
			SetDeckWorkspaceBusy(busy);
		}

		public void LoadAlgorithms(IReadOnlyList<AlgorithmInfo> algorithms) => _settings.LoadAlgorithms(algorithms, SelectedDeck?.AlgorithmCode);

		public void CloseDeckSettings() => _settings.Close();

		public void FinishCardAnimation()
		{
			if (_savedAnimation is not null) FinishSavedAnimation();
		}

		private void OpenDeckSettings(object? sender, EventArgs args)
		{
			if (SelectedDeck is not { } deck) return;

			_settings.ShowDialog(deck, FindForm());
			DictionariesListBox_SelectedIndexChanged(this, EventArgs.Empty);
		}

		private bool _busy;

		private CardEditorSurface _cardEditorHost;

		private DeckPreview _deckPreview;

		private Label _deckTitle;

		private Label _deckMetadata;

		private Button _deckSettingsButton;

		private CardSavedAnimation _savedAnimation;

		private bool _focusAfterCardSave;

		private bool _deckWorkspaceLocked;

		private bool _scalingDeckDetails;

		private bool _refreshingDeckList;

		public event EventHandler? AddDictionaryClickRequested;

		public event EventHandler? UpdateDictionaryRequested;

		public event EventHandler? DeleteDictionaryRequested;

		public event EventHandler? MyDictionariesPageEntered;

		public event EventHandler? AddWordRequested;

		public void BuildLayout()
		{
			var page = PageLayout(Constants.MyDecks);
			var originalTitle = page.GetControlFromPosition(0, 0);
			page.Controls.Remove(originalTitle);
			originalTitle.Dispose();
			page.RowStyles[0].Height = 75;
			var heading = Stack(new RowStyle(SizeType.Absolute, 37), new RowStyle(SizeType.Percent, 100));
			var title = new Label { Text = Constants.MyDecks, Font = UiTheme.Heading, ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
			var subtitle = new Label { Text = "Create cards and manage your decks", Font = UiTheme.Small, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleLeft };
			Put(heading, title, 0, 0);
			Put(heading, subtitle, 0, 1);
			Put(page, heading, 0, 0);
			var columns = Grid(3, 1);
			columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23));
			columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
			columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
			columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

			var list = Stack(new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 48));
			list.BackColor = UiTheme.Canvas;
			AddDictionaryButton.Text = "+ New deck";
			Put(list, DictionariesListBox, 0, 0, new Padding(0, 0, 0, 8));
			Put(list, AddDictionaryButton, 0, 1, new Padding(4, 4, 4, 4));
			InitializeDeckList();

			var card = Stack(
				new RowStyle(SizeType.Absolute, 26), new RowStyle(SizeType.Absolute, 48),
				new RowStyle(SizeType.Absolute, 30), new RowStyle(SizeType.Percent, 100),
				new RowStyle(SizeType.Absolute, 50)
			);
			card.BackColor = Color.Transparent;
			card.Padding = new Padding(16, 14, 16, 13);
			TranslationsPanel.BackColor = Color.Transparent;
			PinTranslationsButton.BackColor = Color.FromArgb(39, 48, 61);
			WordToLearnLabel.Text = "Word";
			FieldLabel(WordToLearnLabel);
			Put(card, WordToLearnLabel, 0, 0);
			Put(card, new DeckInputFrame(InputWordTextBox), 0, 1, new Padding(0, 3, 0, 8));
			FieldLabel(TranslationsLabel);
			TranslationsLabel.Text = "Translation";
			Put(card, TranslationsLabel, 0, 2);
			Put(card, TranslationsPanel, 0, 3, new Padding(0, 4, 0, 4));
			AddDataButton.Text = "Add card";
			AddMoreInfoButton.Text = "+ Add detail";
			AddMoreInfoButton.Font = UiTheme.Small;
			AddDataButton.Font = UiTheme.Small;
			var cardActions = Grid(4, 1);
			cardActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
			cardActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15));
			cardActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 2));
			cardActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
			cardActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(cardActions, AddMoreInfoButton, 0, 0, new Padding(0, 4, 4, 4));
			Put(cardActions, PinTranslationsButton, 1, 0);
			Put(cardActions, AddDataButton, 3, 0, new Padding(4, 4, 0, 4));
			cardActions.BackColor = Color.Transparent;
			Put(card, cardActions, 0, 4);
			_cardEditorHost = new CardEditorSurface { Dock = DockStyle.Fill, Padding = new Padding(8, 8, 14, 16) };
			_cardEditorHost.Controls.Add(card);

			var details = Stack(
				new RowStyle(SizeType.Absolute, 200), new RowStyle(SizeType.Absolute, 42),
				new RowStyle(SizeType.Absolute, 30), new RowStyle(SizeType.Absolute, 56),
				new RowStyle(SizeType.Absolute, 42), new RowStyle(SizeType.Percent, 100)
			);
			details.BackColor = UiTheme.Canvas;
			details.Padding = new Padding(12, 0, 0, 0);
			details.SizeChanged += LayoutDeckDetails;
			_deckPreview = new DeckPreview { Dock = DockStyle.Fill };
			_deckTitle = new Label { Font = UiTheme.Section, ForeColor = UiTheme.Ink, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
			_deckMetadata = new Label { Font = UiTheme.Small, ForeColor = UiTheme.Muted, AutoEllipsis = true };
			WordCountLabel.ForeColor = UiTheme.Muted;
			_deckSettingsButton = new DarkButton { Text = "⚙  Deck settings", Enabled = false };
			_deckSettingsButton.Click += OpenDeckSettings;
			Put(details, _deckPreview, 0, 0);
			Put(details, _deckTitle, 0, 1);
			Put(details, DeckIconRow("\uE8C8", WordCountLabel), 0, 2);
			Put(details, DeckIconRow("\uE895", _deckMetadata), 0, 3);
			Put(details, _deckSettingsButton, 0, 4);
			Put(columns, list, 0, 0, new Padding(0, 0, 12, 0));
			var editorArea = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Canvas };
			_cardEditorHost.Dock = DockStyle.None;
			editorArea.Controls.Add(_cardEditorHost);
			editorArea.SizeChanged += LayoutCardEditor;
			Put(columns, editorArea, 1, 0, new Padding(8, 0, 12, 0));
			Put(columns, details, 2, 0);
			Put(page, columns, 0, 1);
			LayoutCardEditor(editorArea, EventArgs.Empty);
		}

		private static Control DeckIconRow(string glyph, Label label)
		{
			var row = Grid(2, 1);
			row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
			row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			var icon = new Label { Text = glyph, Font = DeckVisuals.IconFont, ForeColor = UiTheme.Accent, TextAlign = ContentAlignment.MiddleCenter };
			label.TextAlign = ContentAlignment.MiddleLeft;
			Put(row, icon, 0, 0);
			Put(row, label, 1, 0);
			return row;
		}

		private void LayoutDeckDetails(object sender, EventArgs args)
		{
			if (_scalingDeckDetails || sender is not TableLayoutPanel details) return;

			_scalingDeckDetails = true;
			try
			{
				var factor = DeckVisuals.LayoutFactor(details.Width, 245, DeviceDpi);
				var heightFactor = Math.Max(1f, details.ClientSize.Height * 96f / Math.Max(1, DeviceDpi) / 330);
				factor = Math.Min(factor, MathF.Floor(heightFactor * 10) / 10);
				var scale = DeviceDpi / 96f * factor;
				var available = Math.Max(0, details.ClientSize.Height - 175 * scale);
				SetRowHeight(details, 0, Math.Min(available, details.ClientSize.Width * .82f));
				SetRowHeight(details, 1, 42 * scale);
				SetRowHeight(details, 2, 30 * scale);
				SetRowHeight(details, 3, 56 * scale);
				SetRowHeight(details, 4, 42 * scale);
				if (_deckTitle is null || _deckMetadata is null || _deckSettingsButton is null) return;

				_deckTitle.Font = DeckVisuals.ScaledFont(UiTheme.Section, factor);
				_deckMetadata.Font = DeckVisuals.ScaledFont(UiTheme.Small, factor);
				WordCountLabel.Font = DeckVisuals.ScaledFont(UiTheme.Body, factor);
				_deckSettingsButton.Font = DeckVisuals.ScaledFont(UiTheme.Small, factor);
				ScaleIconRow(WordCountLabel.Parent, factor, scale);
				ScaleIconRow(_deckMetadata.Parent, factor, scale);
			}
			finally
			{
				_scalingDeckDetails = false;
			}
		}

		private static void ScaleIconRow(Control parent, float factor, float scale)
		{
			if (parent is not TableLayoutPanel row) return;

			if (Math.Abs(row.ColumnStyles[0].Width - 30 * scale) >= 1) row.ColumnStyles[0].Width = 30 * scale;
			row.GetControlFromPosition(0, 0).Font = DeckVisuals.ScaledFont(DeckVisuals.IconFont, factor);
		}

		private void LayoutCardEditor(object sender, EventArgs args)
		{
			if (sender is not Panel area) return;

			var factor = DeckVisuals.LayoutFactor(area.ClientSize.Width, 395, DeviceDpi);
			var heightFactor = Math.Max(1f, area.ClientSize.Height * 96f / Math.Max(1, DeviceDpi) / 280);
			factor = Math.Min(factor, MathF.Floor(heightFactor * 10) / 10);
			var scale = DeviceDpi / 96f * factor;
			var width = Math.Min(area.ClientSize.Width, (int)(345 * scale));
			var height = Math.Min(area.ClientSize.Height, (int)(260 * scale));
			_cardEditorHost.SetBounds((area.ClientSize.Width - width) / 2, 0, width, height);
			AddMoreInfoButton.Text = width < 340 * scale
				? "+ Detail"
				: "+ Add detail";
			if (_cardEditorHost.Controls[0] is not TableLayoutPanel card) return;

			card.SuspendLayout();
			try
			{
				SetRowHeight(card, 0, 23 * scale);
				SetRowHeight(card, 1, 42 * scale);
				SetRowHeight(card, 2, 23 * scale);
				SetRowHeight(card, 4, 42 * scale);
				var padding = new Padding((int)(16 * scale), (int)(14 * scale), (int)(16 * scale), (int)(13 * scale));
				if (card.Padding != padding) card.Padding = padding;
				WordToLearnLabel.Font = DeckVisuals.ScaledFont(UiTheme.Small, factor);
				TranslationsLabel.Font = WordToLearnLabel.Font;
				InputWordTextBox.Font = DeckVisuals.ScaledFont(UiTheme.Body, factor);
				TranslationsPanel.Font = InputWordTextBox.Font;
				AddDataButton.Font = DeckVisuals.ScaledFont(UiTheme.Small, factor);
				AddMoreInfoButton.Font = AddDataButton.Font;
				PinTranslationsButton.Font = AddDataButton.Font;
				foreach (var row in _rows.GetTranslationRows())
				{
					row.TextBox.Font = InputWordTextBox.Font;
					row.Combo.Font = AddDataButton.Font;
				}
			}
			finally
			{
				card.ResumeLayout(true);
			}

			_rows.Resize(this, EventArgs.Empty);
		}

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

			_deckTitle.Text = deck?.Name ?? Constants.ChooseDeck;
			_deckMetadata.Text = deck is null
				? "Create a deck to add cards"
				: $"{GetDeckLanguageName(deck.LanguageCode)}\n{AlgorithmPresentation.Find(deck.AlgorithmCode)?.DeckName ?? deck.AlgorithmCode}";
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
			_rows.SetLocked(_deckWorkspaceLocked);

			AddDataButton.Enabled = !_deckWorkspaceLocked && SelectedDeckId.HasValue;
			DictionariesListBox.Enabled = !_deckWorkspaceLocked;
			AddDictionaryButton.Enabled = !_deckWorkspaceLocked;
			_deckSettingsButton.Enabled = !_deckWorkspaceLocked && SelectedDeckId.HasValue;
			_settings.SetBusy(busy);
			if (!busy && _savedAnimation is null && _focusAfterCardSave)
			{
				_focusAfterCardSave = false;
				if (IsActive) InputWordTextBox.Focus();
			}
		}

		private async Task StartCardSavedAnimationAsync(string word)
		{
			if (IsDisposed || Disposing || !IsActive || !CardSavedAnimation.AnimationsEnabled) return;

			var page = this;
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
			SizeChanged -= OnSavedAnimationSizeChanged;
			animation?.Dispose();
			if (IsDisposed || Disposing) return;

			SetDeckWorkspaceBusy(_busy);
			if (!_busy && IsActive) InputWordTextBox.Focus();
		}

		public int? SelectedDeckId
		{
			get
			{
				return DictionariesListBox.SelectedItem is DictionaryDto dto
					? dto.Id
					: null;
			}
		}

		public void EnsureDeckSelected()
		{
			if (DictionariesListBox.Items.Count > 0 && DictionariesListBox.SelectedIndex < 0)
			{
				DictionariesListBox.SelectedIndex = 0;
			}
		}

		public void LoadDictionaries(IReadOnlyList<DictionaryDto> dictionaries)
		{
			if (DictionariesListBox.Items.Cast<DictionaryDto>().SequenceEqual(dictionaries)) return;

			var previousId = SelectedDeckId;
			var topIndex = DictionariesListBox.TopIndex;
			_refreshingDeckList = true;
			DictionariesListBox.BeginUpdate();
			try
			{
				var sameOrder = DictionariesListBox.Items.Cast<DictionaryDto>().Select(deck => deck.Id).SequenceEqual(dictionaries.Select(deck => deck.Id));
				if (sameOrder)
				{
					for (var index = 0; index < dictionaries.Count; index++)
					{
						if (!Equals(DictionariesListBox.Items[index], dictionaries[index])) DictionariesListBox.Items[index] = dictionaries[index];
					}
				}
				else
				{
					DictionariesListBox.Items.Clear();
					foreach (var dictionary in dictionaries)
					{
						DictionariesListBox.Items.Add(dictionary);
					}
				}

				if (DictionariesListBox.Items.Count > 0)
				{
					var selected = dictionaries.ToList().FindIndex(deck => deck.Id == previousId);
					DictionariesListBox.SelectedIndex = Math.Max(0, selected);
					DictionariesListBox.TopIndex = Math.Clamp(topIndex, 0, DictionariesListBox.Items.Count - 1);
				}
			}
			finally
			{
				_refreshingDeckList = false;
				ResizeDeckItems(DictionariesListBox, EventArgs.Empty);
				DictionariesListBox.EndUpdate();
			}

			DictionariesListBox_SelectedIndexChanged(this, EventArgs.Empty);
		}

		private void DictionariesListBox_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (_refreshingDeckList) return;

			var selected = SelectedDeck;
			_settings.Show(selected);
			UpdateDeckPreview(selected);
			if (selected is null)
			{
				WordCountLabel.Text = string.Empty;
				return;
			}

			var pluralSuffix = selected.WordCount == 1
				? ""
				: "s";

			WordCountLabel.Text = $"{selected.WordCount} card{pluralSuffix}";
		}

		public string InputWord => InputWordTextBox.Text.Trim();

		public bool ValidateAddWordInput()
		{
			_errors.Clear();

			if (string.IsNullOrWhiteSpace(InputWordTextBox.Text))
			{
				_errors.SetError(InputWordTextBox, string.Format(Constants.EmptyInput, InputWordTextBox.Tag));
				return false;
			}

			var rows = _rows.GetTranslationRows();
			var primaryRow = rows.FirstOrDefault(row => row.Kind == TranslationKind.Translation);

			if (!InputTranslations.Any(entry => entry.Kind == TranslationKind.Translation))
			{
				var target = primaryRow?.TextBox ?? rows.FirstOrDefault()?.TextBox;

				if (target is not null)
				{
					_errors.SetError(target, Constants.TranslationRequired);
				}

				return false;
			}

			return true;
		}

		public async Task ClearAddWordInputAsync()
		{
			var word = InputWordTextBox.Text;
			InputWordTextBox.Text = string.Empty;
			_errors.Clear();

			if (PinTranslationsButton.Checked)
			{
				_rows.ClearTexts();
			}
			else
			{
				_rows.Reset();
			}

			await StartCardSavedAnimationAsync(word);
			if (IsDisposed || Disposing) return;

			_focusAfterCardSave = true;
			if (!_busy) SetDeckWorkspaceBusy(false);
		}

		public void ShowAddingDictionaryError(string message)
		{
			_errors.SetError(AddDictionaryButton, message);
		}

		private void ApplyEditorTheme()
		{
			if (_cardEditorHost is null) return;

			var palette = CardStyle.Palette;
			WordToLearnLabel.ForeColor = palette.Label;
			TranslationsLabel.ForeColor = palette.Label;
			PinTranslationsButton.BackColor = palette.WordPaper;
			PinTranslationsButton.ForeColor = palette.WordInk;
			StyleEditorButton(AddMoreInfoButton);
			ApplyInputTheme(InputWordTextBox, palette.WordInk);
			foreach (var row in _rows.GetTranslationRows())
			{
				ApplyInputTheme(row.TextBox, palette.TranslationInk);
				row.Combo.BackColor = palette.Field;
				row.Combo.ForeColor = palette.WordInk;

			}

			_cardEditorHost.Invalidate(true);
		}

		private static void ApplyInputTheme(TextBox input, Color ink)
		{
			input.ForeColor = ink;
			input.BackColor = CardStyle.Palette.Field;
			if (input.Parent is DeckInputFrame frame) frame.Invalidate();
		}

		private static void StyleEditorButton(Button button)
		{
			button.EnabledChanged -= ColorEditorButton;
			button.EnabledChanged += ColorEditorButton;
			ColorEditorButton(button, EventArgs.Empty);
		}

		// The buttons are already styled by UiTheme; this only repaints them for the card theme.
		private static void ColorEditorButton(object sender, EventArgs args)
		{
			var button = (Button)sender;
			var old = CardStyle.Theme == CardTheme.Old;

			button.BackColor = old
				? Color.FromArgb(98, 74, 48)
				: button.Enabled ? UiTheme.Surface : UiTheme.Canvas;
			button.ForeColor = old
				? CardStyle.Palette.Field
				: button.Enabled ? UiTheme.Ink : UiTheme.Muted;
			button.FlatAppearance.BorderColor = old
				? CardStyle.Palette.Edge
				: UiTheme.Border;
			button.FlatAppearance.MouseOverBackColor = old
				? Color.FromArgb(118, 90, 58)
				: UiTheme.AlternateSurface;
			button.FlatAppearance.MouseDownBackColor = old
				? Color.FromArgb(76, 56, 36)
				: UiTheme.Selected;
		}
	}
}
