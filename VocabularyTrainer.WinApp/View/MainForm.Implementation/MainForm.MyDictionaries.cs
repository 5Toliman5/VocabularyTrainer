using System.Globalization;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		public int? SelectedMyWordsDictionaryId
		{
			get
			{
				return DictionariesListBox.SelectedItem is DictionaryDto dto
					? dto.Id
					: null;
			}
		}

		public string InputDictionaryName => DictionaryNameInputTextBox.Text;

		public string SelectedDictionaryAlgorithmCode
		{
			get
			{
				return MyDictionariesAlgorithmComboBox.SelectedItem is AlgorithmComboItem item
					? item.Code
					: null;
			}
		}

		public string InputLanguageCode
		{
			get
			{
				var text = LanguageComboBox.Text;

				if (string.IsNullOrWhiteSpace(text))
				{
					return null;
				}

				CultureInfo matchedCulture = null;

				foreach (var culture in _neutralCultures)
				{
					if (culture.EnglishName.Equals(text, StringComparison.OrdinalIgnoreCase))
					{
						matchedCulture = culture;
						break;
					}
				}

				return matchedCulture?.Name;
			}
		}

		public void ClearMyWordsDictionaryInput()
		{
			if (DictionariesListBox.Items.Count > 0 && DictionariesListBox.SelectedIndex < 0)
			{
				DictionariesListBox.SelectedIndex = 0;
			}
		}

		public void LoadAlgorithms(IReadOnlyList<AlgorithmInfo> algorithms)
		{
			var previousCode = SelectedDictionaryAlgorithmCode;

			MyDictionariesAlgorithmComboBox.Items.Clear();

			foreach (var algorithm in algorithms)
			{
				MyDictionariesAlgorithmComboBox.Items.Add(new AlgorithmComboItem(algorithm.Code, algorithm.DisplayName));
			}

			if (previousCode is not null)
			{
				SelectAlgorithmByCode(previousCode);
			}
		}

		private void SelectAlgorithmByCode(string code)
		{
			for (int i = 0; i < MyDictionariesAlgorithmComboBox.Items.Count; i++)
			{
				if (MyDictionariesAlgorithmComboBox.Items[i] is AlgorithmComboItem item
					&& string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase))
				{
					MyDictionariesAlgorithmComboBox.SelectedIndex = i;
					return;
				}
			}

			MyDictionariesAlgorithmComboBox.SelectedIndex = -1;
		}

		private void InitializeLanguageComboBox()
		{
			foreach (var culture in _neutralCultures)
			{
				LanguageComboBox.Items.Add(culture.EnglishName);
			}

			LanguageComboBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
			LanguageComboBox.AutoCompleteSource = AutoCompleteSource.ListItems;
		}

		private bool _refreshingDeckList;

		private void PopulateMyDictionariesListBox(IReadOnlyList<DictionaryDto> dictionaries)
		{
			if (DictionariesListBox.Items.Cast<DictionaryDto>().SequenceEqual(dictionaries)) return;

			var previousId = SelectedMyWordsDictionaryId;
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

		private void MyDictionariesPage_Enter(object sender, EventArgs e)
		{
			MyDictionariesPageEntered?.Invoke(this, EventArgs.Empty);
		}

		private void DictionariesListBox_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (_refreshingDeckList) return;

			if (DictionariesListBox.SelectedItem is not DictionaryDto selected)
			{
				UpdateDeckPreview(null);
				WordCountLabel.Text = string.Empty;
				UpdateDictionaryButton.Enabled = false;
				DeleteDictionaryButton.Enabled = false;
				return;
			}

			DictionaryNameInputTextBox.Text = selected.Name;
			UpdateDeckPreview(selected);

			var pluralSuffix = selected.WordCount == 1
				? ""
				: "s";

			WordCountLabel.Text = $"{selected.WordCount} card{pluralSuffix}";
			UpdateDictionaryButton.Enabled = true;
			DeleteDictionaryButton.Enabled = true;

			if (!string.IsNullOrEmpty(selected.LanguageCode))
			{
				var culture = Array.Find(_neutralCultures, c => c.Name == selected.LanguageCode);
				LanguageComboBox.Text = culture?.EnglishName ?? string.Empty;
			}
			else
			{
				LanguageComboBox.Text = string.Empty;
			}

			SelectAlgorithmByCode(selected.AlgorithmCode);
		}

		private void AddDictionary(object sender, EventArgs e)
		{
			AddDictionaryClickRequested?.Invoke(this, EventArgs.Empty);
		}

		private void UpdateDictionary(object sender, EventArgs e)
		{
			UpdateDictionaryRequested?.Invoke(sender, e);
		}

		private void DeleteDictionary(object sender, EventArgs e)
		{
			DeleteDictionaryRequested?.Invoke(sender, e);
		}
	}
}
