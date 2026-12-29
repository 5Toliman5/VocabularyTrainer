using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Features.Data;
using VocabularyTrainer.WinForms.Features.Decks;
using VocabularyTrainer.WinForms.Features.Themes;
using VocabularyTrainer.WinForms.Features.Training;
using VocabularyTrainer.WinForms.Features.Words;
using VocabularyTrainer.WinForms.Preferences;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	// Inside the namespace: VocabularyTrainer.Application, which the local client brings, would win otherwise.
	using Application = System.Windows.Forms.Application;

	// The window shell: navigation between the pages and what concerns all of them.
	public partial class MainForm : Form, IShellView
	{
		private readonly DeckColors _deckColors = new();
		private readonly WordDeletionPreference _wordDeletionPreference = new();
		private readonly TrainingPage _training;
		private readonly DecksPage _decks;
		private readonly MyWordsPage _myWords;
		private readonly AppearancePage _appearance;
		private readonly DataPage _data;
		private readonly PageControl[] _pages;
		private NavigationButton[] _navigationButtons;
		private bool _workspaceShown;
		private bool _pendingPageActivation;
		private bool _busy;

		public MainForm()
		{
			CardStyle.Theme = ThemePreference.Load(ThemePreference.Card, CardTheme.Old);
			InitializeComponent();

			_training = new TrainingPage(_deckColors);
			_decks = new DecksPage(_deckColors);
			_myWords = new MyWordsPage(_wordDeletionPreference);
			_appearance = new AppearancePage();
			_data = new DataPage(_wordDeletionPreference);
			// In the order of the tabs and of the navigation buttons.
			_pages = [_training, _decks, _myWords, _appearance, _data];

			InitializeWorkspace();
			_decks.InitializeRows();
			ResumeLayout(true);
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (_training.IsActive)
			{
				// A held key must not answer card after card.
				const long wasAlreadyDown = 1L << 30;
				if ((msg.LParam.ToInt64() & wasAlreadyDown) != 0 && TrainingPage.IsShortcut(keyData)) return true;

				if (_training.HandleShortcut(keyData)) return true;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		public ITrainingView TrainingView => _training;
		public IDecksView DecksView => _decks;
		public IAddCardView AddCardView => _decks;
		public IMyWordsView MyWordsView => _myWords;
		public IDataView DataView => _data;

		public void ShowError(string message) => Messages.ShowError(message);

		public void ShowInfo(string message) => Messages.ShowInfo(message);

		public bool Confirm(string message)
		{
			using var dialog = new ConfirmationDialog(Constants.ConfirmCaption, message, Constants.ConfirmAction);
			return dialog.ShowDialog(this) == DialogResult.OK;
		}

		public void RestartApplication() => Application.Restart();

		public void ShowDatabasePath(string path) => _data.ShowDatabasePath(path);

		public void SetCurrentUser(UserModel user)
		{
			_wordDeletionPreference.Load(user.Id);
			_data.ShowWordDeletionPreference();
		}

		public void LoadDictionaries(IReadOnlyList<DictionaryDto> dictionaries)
		{
			_deckColors.Reset();
			foreach (var dictionary in dictionaries)
			{
				if (dictionary.ColorRgb.HasValue) _deckColors.SetColor(dictionary.Id, dictionary.ColorRgb.Value);
			}

			_training.LoadDictionaries(dictionaries);
			_decks.LoadDictionaries(dictionaries);
			_myWords.LoadDictionaries(dictionaries);
		}

		public void SetBusy(bool busy)
		{
			if (IsDisposed) return;

			_busy = busy;
			_decks.SetBusy(busy);
			_training.SetBusy(busy);
			if (!busy && _pendingPageActivation)
			{
				_pendingPageActivation = false;
				UpdateNavigation();
			}
		}

		private void InitializeWorkspace()
		{
			var tabPages = MainTabControl.TabPages.Cast<TabPage>().ToArray();
			for (var index = 0; index < _pages.Length; index++)
			{
				tabPages[index].Controls.Add(_pages[index]);
			}

			// Laid out while still detached from the window, before the pages inherit its font.
			_training.BuildLayout();
			_decks.BuildLayout();
			_myWords.BuildLayout();
			_appearance.BuildLayout();
			_data.BuildLayout();

			var shell = PageControl.Grid(2, 1);
			shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
			shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			PageControl.Put(shell, BuildNavigation(), 0, 0);
			PageControl.Put(shell, MainTabControl, 1, 0);
			Controls.Add(shell);

			UiTheme.StyleControls(
				this,
				_pages.SelectMany(page => page.PrimaryButtons).ToList(),
				_pages.SelectMany(page => page.DangerButtons).ToList()
			);
			foreach (var page in _pages)
			{
				page.ApplyStyles();
			}

			_training.AddWordsRequested += (_, _) => Navigate(_decks);
			_myWords.AddWordsRequested += (_, _) => Navigate(_decks);
			_appearance.CardThemeChanged += (_, _) =>
			{
				_training.ApplyCardTheme();
				_decks.ApplyCardTheme();
			};

			UpdateNavigation();
			MainTabControl.SelectedIndexChanged += (_, _) => UpdateNavigation();
			Shown += OnWorkspaceShown;
		}

		private void Navigate(PageControl page)
		{
			// The new page paints control by control over the old one unless drawing waits until it is laid out.
			SetRedraw(false);
			try
			{
				MainTabControl.SelectedTab = (TabPage)page.Parent;
			}
			finally
			{
				SetRedraw(true);
				MainTabControl.Invalidate(true);
				MainTabControl.Update();
			}
		}

		private void SetRedraw(bool enabled)
		{
			const int setRedraw = 0x000B;
			if (!MainTabControl.IsHandleCreated) return;

			var message = Message.Create(MainTabControl.Handle, setRedraw, enabled ? 1 : 0, IntPtr.Zero);
			NativeWindow.FromHandle(MainTabControl.Handle)?.DefWndProc(ref message);
		}

		private Control BuildNavigation()
		{
			var navigation = PageControl.Stack(new RowStyle(SizeType.Absolute, 82), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 56));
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
			PageControl.Put(navigation, brand, 0, 0);

			var menu = PageControl.Stack(
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Absolute, 50),
				new RowStyle(SizeType.Percent, 100)
			);

			string[] glyphs = ["\uE8EC", "\uE8F1", "\uE8FD", "\uE790", "\uE74E"];
			_navigationButtons = _pages
				.Select((page, index) => new NavigationButton(page.Parent.Text, glyphs[index]))
				.ToArray();

			for (var index = 0; index < _navigationButtons.Length; index++)
			{
				var button = _navigationButtons[index];
				var target = _pages[index];
				button.Click += (_, _) => Navigate(target);
				button.TabIndex = index;

				// The data page sits apart, at the bottom.
				if (target != _data)
				{
					PageControl.Put(menu, button, 0, index, new Padding(0, 2, 0, 2));
				}
				else
				{
					PageControl.Put(navigation, button, 0, 2, new Padding(0, 4, 0, 4));
				}
			}

			PageControl.Put(navigation, menu, 0, 1);
			return navigation;
		}

		private void OnWorkspaceShown(object? sender, EventArgs args)
		{
			_workspaceShown = true;
			UpdateNavigation();
			_training.ShowTrainingIntroduction();
		}

		private void UpdateNavigation()
		{
			var selected = _pages.FirstOrDefault(page => page.IsActive);
			for (var index = 0; index < _navigationButtons.Length; index++)
			{
				_navigationButtons[index].SetSelected(_pages[index] == selected);
			}

			if (!_workspaceShown) return;
			if (selected != _training) _training.FinishAnimation();
			if (selected != _decks) _decks.FinishCardAnimation();
			if (_busy)
			{
				_pendingPageActivation = true;
				return;
			}

			selected?.OnPageActivated();
		}
	}
}
