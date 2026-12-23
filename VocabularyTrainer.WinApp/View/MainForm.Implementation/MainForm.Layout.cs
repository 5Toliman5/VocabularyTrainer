using VocabularyTrainer.WinApp.View;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		private NavigationButton[] _navigationButtons;
		private bool _workspaceShown;
		private bool _pendingPageActivation;

		private void InitializeWorkspace()
		{
			BuildTrainingLayout();
			BuildAddWordLayout();
			BuildDictionaryLayout();
			BuildWordsLayout();

			var shell = Grid(2, 1);
			shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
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
				new RowStyle(SizeType.Percent, 100)
			);

			_navigationButtons = [
				new NavigationButton(TrainYourselfPage.Text, "\uE8EC"),
				new NavigationButton(AddNewWordsPage.Text, "\uE710"),
				new NavigationButton(MyDictionariesPage.Text, "\uE8F1"),
				new NavigationButton(MyWordsPage.Text, "\uE8FD"),
				new NavigationButton(UserPage.Text, "\uE77B")
			];

			for (var index = 0; index < _navigationButtons.Length; index++)
			{
				var button = _navigationButtons[index];
				var pageIndex = index;
				button.Click += (_, _) => MainTabControl.SelectedIndex = pageIndex;
				button.TabIndex = index;

				if (index < 4)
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
		}

		private void UpdateNavigation()
		{
			var index = MainTabControl.SelectedIndex;
			for (var i = 0; i < _navigationButtons.Length; i++)
			{
				_navigationButtons[i].SetSelected(index == i);
			}

			if (!_workspaceShown) return;
			if (MainTabControl.SelectedTab != TrainYourselfPage) _trainingDeck.FinishAnimation();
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
			var content = Stack(new RowStyle(SizeType.Absolute, 50), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 64));
			_trainingDeck = new FlashcardDeck(DisplayWordTextBox, DisplayTranslationTextBox);
			_trainingDeck.AnimationStateChanged += OnCardAnimationStateChanged;
			_trainingDeck.DeckClicked += ChooseTrainingDeck;
			_trainingDeck.CardMouseClick += OnTrainingCardMouseClick;
			_trainingDeck.CardMouseDoubleClick += OnTrainingCardMouseDoubleClick;
			_trainingDeck.DiscardDropped += OnDiscardDropped;
			_trainingDeck.DeleteDropped += OnDeleteDropped;

			var header = Grid(3, 1);
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
			header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(header, DeleteWordButton, 1, 0, new Padding(0, 0, 0, 6));

			_reviewActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
			foreach (var button in new[] { ShowTranslationButton, _hardButton, ShowNextButton, _easyButton })
			{
				button.Size = new Size(128, 42);
				button.Margin = new Padding(4, 10, 4, 0);
				_reviewActions.Controls.Add(button);
			}

			_reviewActions.SizeChanged += (_, _) => ResizeReviewActions();
			Put(content, header, 0, 0, new Padding(0, 0, 28, 0));
			Put(content, _trainingDeck, 0, 1, new Padding(0, 0, 0, 6));
			Put(content, _reviewActions, 0, 2, new Padding(0, 0, 28, 0));
			Put(page, content, 0, 1);
		}

		private void BuildAddWordLayout()
		{
			var page = PageLayout(AddNewWordsPage);
			var card = Stack(
				new RowStyle(SizeType.Absolute, 24), new RowStyle(SizeType.Absolute, 36),
				new RowStyle(SizeType.Absolute, 24), new RowStyle(SizeType.Absolute, 38),
				new RowStyle(SizeType.Absolute, 38), new RowStyle(SizeType.Percent, 100),
				new RowStyle(SizeType.Absolute, 46)
			);
			card.BackColor = UiTheme.Surface;
			card.Padding = new Padding(20);
			PutField(card, DictionaryAddingLabel, DictionaryAddingComboBox, 0);
			PutField(card, WordToLearnLabel, InputWordTextBox, 2);

			var translationActions = Grid(3, 1);
			translationActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			translationActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
			translationActions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
			translationActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			FieldLabel(TranslationsLabel);
			Put(translationActions, TranslationsLabel, 0, 0);
			Put(translationActions, AddMoreInfoButton, 1, 0, new Padding(0, 3, 8, 3));
			Put(translationActions, PinTranslationsButton, 2, 0);
			Put(card, translationActions, 0, 4);
			Put(card, TranslationsPanel, 0, 5, new Padding(0, 8, 0, 12));
			AddDataButton.Size = new Size(160, 42);
			AddDataButton.Anchor = AnchorStyles.Right;
			card.Controls.Add(AddDataButton, 0, 6);
			Put(page, card, 0, 1);
		}

		private void BuildDictionaryLayout()
		{
			var page = PageLayout(MyDictionariesPage);
			var columns = Grid(2, 1);
			columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
			columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
			columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

			var list = Stack(new RowStyle(SizeType.Absolute, 46), new RowStyle(SizeType.Percent, 100));
			list.BackColor = UiTheme.Surface;
			list.Padding = new Padding(18);
			Put(list, AddDictionaryButton, 0, 0, new Padding(0, 0, 0, 8));
			Put(list, DictionariesListBox, 0, 1);

			var details = Stack(
				new RowStyle(SizeType.Absolute, 26), new RowStyle(SizeType.Absolute, 44),
				new RowStyle(SizeType.Absolute, 26), new RowStyle(SizeType.Absolute, 44),
				new RowStyle(SizeType.Absolute, 26), new RowStyle(SizeType.Absolute, 44),
				new RowStyle(SizeType.Absolute, 36), new RowStyle(SizeType.Absolute, 48),
				new RowStyle(SizeType.Percent, 100)
			);
			details.BackColor = UiTheme.Surface;
			details.Padding = new Padding(24);
			PutField(details, DictNameLabel, DictionaryNameInputTextBox, 0);
			PutField(details, DictLanguageLabel, LanguageComboBox, 2);
			PutField(details, DictAlgorithmLabel, MyDictionariesAlgorithmComboBox, 4);
			WordCountLabel.ForeColor = UiTheme.Muted;
			Put(details, WordCountLabel, 0, 6);

			var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
			UpdateDictionaryButton.Size = DeleteDictionaryButton.Size = new Size(108, 38);
			actions.Controls.AddRange([UpdateDictionaryButton, DeleteDictionaryButton]);
			Put(details, actions, 0, 7);
			Put(columns, list, 0, 0, new Padding(0, 0, 9, 0));
			Put(columns, details, 1, 0, new Padding(9, 0, 0, 0));
			Put(page, columns, 0, 1);
		}

		private void BuildWordsLayout()
		{
			var page = PageLayout(MyWordsPage);
			var body = Stack(new RowStyle(SizeType.Absolute, 108), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 54));
			var filters = Stack(new RowStyle(SizeType.Percent, 50), new RowStyle(SizeType.Percent, 50));
			filters.BackColor = UiTheme.Surface;
			filters.Padding = new Padding(12, 5, 12, 5);

			var search = Grid(4, 1);
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
			search.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
			search.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			MyWordsDictionaryCombo.AccessibleName = "Filter by deck";
			MyWordsLanguageCombo.AccessibleName = "Filter by language";
			Put(search, MyWordsDictionaryCombo, 0, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsLanguageCombo, 1, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsSearchBox, 2, 0, new Padding(0, 9, 10, 0));
			Put(search, MyWordsApplyButton, 3, 0, new Padding(0, 4, 0, 4));

			var dates = Grid(6, 1);
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			dates.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
			dates.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			FieldLabel(MyWordsFromLabel);
			FieldLabel(MyWordsToLabel);
			Put(dates, MyWordsFromLabel, 0, 0, new Padding(0, 0, 8, 0));
			Put(dates, MyWordsDateFromPicker, 1, 0, new Padding(0, 10, 8, 0));
			Put(dates, MyWordsToLabel, 2, 0, new Padding(8, 0, 8, 0));
			Put(dates, MyWordsDateToPicker, 3, 0, new Padding(0, 10, 0, 0));
			Put(dates, MyWordsResetButton, 5, 0, new Padding(0, 4, 0, 4));
			Put(filters, search, 0, 0);
			Put(filters, dates, 0, 1);

			var footer = Grid(5, 1);
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 146));
			footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			Put(footer, MyWordsPrevButton, 0, 0, new Padding(0, 8, 0, 5));
			Put(footer, MyWordsPageLabel, 1, 0, new Padding(4, 7, 4, 5));
			Put(footer, MyWordsNextButton, 2, 0, new Padding(0, 8, 0, 5));
			Put(footer, _editWordButton, 3, 0, new Padding(12, 8, 0, 5));
			Put(footer, MyWordsDeleteButton, 4, 0, new Padding(8, 8, 0, 5));
			Put(body, filters, 0, 0);
			Put(body, MyWordsGrid, 0, 1, new Padding(0, 14, 0, 0));
			Put(body, footer, 0, 2);
			Put(page, body, 0, 1);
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
