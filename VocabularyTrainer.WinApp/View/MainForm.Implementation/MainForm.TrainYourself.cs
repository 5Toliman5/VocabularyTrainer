using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		public event EventHandler<ReviewGrade>? GradeRequested;
		public event EventHandler? DiscardRequested;
		public event EventHandler? EarlyPracticeRequested;

		private Button _againButton;
		private Button _hardButton;
		private Button _easyButton;
		private FlashcardDeck _trainingDeck;
		private FlowLayoutPanel _reviewActions;
		private Button _chooseTrainingDeckButton;
		private Button _trainingAlgorithmButton;
		private Button _addTrainingWordButton;
		private Button _earlyPracticeButton;
		private Label _trainingStatus;
		private int _sessionReviewed;
		private int _batchRemaining;
		private readonly DeckColors _deckColors = new();
		private IReadOnlyList<DictionaryDto> _trainingDictionaries = [];
		private IReadOnlyList<DeckChoice> _deckChoices = [new(null, Constants.AllDecks, "0 cards", UiTheme.Primary, 0)];
		private int? _selectedTrainingDeckId;
		private IReadOnlyList<ReviewGrade> _availableGrades = [];
		private bool _hasTrainingWord;
		private bool _translationRevealed;
		private bool _focusAfterFlip;
		private bool _trainingBusy;
		private bool _weightBased;
		private string? _currentAlgorithmCode;
		private string? _currentWordDictionary;
		private bool _earlyPracticeAvailable;
		private bool _trainingQueueEmpty;
		private DateTime? _nextTrainingDueUtc;
		private System.Windows.Forms.Timer? _nextTrainingDueTimer;

		private void InitializeGradeButtons()
		{
			_againButton = CreateGradeButton(Constants.AgainGrade, "I did not remember this word.", ReviewGrade.Again);
			_hardButton = CreateGradeButton(Constants.HardGrade, Constants.HardHint, ReviewGrade.Hard);
			_easyButton = CreateGradeButton(Constants.EasyGrade, Constants.EasyHint, ReviewGrade.Easy);

			SetGrades([]);
		}

		private Button CreateGradeButton(string text, string hint, ReviewGrade grade)
		{
			var button = new DarkButton { Text = text, AccessibleDescription = hint };
			_toolTip.SetToolTip(button, hint);

			button.Click += (_, _) => GradeRequested?.Invoke(this, grade);

			return button;
		}

		public void SetGrades(IReadOnlyList<ReviewGrade> grades)
		{
			_availableGrades = grades;
			UpdateTrainingActions();
		}

		public void SetTrainingAlgorithm(string? algorithmCode)
		{
			_currentAlgorithmCode = algorithmCode;
			_weightBased = string.Equals(algorithmCode, AlgorithmCodes.WeightBased, StringComparison.OrdinalIgnoreCase);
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
			var ready = !_trainingBusy && _trainingDeck?.IsAnimating != true;
			_againButton.Visible = _translationRevealed && _availableGrades.Contains(ReviewGrade.Again);
			_hardButton.Visible = _translationRevealed && _availableGrades.Contains(ReviewGrade.Hard);
			_easyButton.Visible = _translationRevealed && _availableGrades.Contains(ReviewGrade.Easy);
			_againButton.Enabled = _hardButton.Enabled = _easyButton.Enabled = ready && _hasTrainingWord && _translationRevealed;
			_trainingDeck?.SetDeckSelectionEnabled(ready);
			if (_chooseTrainingDeckButton is not null) _chooseTrainingDeckButton.Enabled = ready;
			DeleteWordButton.Enabled = ready && _hasTrainingWord;
			ShowTranslationButton.Enabled = ready && _hasTrainingWord;
			ShowTranslationButton.Visible = _hasTrainingWord;
			ShowNextButton.Enabled = ready && (!_hasTrainingWord || (!_translationRevealed && _availableGrades.Count > 0) || (_translationRevealed && _availableGrades.Contains(ReviewGrade.Good)));
			ShowNextButton.Visible = ShouldShowNextAction();
			_againButton.Text = _weightBased
				? Constants.DontRememberGrade
				: Constants.AgainGrade;
			if (_hasTrainingWord)
			{
				ShowNextButton.Text = !_translationRevealed
					? Constants.IRemember
					: _weightBased
						? Constants.RememberGrade
						: Constants.GoodGrade;
				var hint = !_translationRevealed
					? "Record the highest available grade without revealing the answer."
					: "Record this grade and continue to the next card.";
				_toolTip.SetToolTip(ShowNextButton, hint);
				ShowNextButton.AccessibleDescription = hint;
			}
			else
			{
				_toolTip.SetToolTip(ShowNextButton, "Return discarded cards to the deck and check for available words.");
				ShowNextButton.AccessibleDescription = "Check for available words.";
			}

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

		private static void SetTrainingButtonColor(Button button, Color color)
		{
			button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(color, 0.18f);
			button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(color, 0.15f);
			if (!button.Enabled) return;

			button.BackColor = color;
			button.ForeColor = UiTheme.OnPrimary;
			button.FlatAppearance.BorderColor = ControlPaint.Light(color, 0.25f);
			button.Invalidate();
		}

		public void SetTrainingBusy(bool busy)
		{
			if (IsDisposed) return;

			_trainingBusy = busy;
			SetDeckWorkspaceBusy(busy);
			UpdateTrainingActions();
			if (!busy && _pendingPageActivation)
			{
				_pendingPageActivation = false;
				UpdateNavigation();
			}
		}

		public async Task AnimateDeletedWordAsync()
		{
			await _trainingDeck.TearAsync(MainTabControl.SelectedTab == TrainYourselfPage);
			if (IsDisposed) return;

			_hasTrainingWord = false;
			_translationRevealed = false;
			UpdateTrainingActions();
		}

		public async Task AnimateDiscardedWordAsync()
		{
			_sessionReviewed++;
			UpdateTrainingStatus();
			await _trainingDeck.DiscardAsync(MainTabControl.SelectedTab == TrainYourselfPage);
			if (IsDisposed) return;

			_hasTrainingWord = false;
			_translationRevealed = false;
			UpdateTrainingActions();
		}

		public Task AnimateDiscardToDeckAsync() => _trainingDeck.RecycleAsync(MainTabControl.SelectedTab == TrainYourselfPage);

		public void SetTrainingDeckRemaining(int remaining)
		{
			_batchRemaining = remaining;
			_trainingDeck.SetRemaining(remaining);
			UpdateTrainingStatus();
		}

		private void UpdateTrainingStatus()
		{
			if (_trainingStatus is null) return;

			var batch = _hasTrainingWord
				? $"In this batch: {_batchRemaining} after this card"
				: "No current card";
			_trainingStatus.Text = $"{batch}    |    Reviewed this session: {_sessionReviewed}";
		}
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
			_translationRevealed = false;
			_focusAfterFlip = false;
			_trainingDeck.Clear();
			DisplayWordTextBox.Text = string.Empty;
			DisplayTranslationTextBox.Text = string.Empty;
		}

		public void DisplayNewWord(string word)
		{
			_hasTrainingWord = true;
			_translationRevealed = false;
			DisplayWordTextBox.Text = word;
			DisplayWordTextBox.AccessibleName = $"Word: {word}";
			DisplayWordTextBox.Select(0, 0);
			DisplayWordTextBox.ScrollToCaret();
			_trainingDeck.DrawWord(MainTabControl.SelectedTab == TrainYourselfPage);
		}

		public void DisplayTranslation(string translation)
		{
			DisplayTranslationTextBox.Font = _hasTrainingWord
				? UiTheme.CardText
				: UiTheme.CardMessage;
			DisplayTranslationTextBox.Text = translation;
			DisplayTranslationTextBox.AccessibleName = _hasTrainingWord
				? $"Answer: {translation}"
				: $"Training status: {translation}";
			DisplayTranslationTextBox.Select(0, 0);
			DisplayTranslationTextBox.ScrollToCaret();
			if (_hasTrainingWord)
			{
				_translationRevealed = true;
				UpdateTrainingActions();
				_trainingDeck.Reveal(MainTabControl.SelectedTab == TrainYourselfPage);
			}
			else
			{
				_trainingDeck.ShowMessage();
			}
		}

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

		private void PopulateTrainingDecks(IReadOnlyList<DictionaryDto> dictionaries)
		{
			_trainingDictionaries = dictionaries;
			var total = dictionaries.Sum(dictionary => (long)dictionary.WordCount);
			var choices = new List<DeckChoice>(dictionaries.Count + 1)
			{
				new(null, Constants.AllDecks, FormatCardCount(total), UiTheme.Primary, total)
			};

			foreach (var dictionary in dictionaries)
			{
				choices.Add(new DeckChoice(dictionary.Id, dictionary.Name, FormatCardCount(dictionary.WordCount), _deckColors.Get(dictionary.Id), dictionary.WordCount));
			}

			_deckChoices = choices;
			if (!choices.Any(choice => choice.Id == _selectedTrainingDeckId)) _selectedTrainingDeckId = null;
			UpdateSelectedDeck();
		}

		private static string FormatCardCount(long count)
		{
			return count == 1
				? Constants.SingleCard
				: string.Format(Constants.CardCount, count);
		}

		private void UpdateSelectedDeck()
		{
			var deck = _deckChoices.Single(choice => choice.Id == _selectedTrainingDeckId);
			_trainingDeck.SetDeckAppearance(deck.Name, deck.Color, deck.Id is null);
			if (_chooseTrainingDeckButton is not null) _chooseTrainingDeckButton.Text = $"{deck.Name}  ▾";
			UpdateTrainingAlgorithmIndicator();
		}

		private void TrainYourSelfPageEnter(object sender, EventArgs e)
		{
			TrainingPageEntered?.Invoke(this, EventArgs.Empty);
		}

		private void ChooseTrainingDeck(object sender, EventArgs e)
		{
			if (_trainingBusy || _trainingDeck.IsAnimating) return;

			using var picker = new DeckPickerDialog(_deckChoices, _selectedTrainingDeckId);
			if (picker.ShowDialog(this) != DialogResult.OK || picker.SelectedDeckId == _selectedTrainingDeckId) return;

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
			dialog.ShowDialog(this);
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
			var name = algorithm switch
			{
				AlgorithmCodes.WeightBased => Constants.TrainingAlgorithmWeight,
				AlgorithmCodes.Sm2 => Constants.TrainingAlgorithmSm2,
				_ when mixed => Constants.TrainingAlgorithmMixed,
				_ => Constants.TrainingAlgorithmUnknown
			};
			_trainingAlgorithmButton.Text = string.Format(Constants.TrainingAlgorithmLabel, name);
			_trainingAlgorithmButton.AccessibleName = $"{_trainingAlgorithmButton.Text} — {Constants.TrainingHelpTitle}";
		}

		private void ShowTrainingIntroduction()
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
	}
}
