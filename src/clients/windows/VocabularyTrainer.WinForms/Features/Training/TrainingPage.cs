using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Features.Training.Table;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training
{
	internal sealed class TrainingPage : PageControl, ITrainingView
	{
		private readonly DeckColors _deckColors;
		private readonly TrainingTextBox DisplayWordTextBox = new() { Name = nameof(DisplayWordTextBox) };
		private readonly TrainingTextBox DisplayTranslationTextBox = new() { Name = nameof(DisplayTranslationTextBox) };
		private readonly DarkButton ShowTranslationButton = new() { Name = nameof(ShowTranslationButton), Text = Constants.ShowFlashcardTranslation };
		private readonly DarkButton ShowNextButton = new() { Name = nameof(ShowNextButton), Text = Constants.DefaultShowNextButtonText };
		private readonly DarkButton DeleteWordButton = new() { Name = nameof(DeleteWordButton), Text = Constants.DeleteWordButton, Enabled = false };

		public TrainingPage(DeckColors deckColors)
		{
			_deckColors = deckColors;
			DisplayWordTextBox.KeyDown += TextBox_SwitchFocus;
			DisplayTranslationTextBox.KeyDown += TextBox_SwitchFocus;
			ShowTranslationButton.Click += ShowTranslation;
			ShowNextButton.Click += ShowNextWord;
			DeleteWordButton.Click += DeleteWord;
			InitializeGradeButtons();
		}

		// The Constants.AddWord shortcut of an empty table.
		public event EventHandler? AddWordsRequested;

		public override IReadOnlyList<Button> PrimaryButtons => [ShowNextButton];

		public override void ApplyStyles() => ApplyTrainingButtonColors();

		public override void OnPageActivated() => TrainingPageEntered?.Invoke(this, EventArgs.Empty);

		public void FinishAnimation() => _trainingDeck.FinishAnimation();

		public void ApplyCardTheme() => _trainingDeck.ApplyTheme();

		public event EventHandler<ReviewGrade>? GradeRequested;

		public event EventHandler? DiscardRequested;

		public event EventHandler? EarlyPracticeRequested;

		public event EventHandler? UndoRequested;

		public event EventHandler? TrainingPageEntered;

		public event EventHandler<int?>? TrainingDictionaryChanged;

		public event EventHandler? ShowNextWordRequested;

		public event EventHandler? ShowTranslationRequested;

		public event EventHandler? DeleteWordRequested;

		private DarkButton _againButton;

		private DarkButton _hardButton;

		private DarkButton _easyButton;

		private FlashcardDeck _trainingDeck;

		private FlowLayoutPanel _reviewActions;

		private DarkButton _undoButton;

		private bool _undoAvailable;

		private TrainingStatus? _todayStatus;

		private bool _todayHasSchedule;

		private Button _trainingAlgorithmButton;

		private Button _addTrainingWordButton;

		private Button _earlyPracticeButton;

		private Label _trainingStatus;

		private Label _cardGestureHint;

		private int _sessionReviewed;

		private int _batchRemaining;

		private IReadOnlyList<DictionaryDto> _trainingDictionaries = [];

		private IReadOnlyList<DeckChoice> _deckChoices = [new(null, Constants.AllDecks, Constants.CardCountText(0), UiTheme.Primary, 0)];

		private int? _selectedTrainingDeckId;

		private IReadOnlyList<ReviewGrade> _availableGrades = [];

		private bool _hasTrainingWord;

		private bool _translationRevealed;

		private bool _focusAfterFlip;

		private bool _trainingBusy;

		private string? _currentAlgorithmCode;

		private string? _currentWordDictionary;

		private bool _earlyPracticeAvailable;

		private bool _trainingQueueEmpty;

		private DateTime? _nextTrainingDueUtc;

		private System.Windows.Forms.Timer? _nextTrainingDueTimer;

		public void BuildLayout()
		{
			var page = PageLayout(Constants.TrainingTitle);
			page.Padding = new Padding(28, 22, 0, 22);
			var content = Stack(new RowStyle(SizeType.Absolute, 50), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 28), new RowStyle(SizeType.Absolute, 30), new RowStyle(SizeType.Absolute, 64));
			_trainingDeck = new FlashcardDeck(DisplayWordTextBox, DisplayTranslationTextBox);
			_trainingDeck.AnimationStateChanged += OnCardAnimationStateChanged;
			_trainingDeck.DeckClicked += ChooseTrainingDeck;
			_trainingDeck.CardMouseClick += OnTrainingCardMouseClick;
			_trainingDeck.CardMouseDoubleClick += OnTrainingCardMouseDoubleClick;
			_trainingDeck.DiscardDropped += OnDiscardDropped;
			_trainingDeck.DeleteDropped += OnDeleteDropped;

			var header = Grid(3, 1);
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
			header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
			_trainingAlgorithmButton = new DarkButton
			{
				Text = string.Format(Constants.TrainingAlgorithmLabel, Constants.TrainingAlgorithmMixed),
				AccessibleDescription = Constants.TrainingHelpTitle
			};
			_trainingAlgorithmButton.Click += ShowTrainingHelp;
			Put(header, _trainingAlgorithmButton, 0, 0, new Padding(0, 0, 0, 10));
			Put(header, DeleteWordButton, 2, 0, new Padding(0, 0, 0, 10));
			_undoButton = new DarkButton { Text = Constants.UndoAnswer, Visible = false, Shortcut = "←" };
			ShowTranslationButton.Shortcut = "↑";
			DeleteWordButton.Shortcut = Constants.DeleteKey;
			_undoButton.Click += (_, _) => UndoRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(_undoButton, Constants.UndoAnswerHint);
			_trainingStatus = new Label { ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleCenter, AccessibleName = Constants.TrainingProgress };
			_cardGestureHint = new Label { Name = "CardGestureHint", Text = Constants.CardGestureHint, ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, Visible = false };
			_toolTip.SetToolTip(_cardGestureHint, Constants.CardGestureHint);
			_addTrainingWordButton = new DarkButton { Text = Constants.AddWord };
			_addTrainingWordButton.Click += (_, _) => AddWordsRequested?.Invoke(this, EventArgs.Empty);
			_earlyPracticeButton = new DarkButton { Text = Constants.PracticeNow, Visible = false };
			_earlyPracticeButton.Click += (_, _) => EarlyPracticeRequested?.Invoke(this, EventArgs.Empty);
			_toolTip.SetToolTip(_earlyPracticeButton, Constants.PracticeNowHint);
			_toolTip.SetToolTip(_trainingAlgorithmButton, Constants.AlgorithmHelpHint);
			_toolTip.SetToolTip(ShowTranslationButton, Constants.RevealHint);
			_toolTip.SetToolTip(_addTrainingWordButton, Constants.AddWord);
			_toolTip.SetToolTip(ShowNextButton, Constants.RememberedHint);
			_toolTip.SetToolTip(DeleteWordButton, Constants.DeleteWordHint);

			_reviewActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
			foreach (var button in new[] { _undoButton, ShowTranslationButton, _againButton, _hardButton, ShowNextButton, _easyButton, _earlyPracticeButton, _addTrainingWordButton })
			{
				button.Size = new Size(128, 42);
				button.Margin = new Padding(4, 10, 4, 0);
				_reviewActions.Controls.Add(button);
			}

			_reviewActions.SizeChanged += (_, _) => ResizeReviewActions();
			Put(content, header, 0, 0, new Padding(0, 0, 28, 0));
			Put(content, _trainingDeck, 0, 1, new Padding(0, 0, 0, 6));
			Put(content, _cardGestureHint, 0, 2, new Padding(0, 0, 28, 0));
			Put(content, _trainingStatus, 0, 3, new Padding(0, 0, 28, 0));
			Put(content, _reviewActions, 0, 4, new Padding(0, 0, 28, 0));
			Put(page, content, 0, 1);
		}

		private void InitializeGradeButtons()
		{
			_againButton = CreateGradeButton(Constants.AgainGrade, Constants.AgainHint, ReviewGrade.Again);
			_hardButton = CreateGradeButton(Constants.HardGrade, Constants.HardHint, ReviewGrade.Hard);
			_easyButton = CreateGradeButton(Constants.EasyGrade, Constants.EasyHint, ReviewGrade.Easy);

			SetGrades([]);
		}

		private DarkButton CreateGradeButton(string text, string hint, ReviewGrade grade)
		{
			var button = new DarkButton { Text = text, AccessibleDescription = hint, Shortcut = ShortcutOf(grade) };
			_toolTip.SetToolTip(button, hint);

			button.Click += (_, _) => GradeRequested?.Invoke(this, grade);

			return button;
		}

		// The arrows cover the usual answers; the rarer grades keep their numbers.
		private static string ShortcutOf(ReviewGrade grade) => grade switch
		{
			ReviewGrade.Again => "↓",
			ReviewGrade.Hard => "2",
			ReviewGrade.Good => "→",
			_ => "4"
		};

		public void SetGrades(IReadOnlyList<ReviewGrade> grades)
		{
			_availableGrades = grades;
			UpdateTrainingActions();
		}

		public void SetTrainingAlgorithm(string? algorithmCode)
		{
			_currentAlgorithmCode = algorithmCode;
			UpdateTrainingActions();
		}

		public void SetEarlyPracticeAvailable(bool available)
		{
			_earlyPracticeAvailable = available;
			UpdateTrainingActions();
		}

		public void SetNextTrainingDue(DateTime? dueAt)
		{
			_nextTrainingDueUtc = dueAt.HasValue
				? dueAt.Value.ToUniversalTime()
				: null;
			ScheduleNextTrainingDue();
			UpdateTrainingActions();
		}

		public void SetTrainingQueueEmpty(bool empty)
		{
			_trainingQueueEmpty = empty;
			UpdateTrainingActions();
		}

		private void ScheduleNextTrainingDue()
		{
			_nextTrainingDueTimer?.Stop();
			if (!_nextTrainingDueUtc.HasValue) return;

			var remaining = (_nextTrainingDueUtc.Value - DateTime.UtcNow).TotalMilliseconds;
			if (remaining <= 0) return;

			if (_nextTrainingDueTimer is null)
			{
				_nextTrainingDueTimer = new System.Windows.Forms.Timer(components);
				_nextTrainingDueTimer.Tick += OnNextTrainingDueTimer;
			}

			_nextTrainingDueTimer.Interval = (int)Math.Clamp(Math.Ceiling(remaining), 1, 60000);
			_nextTrainingDueTimer.Start();
		}

		private void OnNextTrainingDueTimer(object? sender, EventArgs e)
		{
			ScheduleNextTrainingDue();
			UpdateTrainingActions();
		}

		private bool ShouldShowNextAction()
		{
			if (_hasTrainingWord) return !_translationRevealed || _availableGrades.Contains(ReviewGrade.Good);
			if (!_trainingQueueEmpty || _trainingDeck?.HasDiscard == true) return true;

			return _nextTrainingDueUtc.HasValue && _nextTrainingDueUtc.Value <= DateTime.UtcNow;
		}

		private void UpdateTrainingActions()
		{
			if (_cardGestureHint is not null) _cardGestureHint.Visible = _hasTrainingWord;
			var ready = !_trainingBusy && _trainingDeck?.IsAnimating != true;
			_againButton.Visible = _translationRevealed && _availableGrades.Contains(ReviewGrade.Again);
			_hardButton.Visible = _translationRevealed && _availableGrades.Contains(ReviewGrade.Hard);
			_easyButton.Visible = _translationRevealed && _availableGrades.Contains(ReviewGrade.Easy);
			_againButton.Enabled = _hardButton.Enabled = _easyButton.Enabled = ready && _hasTrainingWord && _translationRevealed;
			_trainingDeck?.SetDeckSelectionEnabled(ready);
			if (_undoButton is not null)
			{
				_undoButton.Visible = _undoAvailable;
				_undoButton.Enabled = ready;
			}
			DeleteWordButton.Enabled = ready && _hasTrainingWord;
			ShowTranslationButton.Enabled = ready && _hasTrainingWord;
			ShowTranslationButton.Visible = _hasTrainingWord;
			ShowNextButton.Enabled = ready && (!_hasTrainingWord || (!_translationRevealed && _availableGrades.Count > 0) || (_translationRevealed && _availableGrades.Contains(ReviewGrade.Good)));
			ShowNextButton.Visible = ShouldShowNextAction();
			var algorithm = AlgorithmPresentation.Find(_currentAlgorithmCode);
			_againButton.Text = algorithm?.AgainLabel ?? Constants.AgainGrade;
			if (_hasTrainingWord)
			{
				ShowNextButton.Text = !_translationRevealed
					? Constants.IRemember
					: algorithm?.GoodLabel ?? Constants.GoodGrade;
				var hint = !_translationRevealed
					? Constants.HighestGradeHint
					: Constants.RecordGradeHint;
				_toolTip.SetToolTip(ShowNextButton, hint);
				ShowNextButton.AccessibleDescription = hint;
			}
			else
			{
				_toolTip.SetToolTip(ShowNextButton, Constants.RefreshHint);
				ShowNextButton.AccessibleDescription = Constants.CheckWordsHint;
			}

			ShowNextButton.Shortcut = ShortcutOf(ReviewGrade.Good);

			ShowTranslationButton.Text = _translationRevealed && _trainingDeck?.ShowingTranslation == true
				? Constants.ShowFlashcardWord
				: Constants.ShowFlashcardTranslation;

			if (_addTrainingWordButton is not null) _addTrainingWordButton.Visible = !_hasTrainingWord;
			if (_earlyPracticeButton is not null)
			{
				_earlyPracticeButton.Visible = !_hasTrainingWord && _earlyPracticeAvailable;
				_earlyPracticeButton.Enabled = ready;
			}
			UpdateTrainingStatus();
			UpdateTrainingAlgorithmIndicator();
			ApplyTrainingButtonColors();
			ResizeReviewActions();
		}

		private void ResizeReviewActions()
		{
			if (_reviewActions is null || _reviewActions.ClientSize.Width == 0) return;

			var count = _hasTrainingWord
				? 1
				: 0;
			if (ShouldShowNextAction()) count++;
			if (_translationRevealed && _availableGrades.Contains(ReviewGrade.Again)) count++;
			if (_translationRevealed && _availableGrades.Contains(ReviewGrade.Hard)) count++;
			if (_translationRevealed && _availableGrades.Contains(ReviewGrade.Easy)) count++;
			if (!_hasTrainingWord) count++;
			if (!_hasTrainingWord && _earlyPracticeAvailable) count++;
			if (_undoAvailable) count++;

			var margin = ShowNextButton.Margin.Horizontal;
			var width = Math.Max(1, Math.Min(128 * DeviceDpi / 96, _reviewActions.ClientSize.Width / count - margin));
			var offset = Math.Max(0, (_reviewActions.ClientSize.Width - count * (width + margin)) / 2);
			_reviewActions.Padding = new Padding(offset, 0, 0, 0);
			foreach (Control button in _reviewActions.Controls)
			{
				button.Width = width;
			}
		}

		private void ApplyTrainingButtonColors()
		{
			if (_reviewActions is null) return;

			SetTrainingButtonColor(_undoButton, Color.FromArgb(66, 74, 92));
			SetTrainingButtonColor(ShowTranslationButton, Color.FromArgb(78, 70, 127));
			SetTrainingButtonColor(_againButton, Color.FromArgb(133, 52, 65));
			SetTrainingButtonColor(_hardButton, Color.FromArgb(121, 78, 34));
			SetTrainingButtonColor(ShowNextButton, _hasTrainingWord && !_translationRevealed
				? Color.FromArgb(35, 105, 78)
				: UiTheme.Primary
			);
			SetTrainingButtonColor(_easyButton, Color.FromArgb(35, 105, 78));
			SetTrainingButtonColor(_earlyPracticeButton, Color.FromArgb(31, 94, 103));
			SetTrainingButtonColor(_addTrainingWordButton, Color.FromArgb(97, 60, 110));
		}

		private void SetTrainingButtonColor(Button button, Color color)
		{
			button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(color, 0.18f);
			button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(color, 0.15f);
			if (!button.Enabled && !(_trainingBusy && _hasTrainingWord) && _trainingDeck?.IsAnimating != true) return;

			button.BackColor = color;
			button.ForeColor = UiTheme.OnPrimary;
			button.FlatAppearance.BorderColor = ControlPaint.Light(color, 0.25f);
			button.Invalidate();
		}

		public void SetBusy(bool busy)
		{
			_trainingBusy = busy;
			UpdateTrainingActions();
		}

		public async Task ReturnCardToDeckAsync()
		{
			if (!_hasTrainingWord) return;

			await _trainingDeck.WithdrawAsync(IsActive);
		}

		public async Task AnimateDeletedWordAsync()
		{
			await _trainingDeck.TearAsync(IsActive);
			if (IsDisposed) return;

			_hasTrainingWord = false;
			_translationRevealed = false;
			UpdateTrainingActions();
		}

		public async Task AnimateDiscardedWordAsync()
		{
			_sessionReviewed++;
			UpdateTrainingStatus();
			await _trainingDeck.DiscardAsync(IsActive);
			if (IsDisposed) return;

			_hasTrainingWord = false;
			_translationRevealed = false;
			UpdateTrainingActions();
		}

		public Task AnimateDiscardToDeckAsync() => _trainingDeck.RecycleAsync(IsActive);

		public void SetTrainingDeckRemaining(int remaining)
		{
			_batchRemaining = remaining;
			_trainingDeck.SetRemaining(remaining);
			UpdateTrainingStatus();
		}

		private void UpdateTrainingStatus()
		{
			if (_trainingStatus is null) return;

			if (_todayStatus is not { } today)
			{
				_trainingStatus.Text = string.Format(Constants.ReviewedThisSession, _sessionReviewed);
				return;
			}

			var reviewed = string.Format(Constants.ReviewedToday, today.ReviewedToday);
			_trainingStatus.Text = _todayHasSchedule
				? string.Join("    ·    ", string.Format(Constants.DueToday, today.DueCount), string.Format(Constants.NewToday, today.NewCount), reviewed)
				: reviewed;
		}

		public void SetTodayStatus(TrainingStatus status, bool hasSchedule)
		{
			_todayStatus = status;
			_todayHasSchedule = hasSchedule;
			UpdateTrainingStatus();
		}

		public void SetUndoAvailable(bool available)
		{
			_undoAvailable = available;
			UpdateTrainingActions();
		}

		public void TakeBackCard(bool wasDiscarded)
		{
			if (!wasDiscarded) return;

			_sessionReviewed = Math.Max(0, _sessionReviewed - 1);
			_trainingDeck.TakeBack();
		}

		public static bool IsShortcut(Keys keys) => keys is Keys.Left or (Keys.Control | Keys.Z) or Keys.Up or Keys.Space
			or Keys.Right or Keys.Down or Keys.Delete or Keys.Back
			or (>= Keys.D1 and <= Keys.D4) or (>= Keys.NumPad1 and <= Keys.NumPad4);

		// True when the key was used, so it must not also press the focused button.
		public bool HandleShortcut(Keys keys)
		{
			if (keys == Keys.Right)
			{
				if (CanUseShortcuts && ShowNextButton.Enabled && ShouldShowNextAction()) ShowNextWord(ShowNextButton, EventArgs.Empty);
				return true;
			}

			if (keys is Keys.Delete or Keys.Back)
			{
				if (CanUseShortcuts && _hasTrainingWord && DeleteWordButton.Enabled) DeleteWord(DeleteWordButton, EventArgs.Empty);
				return true;
			}

			if (keys is Keys.Left or (Keys.Control | Keys.Z))
			{
				if (CanUseShortcuts && _undoAvailable) UndoRequested?.Invoke(this, EventArgs.Empty);
				return true;
			}

			if (keys is Keys.Up or Keys.Space)
			{
				if (CanUseShortcuts && _hasTrainingWord) ShowTranslation(this, EventArgs.Empty);
				return true;
			}

			ReviewGrade? grade = keys switch
			{
				Keys.Down or Keys.D1 or Keys.NumPad1 => ReviewGrade.Again,
				Keys.D2 or Keys.NumPad2 => ReviewGrade.Hard,
				Keys.D3 or Keys.NumPad3 => ReviewGrade.Good,
				Keys.D4 or Keys.NumPad4 => ReviewGrade.Easy,
				_ => null
			};

			if (grade is not { } chosen) return false;

			if (CanUseShortcuts && _hasTrainingWord && _translationRevealed && _availableGrades.Contains(chosen))
			{
				GradeRequested?.Invoke(this, chosen);
			}

			return true;
		}

		private bool CanUseShortcuts => !_trainingBusy && _trainingDeck?.IsAnimating != true;

		public void ResetTrainingTable() => _trainingDeck.ResetTable();

		private void OnCardAnimationStateChanged(object sender, EventArgs e)
		{
			UpdateTrainingActions();
			if (_trainingDeck.IsAnimating || !_focusAfterFlip) return;

			_focusAfterFlip = false;
			var textBox = _trainingDeck.ShowingTranslation
				? DisplayTranslationTextBox
				: DisplayWordTextBox;
			if (textBox.Visible) textBox.Focus();
		}

		public void ClearShowWordOutput()
		{
			_hasTrainingWord = false;
			_cardGestureHint.Visible = false;
			_translationRevealed = false;
			_focusAfterFlip = false;
			_trainingDeck.Clear();
			DisplayWordTextBox.Text = string.Empty;
			DisplayTranslationTextBox.Text = string.Empty;
		}

		public void DisplayNewWord(string word)
		{
			_hasTrainingWord = true;
			_cardGestureHint.Visible = true;
			_translationRevealed = false;
			DisplayWordTextBox.Text = word;
			DisplayWordTextBox.AccessibleName = string.Format(Constants.WordAccessibleName, word);
			DisplayWordTextBox.Select(0, 0);
			DisplayWordTextBox.ScrollToCaret();
			_trainingDeck.DrawWord(IsActive);
		}

		public void DisplayTranslation(string translation)
		{
			DisplayTranslationTextBox.Font = UiTheme.CardText;
			DisplayTranslationTextBox.Text = translation;
			DisplayTranslationTextBox.AccessibleName = string.Format(Constants.AnswerAccessibleName, translation);
			DisplayTranslationTextBox.Select(0, 0);
			DisplayTranslationTextBox.ScrollToCaret();
			if (!_hasTrainingWord) return;

			_translationRevealed = true;
			UpdateTrainingActions();
			_trainingDeck.Reveal(IsActive);
		}

		public void DisplayTrainingMessage(string message) => _trainingDeck.ShowMessage(message);

		public void SetCurrentWordDictionary(string dictionaryName)
		{
			_currentWordDictionary = dictionaryName;
			var dictionary = _trainingDictionaries.FirstOrDefault(item => item.Name == dictionaryName);
			_trainingDeck.SetCardColor(dictionary is null
				? UiTheme.Primary
				: _deckColors.Get(dictionary.Id)
			);
		}

		public void SetShowNextButtonText(string text)
		{
			ShowNextButton.Text = text;
		}

		public int? SelectedTrainingDictionaryId => _selectedTrainingDeckId;

		public void LoadDictionaries(IReadOnlyList<DictionaryDto> dictionaries)
		{
			_trainingDictionaries = dictionaries;
			var total = dictionaries.Sum(dictionary => (long)dictionary.WordCount);
			var choices = new List<DeckChoice>(dictionaries.Count + 1)
			{
				new(null, Constants.AllDecks, Constants.CardCountText(total), UiTheme.Primary, total)
			};

			foreach (var dictionary in dictionaries)
			{
				choices.Add(new DeckChoice(dictionary.Id, dictionary.Name, Constants.CardCountText(dictionary.WordCount), _deckColors.Get(dictionary.Id), dictionary.WordCount));
			}

			_deckChoices = choices;
			if (!choices.Any(choice => choice.Id == _selectedTrainingDeckId)) _selectedTrainingDeckId = null;
			UpdateSelectedDeck();
		}

		private void UpdateSelectedDeck()
		{
			var deck = _deckChoices.Single(choice => choice.Id == _selectedTrainingDeckId);
			_trainingDeck.SetDeckAppearance(deck.Name, deck.Color, deck.Id is null);
			UpdateTrainingAlgorithmIndicator();
		}

		private void ChooseTrainingDeck(object sender, EventArgs e)
		{
			if (_trainingBusy || _trainingDeck.IsAnimating) return;

			using var picker = new DeckPickerDialog(_deckChoices, _selectedTrainingDeckId);
			if (picker.ShowDialog(FindForm()) != DialogResult.OK || picker.SelectedDeckId == _selectedTrainingDeckId) return;

			_selectedTrainingDeckId = picker.SelectedDeckId;
			UpdateSelectedDeck();
			TrainingDictionaryChanged?.Invoke(this, _selectedTrainingDeckId);
		}

		private void ShowNextWord(object sender, EventArgs e)
		{
			if (_hasTrainingWord && !_translationRevealed)
			{
				DiscardRequested?.Invoke(this, EventArgs.Empty);
				return;
			}

			ShowNextWordRequested?.Invoke(sender, e);
		}

		private void ShowTranslation(object sender, EventArgs e)
		{
			if (_trainingDeck.IsAnimating) return;

			if (_translationRevealed)
			{
				_trainingDeck.Flip();
				return;
			}

			ShowTranslationRequested?.Invoke(sender, e);
		}

		private void TextBox_SwitchFocus(object sender, KeyEventArgs e)
		{
			if (!e.Control || e.KeyCode is not (Keys.Up or Keys.Down)) return;

			e.Handled = true;
			e.SuppressKeyPress = true;
			if (_trainingDeck.IsAnimating) return;

			if (_translationRevealed)
			{
				_focusAfterFlip = true;
				_trainingDeck.Flip();
			}
			else
			{
				ShowTranslationButton.Focus();
			}
		}

		private void OnTrainingCardMouseClick(object sender, MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left || e.Clicks != 1 || _trainingDeck.IsAnimating) return;

			if (_trainingDeck.IsRightHalf(e.Location)) OnDiscardDropped(sender, EventArgs.Empty);
		}

		private void OnTrainingCardMouseDoubleClick(object sender, MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left || _trainingDeck.IsRightHalf(e.Location)) return;

			if (!_trainingBusy && _hasTrainingWord && ShowTranslationButton.Enabled) ShowTranslation(sender, EventArgs.Empty);
		}

		private void OnDiscardDropped(object sender, EventArgs e)
		{
			if (_trainingBusy || !_hasTrainingWord) return;

			DiscardRequested?.Invoke(this, EventArgs.Empty);
		}

		private void ShowTrainingHelp(object sender, EventArgs e)
		{
			var algorithm = GetTrainingAlgorithm();
			var context = _hasTrainingWord
				? _currentWordDictionary
				: _deckChoices.FirstOrDefault(choice => choice.Id == _selectedTrainingDeckId)?.Name;
			using var dialog = new TrainingHelpDialog(algorithm, context, !_hasTrainingWord && _selectedTrainingDeckId is null);
			dialog.ShowDialog(FindForm());
		}

		private string? GetTrainingAlgorithm()
		{
			if (_hasTrainingWord) return _currentAlgorithmCode;
			if (_selectedTrainingDeckId is null) return null;

			return _trainingDictionaries.FirstOrDefault(dictionary => dictionary.Id == _selectedTrainingDeckId)?.AlgorithmCode;
		}

		private void UpdateTrainingAlgorithmIndicator()
		{
			if (_trainingAlgorithmButton is null) return;

			var algorithm = GetTrainingAlgorithm();
			var mixed = !_hasTrainingWord && _selectedTrainingDeckId is null;
			var name = AlgorithmPresentation.Find(algorithm)?.Name
				?? (mixed ? Constants.TrainingAlgorithmMixed : Constants.TrainingAlgorithmUnknown);
			_trainingAlgorithmButton.Text = string.Format(Constants.TrainingAlgorithmLabel, name);
			_trainingAlgorithmButton.AccessibleName = $"{_trainingAlgorithmButton.Text} — {Constants.TrainingHelpTitle}";
		}

		public void ShowTrainingIntroduction()
		{
			var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VocabularyTrainer", "preferences");
			var path = Path.Combine(directory, "training-introduction-v1.txt");

			try
			{
				if (File.Exists(path)) return;

				ShowTrainingHelp(this, EventArgs.Empty);
				Directory.CreateDirectory(directory);
				File.WriteAllText(path, "shown");
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				// Help remains available when the preference cannot be saved.
			}
		}

		private void OnDeleteDropped(object sender, EventArgs e)
		{
			if (!_trainingBusy && _hasTrainingWord && DeleteWordButton.Enabled) DeleteWord(sender, e);
		}

		private void DeleteWord(object sender, EventArgs e)
		{
			DeleteWordRequested?.Invoke(sender, e);
		}

		public bool ConfirmTrainingWordDeletion(string word)
		{
			using var dialog = new ConfirmationDialog(Constants.DeleteCardTitle, Constants.DeleteWordWarning, Constants.Delete, word, allowSkip: false);
			return dialog.ShowDialog(FindForm()) == DialogResult.OK;
		}
	}
}
