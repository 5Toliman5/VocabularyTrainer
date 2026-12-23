using VocabularyTrainer.WinApp.View;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		private NavigationButton[] _navigationButtons;
		private bool _workspaceShown;
		private bool _pendingPageActivation;
		private bool _scalingDeckDetails;

		private void InitializeWorkspace()
		{
			BuildTrainingLayout();
			BuildDictionaryLayout();
			BuildWordsLayout();
			BuildAppearanceLayout();

			var shell = Grid(2, 1);
			shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
			shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(shell, BuildNavigation(), 0, 0);
			Put(shell, MainTabControl, 1, 0);
			Controls.Add(shell);

			UiTheme.StyleControls(
				this,
				[ShowNextButton, AddDataButton, UpdateDictionaryButton, AddDictionaryButton, MyWordsApplyButton],
				[DeleteWordButton, DeleteDictionaryButton, MyWordsDeleteButton]
			);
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
			StyleMyWordsGrid();
			ApplyTrainingButtonColors();
			ApplyEditorTheme();
			UpdateNavigation();
			MainTabControl.SelectedIndexChanged += (_, _) => UpdateNavigation();
			Shown += OnWorkspaceShown;
		}

		private Control BuildNavigation()
		{
			var navigation = Stack(new RowStyle(SizeType.Absolute, 82), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 56));
			navigation.BackColor = UiTheme.Surface;
			navigation.Padding = new Padding(12, 14, 12, 12);

			var brand = new Label
			{
				Text = Constants.AppBrand,
				Font = UiTheme.Section,
				ForeColor = UiTheme.Accent,
				TextAlign = ContentAlignment.MiddleLeft,
				Padding = new Padding(10, 0, 0, 0)
			};
			Put(navigation, brand, 0, 0);

			var menu = Stack(
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Percent, 100)
			);

			_navigationButtons = [
				new NavigationButton(TrainYourselfPage.Text, "\uE8EC"),
				new NavigationButton(Constants.MyDecks, "\uE8F1"),
				new NavigationButton(MyWordsPage.Text, "\uE8FD"),
				new NavigationButton(AppearancePage.Text, "\uE790"),
				new NavigationButton(UserPage.Text, "\uE77B")
			];

			for (var index = 0; index < _navigationButtons.Length; index++)
			{
				var button = _navigationButtons[index];
				var pages = NavigationPages();
				var targetPage = pages[index];
				button.Click += (_, _) => MainTabControl.SelectedTab = targetPage;
				button.TabIndex = index;

				if (targetPage != UserPage)
				{
					Put(menu, button, 0, index, new Padding(0, 2, 0, 2));
				}
				else
				{
					Put(navigation, button, 0, 2, new Padding(0, 4, 0, 4));
				}
			}

			Put(navigation, menu, 0, 1);
			return navigation;
		}

		private void OnWorkspaceShown(object sender, EventArgs args)
		{
			_workspaceShown = true;
			UpdateNavigation();
			ShowTrainingIntroduction();
		}

		private TabPage[] NavigationPages() => [TrainYourselfPage, MyDictionariesPage, MyWordsPage, AppearancePage, UserPage];

		private void UpdateNavigation()
		{
			var pages = NavigationPages();
			var index = Array.IndexOf(pages, MainTabControl.SelectedTab);
			for (var i = 0; i < _navigationButtons.Length; i++)
			{
				_navigationButtons[i].SetSelected(index == i);
			}

			if (!_workspaceShown) return;
			if (MainTabControl.SelectedTab != TrainYourselfPage) _trainingDeck.FinishAnimation();
			if (MainTabControl.SelectedTab != MyDictionariesPage && _savedAnimation is not null) FinishSavedAnimation();
			if (_trainingBusy)
			{
				_pendingPageActivation = true;
				return;
			}

			if (MainTabControl.SelectedTab == TrainYourselfPage)
			{
				TrainYourSelfPageEnter(this, EventArgs.Empty);
			}
			else if (MainTabControl.SelectedTab == MyDictionariesPage)
			{
				MyDictionariesPage_Enter(this, EventArgs.Empty);
			}
			else if (MainTabControl.SelectedTab == MyWordsPage)
			{
				MyWordsPage_Enter(this, EventArgs.Empty);
			}
			else if (MainTabControl.SelectedTab == UserPage)
			{
				AccountPageEntered?.Invoke(this, EventArgs.Empty);
			}
		}

		private void BuildTrainingLayout()
		{
			var page = PageLayout(TrainYourselfPage);
			page.Padding = new Padding(28, 22, 0, 22);
			var content = Stack(new RowStyle(SizeType.Absolute, 50), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 30), new RowStyle(SizeType.Absolute, 64));
			_trainingDeck = new FlashcardDeck(DisplayWordTextBox, DisplayTranslationTextBox);
			_trainingDeck.AnimationStateChanged += OnCardAnimationStateChanged;
			_trainingDeck.DeckClicked += ChooseTrainingDeck;
			_trainingDeck.CardMouseClick += OnTrainingCardMouseClick;
			_trainingDeck.CardMouseDoubleClick += OnTrainingCardMouseDoubleClick;
			_trainingDeck.DiscardDropped += OnDiscardDropped;
			_trainingDeck.DeleteDropped += OnDeleteDropped;

			var header = Grid(3, 1);
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			_chooseTrainingDeckButton = new DarkButton { Text = Constants.AllDecks, AccessibleName = "Choose training deck" };
			_chooseTrainingDeckButton.Click += ChooseTrainingDeck;
			_trainingAlgorithmButton = new DarkButton
			{
				Text = string.Format(Constants.TrainingAlgorithmLabel, Constants.TrainingAlgorithmMixed),
				AccessibleDescription = Constants.TrainingHelpTitle
			};
			_trainingAlgorithmButton.Click += ShowTrainingHelp;
			Put(header, _chooseTrainingDeckButton, 0, 0, new Padding(0, 0, 8, 6));
			Put(header, _trainingAlgorithmButton, 1, 0, new Padding(0, 0, 8, 6));
			Put(header, DeleteWordButton, 2, 0, new Padding(0, 0, 8, 6));
			_trainingStatus = new Label { ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleCenter, AccessibleName = "Training progress" };
			_addTrainingWordButton = new DarkButton { Text = "Add word" };
			_addTrainingWordButton.Click += (_, _) => MainTabControl.SelectedTab = MyDictionariesPage;
			_earlyPracticeButton = new DarkButton { Text = "Practice now", Visible = false };
			_earlyPracticeButton.Click += (_, _) => EarlyPracticeRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(_earlyPracticeButton, "Practice before the scheduled date. Correct answers keep the current schedule; Again resets it.");
			_toolTip.SetToolTip(_chooseTrainingDeckButton, "Choose which decks to train.");
			_toolTip.SetToolTip(_trainingAlgorithmButton, "Learn about the current algorithm, ratings and controls.");
			_toolTip.SetToolTip(ShowTranslationButton, "Reveal the answer without recording a grade.");
			_toolTip.SetToolTip(ShowNextButton, "Remembered correctly. Drag to Discard to record the highest available grade.");
			_toolTip.SetToolTip(DeleteWordButton, "Permanently delete this word and its training history.");

			_reviewActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
			foreach (var button in new[] { ShowTranslationButton, _againButton, _hardButton, ShowNextButton, _easyButton, _earlyPracticeButton, _addTrainingWordButton })
			{
				button.Size = new Size(128, 42);
				button.Margin = new Padding(4, 10, 4, 0);
				_reviewActions.Controls.Add(button);
			}

			_reviewActions.SizeChanged += (_, _) => ResizeReviewActions();
			Put(content, header, 0, 0, new Padding(0, 0, 28, 0));
			Put(content, _trainingDeck, 0, 1, new Padding(0, 0, 0, 6));
			Put(content, _trainingStatus, 0, 2, new Padding(0, 0, 28, 0));
			Put(content, _reviewActions, 0, 3, new Padding(0, 0, 28, 0));
			Put(page, content, 0, 1);
		}

		private void BuildDictionaryLayout()
		{
			var page = PageLayout(MyDictionariesPage);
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

		private static void SetRowHeight(TableLayoutPanel panel, int index, float height)
		{
			if (Math.Abs(panel.RowStyles[index].Height - height) >= 1) panel.RowStyles[index].Height = height;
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
				foreach (var row in GetTranslationRows())
				{
					row.TextBox.Font = InputWordTextBox.Font;
					row.Combo.Font = AddDataButton.Font;
				}
			}
			finally
			{
				card.ResumeLayout(true);
			}

			ResizeTranslationRows(this, EventArgs.Empty);
		}

		private void BuildWordsLayout()
		{
			var page = PageLayout(MyWordsPage);
			var originalTitle = page.GetControlFromPosition(0, 0);
			page.Controls.Remove(originalTitle);
			originalTitle.Dispose();
			page.RowStyles[0].Height = 75;
			var heading = Stack(new RowStyle(SizeType.Absolute, 37), new RowStyle(SizeType.Percent, 100));
			var title = new Label { Text = "My words", Font = UiTheme.Heading, ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft };
			var subtitle = new Label { Text = "Your vocabulary, ready to explore", Font = UiTheme.Small, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleLeft };
			Put(heading, title, 0, 0);
			Put(heading, subtitle, 0, 1);
			Put(page, heading, 0, 0);
			var body = Stack(new RowStyle(SizeType.Absolute, 108), new RowStyle(SizeType.Absolute, 0), new RowStyle(SizeType.Absolute, 0), new RowStyle(SizeType.Absolute, 0), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 54));
			_updateMyWordsAuxiliaryRows = () =>
			{
				var scale = DeviceDpi / 96f;
				body.RowStyles[1].Height = _myWordsActiveFilters.Controls.Count > 0 ? 38 * scale : 0;
				body.RowStyles[2].Height = !string.IsNullOrEmpty(_myWordsFilterHint.Text) ? 28 * scale : 0;
				body.RowStyles[3].Height = !string.IsNullOrEmpty(_myWordsStatus.Text) || _retryMyWords.Visible ? 32 * scale : 0;
			};
			var filters = Stack(new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Absolute, 0));
			filters.BackColor = UiTheme.Surface;
			filters.Padding = new Padding(12, 5, 12, 5);

			var search = Grid(4, 1);
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
			search.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			MyWordsDictionaryCombo.AccessibleName = "Filter by deck";
			MyWordsLanguageCombo.AccessibleName = "Filter by language";
			MyWordsSearchBox.AccessibleName = "Search words and translations";
			MyWordsDateFromPicker.AccessibleName = "Added from date";
			MyWordsDateToPicker.AccessibleName = "Added to date";
			Put(search, MyWordsSearchBox, 0, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsDictionaryCombo, 1, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsLanguageCombo, 2, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsApplyButton, 3, 0, new Padding(0, 4, 0, 4));

			var dates = Grid(5, 1);
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			dates.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			FieldLabel(MyWordsFromLabel);
			FieldLabel(MyWordsToLabel);
			Put(dates, MyWordsFromLabel, 0, 0, new Padding(0, 0, 8, 0));
			Put(dates, MyWordsDateFromPicker, 1, 0, new Padding(0, 10, 8, 0));
			Put(dates, MyWordsToLabel, 2, 0, new Padding(8, 0, 8, 0));
			Put(dates, MyWordsDateToPicker, 3, 0, new Padding(0, 10, 0, 0));
			Put(dates, _myWordsDateError, 4, 0, new Padding(8, 0, 0, 0));
			var filterActions = Grid(5, 1);
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
			filterActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
			filterActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			var toggleDates = new DarkButton { Text = "Filters ▾", AccessibleName = "Show date filters", AccessibleDescription = "Date filters are collapsed." };
			var addWords = new DarkButton { Text = "Add words" };
			addWords.Click += (_, _) => MainTabControl.SelectedTab = MyDictionariesPage;
			_setMyWordsDatesExpanded = expanded =>
			{
				var scale = DeviceDpi / 96f;
				filters.RowStyles[2].Height = expanded ? 48 * scale : 0;
				body.RowStyles[0].Height = (expanded ? 156 : 108) * scale;
				toggleDates.Text = expanded ? "Filters ▴" : "Filters ▾";
				toggleDates.AccessibleName = expanded ? "Hide date filters" : "Show date filters";
				toggleDates.AccessibleDescription = expanded ? "Date filters are expanded." : "Date filters are collapsed.";
				dates.Visible = expanded;
			};
			toggleDates.Click += (_, _) => _setMyWordsDatesExpanded(filters.RowStyles[2].Height == 0);
			Put(filterActions, toggleDates, 0, 0, new Padding(0, 4, 8, 4));
			Put(filterActions, _myWordsQuickDates, 1, 0, new Padding(0, 9, 8, 0));
			Put(filterActions, addWords, 3, 0, new Padding(0, 4, 8, 4));
			Put(filterActions, MyWordsResetButton, 4, 0, new Padding(0, 4, 0, 4));
			Put(filters, search, 0, 0);
			Put(filters, filterActions, 0, 1);
			Put(filters, dates, 0, 2);
			dates.Visible = false;

			var footer = Grid(3, 1);
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
			footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			MyWordsPageLabel.TextAlign = ContentAlignment.MiddleLeft;
			Put(footer, MyWordsPageLabel, 0, 0, new Padding(4, 7, 4, 5));
			Put(footer, _loadMoreWordsButton, 1, 0, new Padding(8, 8, 0, 5));
			Put(footer, _openWordDetails, 2, 0, new Padding(8, 8, 0, 5));

			var details = Stack(new RowStyle(SizeType.Absolute, 38), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 50));
			details.BackColor = UiTheme.Surface;
			details.Padding = new Padding(14);
			var detailsTitle = new Label { Text = "Word details", Font = UiTheme.Section, ForeColor = UiTheme.Ink, Dock = DockStyle.Fill };
			var detailsHeader = Grid(2, 1);
			detailsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			detailsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			detailsHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(detailsHeader, detailsTitle, 0, 0);
			Put(detailsHeader, _retryWordDetails, 1, 0);
			var detailActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
			_editWordButton.Size = new Size(90, 38);
			MyWordsDeleteButton.Size = new Size(122, 38);
			detailActions.Controls.AddRange([_editWordButton, MyWordsDeleteButton]);
			Put(details, detailsHeader, 0, 0);
			Put(details, _myWordsDetails, 0, 1);
			Put(details, detailActions, 0, 2);

			_myWordsDetailsPanel = details;
			var content = Grid(2, 1);
			content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
			content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			_myWordsDetailsHost = new Panel { Dock = DockStyle.Fill };
			_myWordsDetailsHost.Controls.Add(details);
			Put(content, MyWordsGrid, 0, 0);
			Put(content, _myWordsDetailsHost, 1, 0, new Padding(8, 0, 0, 0));
			content.SizeChanged += (_, _) => AdjustWordsLayout(content);
			var status = Grid(2, 1);
			status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			status.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
			status.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(status, _myWordsStatus, 0, 0);
			Put(status, _retryMyWords, 1, 0);
			Put(body, filters, 0, 0);
			Put(body, _myWordsActiveFilters, 0, 1);
			Put(body, _myWordsFilterHint, 0, 2);
			Put(body, status, 0, 3);
			Put(body, content, 0, 4, new Padding(0, 4, 0, 0));
			Put(body, footer, 0, 5);
			Put(page, body, 0, 1);
		}

		private void AdjustWordsLayout(TableLayoutPanel content)
		{
			var compact = content.Width * 96 / Math.Max(1, content.DeviceDpi) < 800;
			if (_myWordsCompact == compact) return;

			_myWordsCompact = compact;
			_openWordDetails.Visible = compact;
			_myWordsDetailsHost.Visible = !compact;
			content.ColumnStyles[1].Width = compact ? 0 : 280 * content.DeviceDpi / 96f;
		}

		private static TableLayoutPanel PageLayout(TabPage page)
		{
			page.BackColor = UiTheme.Canvas;
			var layout = Stack(new RowStyle(SizeType.Absolute, 55), new RowStyle(SizeType.Percent, 100));
			layout.Padding = new Padding(28, 22, 28, 22);
			var title = new Label { Text = page.Text, Font = UiTheme.Heading, ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft };
			Put(layout, title, 0, 0, new Padding(0, 0, 0, 9));
			page.Controls.Add(layout);
			return layout;
		}

		private static TableLayoutPanel Grid(int columns, int rows)
		{
			return new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = columns,
				RowCount = rows,
				Margin = Padding.Empty,
				GrowStyle = TableLayoutPanelGrowStyle.FixedSize
			};
		}

		private static TableLayoutPanel Stack(params RowStyle[] rows)
		{
			var layout = Grid(1, rows.Length);
			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			foreach (var row in rows)
			{
				layout.RowStyles.Add(row);
			}

			return layout;
		}

		private static void Put(TableLayoutPanel layout, Control control, int column, int row, Padding margin = default)
		{
			control.Dock = DockStyle.Fill;
			control.Margin = margin;
			layout.Controls.Add(control, column, row);
		}

		private static void FieldLabel(Label label)
		{
			label.Font = UiTheme.Small;
			label.ForeColor = UiTheme.Muted;
			label.TextAlign = ContentAlignment.MiddleLeft;
			label.AutoSize = true;
		}

		private static void PutField(TableLayoutPanel layout, Label label, Control input, int row)
		{
			FieldLabel(label);
			input.AccessibleName = label.Text;
			Put(layout, label, 0, row);
			Put(layout, input, 0, row + 1, new Padding(0, 4, 0, 8));
		}
	}
}
