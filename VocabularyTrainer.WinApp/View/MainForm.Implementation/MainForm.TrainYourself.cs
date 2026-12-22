using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		public event EventHandler<ReviewGrade>? GradeRequested;

		private Button _hardButton;
		private Button _easyButton;

		private void InitializeGradeButtons()
		{
			_hardButton = CreateGradeButton(Constants.HardGrade, Constants.HardHint, ReviewGrade.Hard);
			_easyButton = CreateGradeButton(Constants.EasyGrade, Constants.EasyHint, ReviewGrade.Easy);

			SetGrades([]);
		}

		private Button CreateGradeButton(string text, string hint, ReviewGrade grade)
		{
			var button = new Button
			{
				Text = text,
				Size = DeleteWordButton.Size,
				UseVisualStyleBackColor = true,
			};

			button.Top = DeleteWordButton.Top;
			button.Left = grade == ReviewGrade.Hard
				? ShowTranslationButton.Left
				: ShowNextButton.Right - button.Width;

			button.Click += (_, _) => GradeRequested?.Invoke(this, grade);
			_toolTip.SetToolTip(button, hint);

			TrainYourselfPage.Controls.Add(button);
			return button;
		}

		public void SetGrades(IReadOnlyList<ReviewGrade> grades)
		{
			_hardButton.Visible = grades.Contains(ReviewGrade.Hard);
			_easyButton.Visible = grades.Contains(ReviewGrade.Easy);

			ShowTranslationButton.Enabled = grades.Contains(ReviewGrade.Again);
			ShowNextButton.Enabled = grades.Count == 0 || grades.Contains(ReviewGrade.Good);
		}

		public void ClearShowWordOutput()
		{
			DeleteWordButton.Enabled = false;
			DisplayWordTextBox.Text = string.Empty;
			DisplayTranslationTextBox.Text = string.Empty;
			DictionaryOfWordLabel.Text = string.Empty;
		}

		public void DisplayNewWord(string word)
		{
			DeleteWordButton.Enabled = true;
			DisplayWordTextBox.Text = word;
		}

		public void DisplayTranslation(string translation)
		{
			DisplayTranslationTextBox.Text = translation;
			DisplayTranslationTextBox.Select(0, 0);
			DisplayTranslationTextBox.ScrollToCaret();
		}

		public void SetCurrentWordDictionary(string dictionaryName)
		{
			DictionaryOfWordLabel.Text = dictionaryName;
		}

		public void SetShowNextButtonText(string text)
		{
			ShowNextButton.Text = text;
		}

		public int? SelectedTrainingDictionaryId
		{
			get
			{
				return DictionaryTrainingComboBox.SelectedItem is DictionaryComboItem item
					? item.Id
					: null;
			}
		}

		private void PopulateTrainingComboBox(IReadOnlyList<DictionaryDto> dictionaries)
		{
			var previousId = SelectedTrainingDictionaryId;

			DictionaryTrainingComboBox.Items.Clear();
			DictionaryTrainingComboBox.Items.Add(new DictionaryComboItem(null, "All"));

			foreach (var dictionary in dictionaries)
			{
				DictionaryTrainingComboBox.Items.Add(new DictionaryComboItem(dictionary.Id, dictionary.ToString()));
			}

			var targetIndex = 0;

			if (previousId.HasValue)
			{
				for (int i = 1; i < DictionaryTrainingComboBox.Items.Count; i++)
				{
					if (DictionaryTrainingComboBox.Items[i] is DictionaryComboItem item && item.Id == previousId)
					{
						targetIndex = i;
						break;
					}
				}
			}

			DictionaryTrainingComboBox.SelectedIndex = targetIndex;
		}

		private void TrainYourSelfPageEnter(object sender, EventArgs e)
		{
			TrainingPageEntered?.Invoke(this, EventArgs.Empty);
		}

		private void DictionaryTrainingComboBox_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (_suppressDictionaryEvents)
			{
				return;
			}

			TrainingDictionaryChanged?.Invoke(this, SelectedTrainingDictionaryId);
		}

		private void ShowNextWord(object sender, EventArgs e)
		{
			ShowNextWordRequested?.Invoke(sender, e);
		}

		private void ShowTranslation(object sender, EventArgs e)
		{
			ShowTranslationRequested?.Invoke(sender, e);
		}

		private void DeleteWord(object sender, EventArgs e)
		{
			DeleteWordRequested?.Invoke(sender, e);
		}
	}
}
