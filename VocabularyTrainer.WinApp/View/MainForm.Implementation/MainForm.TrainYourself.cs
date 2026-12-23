using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		public event EventHandler<ReviewGrade>? GradeRequested;

		private Button _hardButton;
		private Button _easyButton;
		private FlashcardDeck _trainingDeck;
		private FlowLayoutPanel _reviewActions;
		private readonly DeckColors _deckColors = new();
		private IReadOnlyList<DictionaryDto> _trainingDictionaries = [];
		private IReadOnlyList<DeckChoice> _deckChoices = [new(null, Constants.AllDecks, "0 cards", UiTheme.Primary, 0)];
		private int? _selectedTrainingDeckId;
		private IReadOnlyList<ReviewGrade> _availableGrades = [];
		private bool _hasTrainingWord;
		private bool _translationRevealed;
		private bool _focusAfterFlip;
		private bool _trainingBusy;

		private void InitializeGradeButtons()
		{
			_hardButton = CreateGradeButton(Constants.HardGrade, Constants.HardHint, ReviewGrade.Hard);
			_easyButton = CreateGradeButton(Constants.EasyGrade, Constants.EasyHint, ReviewGrade.Easy);

			SetGrades([]);
		}

		private Button CreateGradeButton(string text, string hint, ReviewGrade grade)
		{
			var button = new DarkButton { Text = text };

			button.Click += (_, _) => GradeRequested?.Invoke(this, grade);


			return button;
		}

		public void SetGrades(IReadOnlyList<ReviewGrade> grades)
		{
			_availableGrades = grades;
			UpdateTrainingActions();
		}

		private void UpdateTrainingActions()
		{
			var ready = !_trainingBusy && _trainingDeck?.IsAnimating != true;
			_hardButton.Visible = _availableGrades.Contains(ReviewGrade.Hard);
			_easyButton.Visible = _availableGrades.Contains(ReviewGrade.Easy);
			_hardButton.Enabled = _easyButton.Enabled = ready && _hasTrainingWord;
			_trainingDeck?.SetDeckSelectionEnabled(ready);
			DeleteWordButton.Enabled = ready && _hasTrainingWord;
			ShowTranslationButton.Enabled = ready && _hasTrainingWord && (_translationRevealed || _availableGrades.Contains(ReviewGrade.Again));
			ShowNextButton.Enabled = ready && (_availableGrades.Count == 0 || _availableGrades.Contains(ReviewGrade.Good));

			ShowTranslationButton.Text = _translationRevealed && _trainingDeck?.ShowingTranslation == true
				? Constants.ShowFlashcardWord
				: Constants.ShowFlashcardTranslation;

			ResizeReviewActions();
		}

		private void ResizeReviewActions()
		{
			if (_reviewActions is null || _reviewActions.ClientSize.Width == 0) return;

			var count = 2;
			if (_availableGrades.Contains(ReviewGrade.Hard)) count++;
			if (_availableGrades.Contains(ReviewGrade.Easy)) count++;

			var margin = ShowNextButton.Margin.Horizontal;
			var width = Math.Max(1, Math.Min(128 * DeviceDpi / 96, _reviewActions.ClientSize.Width / count - margin));
			var offset = Math.Max(0, (_reviewActions.ClientSize.Width - count * (width + margin)) / 2);
			_reviewActions.Padding = new Padding(offset, 0, 0, 0);
			foreach (Control button in _reviewActions.Controls)
			{
				button.Width = width;
			}
		}

		public void SetTrainingBusy(bool busy)
		{
			if (IsDisposed) return;

			_trainingBusy = busy;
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
			await _trainingDeck.DiscardAsync(MainTabControl.SelectedTab == TrainYourselfPage);
			if (IsDisposed) return;

			_hasTrainingWord = false;
			_translationRevealed = false;
			UpdateTrainingActions();
		}

		public Task AnimateDiscardToDeckAsync() => _trainingDeck.RecycleAsync(MainTabControl.SelectedTab == TrainYourselfPage);

		public void SetTrainingDeckRemaining(int remaining) => _trainingDeck.SetRemaining(remaining);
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
			DisplayWordTextBox.Select(0, 0);
			DisplayWordTextBox.ScrollToCaret();
			_trainingDeck.DrawWord(MainTabControl.SelectedTab == TrainYourselfPage);
		}

		public void DisplayTranslation(string translation)
		{
			DisplayTranslationTextBox.Text = translation;
			DisplayTranslationTextBox.Select(0, 0);
			DisplayTranslationTextBox.ScrollToCaret();
			if (_hasTrainingWord)
			{
				_translationRevealed = true;
				_trainingDeck.Reveal(MainTabControl.SelectedTab == TrainYourselfPage);
			}
			else
			{
				_trainingDeck.ShowMessage();
			}
		}

		public void SetCurrentWordDictionary(string dictionaryName)
		{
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
			if (_trainingBusy || _trainingDeck.IsAnimating || !_hasTrainingWord) return;

			if (e.Button == MouseButtons.Left && e.Clicks == 1 && _trainingDeck.IsRightHalf(e.Location) && ShowNextButton.Enabled)
			{
				ShowNextWord(sender, EventArgs.Empty);
			}
		}

		private void OnTrainingCardMouseDoubleClick(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left && !_trainingDeck.IsRightHalf(e.Location) && !_trainingBusy && ShowTranslationButton.Enabled)
			{
				ShowTranslation(sender, EventArgs.Empty);
			}
		}

		private void OnDiscardDropped(object sender, EventArgs e)
		{
			if (!_trainingBusy && _hasTrainingWord && ShowNextButton.Enabled) ShowNextWord(sender, e);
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
