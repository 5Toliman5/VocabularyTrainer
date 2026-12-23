using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.Presenter.Main
{
	public partial class MainFormPresenter
	{
		private int _myWordsPage = 1;
		private WordSortBy _myWordsSortBy = WordSortBy.DateAdded;
		private bool _myWordsSortDesc = true;

		private static readonly IReadOnlyDictionary<string, WordSortBy> ColumnSortMap =
			new Dictionary<string, WordSortBy>
			{
				["Value"] = WordSortBy.Value,
				["Translation"] = WordSortBy.Translation,
				["DictionaryName"] = WordSortBy.DictionaryName,
				["LanguageCode"] = WordSortBy.Language,
				["DateAdded"] = WordSortBy.DateAdded,
			};

		private async void OnMyWordsPageEntered(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				await RefreshDictionariesAsync();

				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnApplyWordFilterRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnPreviousWordPageRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				if (_myWordsPage > 1) _myWordsPage--;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnNextWordPageRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				_myWordsPage++;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnEditWordRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(EditSelectedWordAsync);
		}

		private async Task EditSelectedWordAsync()
		{
			var selected = _view.SelectedMyWordsWord;

			if (selected is null) return;

			var word = await _wordsClient.GetByIdAsync(selected.Id);

			if (word is null)
			{
				_view.ShowError(Constants.MissingWord);
			}
			else
			{
				while (true)
				{
					var update = _view.EditWord(word);

					if (update is null) return;

					var result = await _wordsClient.UpdateAsync(update);

					if (result.Successful) break;

					_view.ShowError(DisplayError(result));

					if (result.ErrorCode is "word.stale" or "word.not_found") break;

					word = word with { Value = update.Value, Translations = update.Translations };
				}
			}

			_wordTrainerService.ResetWords();
			await LoadMyWordsPageAsync();
		}

		private async void OnDeleteMyWordsWordRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				var word = _view.SelectedMyWordsWord;
				if (word is null) return;

				var deletion = await _wordsClient.DeleteAsync(word.Id);

				if (!deletion.Successful)
				{
					_view.ShowError(DisplayError(deletion));
					return;
				}

				_wordTrainerService.ResetWords();
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnResetWordFilterRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				_myWordsSortBy = WordSortBy.DateAdded;
				_myWordsSortDesc = true;
				_view.ResetMyWordsFilters();
				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnMyWordsSortChanged(object? sender, string columnName)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				if (!ColumnSortMap.TryGetValue(columnName, out var sortBy)) return;

				if (_myWordsSortBy == sortBy)
				{
					_myWordsSortDesc = !_myWordsSortDesc;
				}
				else
				{
					_myWordsSortBy = sortBy;
					_myWordsSortDesc = false;
				}

				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async Task LoadMyWordsPageAsync()
		{
			if (_view.MyWordsDateFrom > _view.MyWordsDateTo)
			{
				_view.ShowError(Constants.InvalidDates);
				return;
			}

			var request = new GetWordsPagedRequest
			{
				Page = _myWordsPage,
				PageSize = Constants.MyWordsPageSize,
				DictionaryId = _view.MyWordsDictionaryId,
				Language = _view.MyWordsLanguage,
				Search = _view.MyWordsSearch,
				DateFrom = _view.MyWordsDateFrom,
				DateTo = _view.MyWordsDateTo,
				SortBy = _myWordsSortBy,
				SortDesc = _myWordsSortDesc,
			};

			var result = await _wordsClient.GetPagedAsync(request);

			if (result.Items.Count == 0 && _myWordsPage > 1)
			{
				_myWordsPage = Math.Max(1, result.TotalPages);
				request = request with { Page = _myWordsPage };
				result = await _wordsClient.GetPagedAsync(request);
			}

			_view.LoadMyWordsPage(result);
		}
	}
}
