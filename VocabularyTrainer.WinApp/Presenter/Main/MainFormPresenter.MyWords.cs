using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Infrastructure;
using Microsoft.Extensions.Logging;
using VocabularyTrainer.ApiClient.Auth;

namespace VocabularyTrainer.WinApp.Presenter.Main
{
	public partial class MainFormPresenter
	{
		private int _myWordsPage = 1;
		private WordSortBy _myWordsSortBy = WordSortBy.DateAdded;
		private bool _myWordsSortDesc = true;
		private int _myWordsSelectionVersion;
		private GetWordsPagedRequest _myWordsFilters = new();
		private bool _retryMyWordsAppend;
		private const int MyWordsBatchSize = 50;

		private async void OnRetryMyWordsRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				if (!_retryMyWordsAppend) await RefreshMyWordsDictionariesAsync();
				await LoadMyWordsPageAsync(_retryMyWordsAppend);
			});
		}

		private async Task RefreshMyWordsDictionariesAsync()
		{
			try
			{
				await RefreshDictionariesAsync();
			}
			catch
			{
				_view.ShowMyWordsStatus(Constants.MyWordsStaleResults, true, stale: true);
				throw;
			}
		}

		private async void OnRemoveMyWordsFilterRequested(object? sender, string filter)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				_myWordsFilters = filter switch
				{
					"search" => _myWordsFilters with { Search = null },
					"deck" => _myWordsFilters with { DictionaryId = null },
					"language" => _myWordsFilters with { Language = null },
					"from" => _myWordsFilters with { DateFrom = null },
					"to" => _myWordsFilters with { DateTo = null },
					_ => _myWordsFilters
				};
				_view.ClearMyWordsFilter(filter);
				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnMyWordsSelectionChanged(object? sender, EventArgs e)
		{
			var version = ++_myWordsSelectionVersion;
			var selected = _view.SelectedMyWordsWord;

			if (selected is null)
			{
				_view.ShowMyWordDetails(null, "Select a word to see details.");
				return;
			}

			_view.ShowMyWordDetails(null, "Loading word…");

			try
			{
				var word = await _wordsClient.GetByIdAsync(selected.Id);
				if (version != _myWordsSelectionVersion) return;

				_view.ShowMyWordDetails(word, "This word is no longer available. Refresh the list.");
			}
			catch (SessionExpiredException)
			{
				_view.ShowError(Constants.SessionExpired);
				_view.RestartApplication();
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Failed to load word details");
				if (version == _myWordsSelectionVersion)
				{
					_view.ShowMyWordDetails(null, "Could not load word details. Use Retry details to try again.");
				}
			}
		}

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
				await RefreshMyWordsDictionariesAsync();

				if (_myWordsFilters.DictionaryId is int dictionaryId && !_dictionaries.Any(dictionary => dictionary.Id == dictionaryId))
				{
					_myWordsFilters = _myWordsFilters with { DictionaryId = null };
					_view.ShowError("The selected deck is no longer available. Showing all decks.");
				}

				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnMyWordsPageSizeChanged(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				_myWordsFilters = _myWordsFilters with { PageSize = _view.MyWordsPageSize };
				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnApplyWordFilterRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				if (_view.MyWordsDateFrom > _view.MyWordsDateTo)
				{
					_view.ShowMyWordsDateError(Constants.InvalidDates);
					return;
				}

				_myWordsFilters = _myWordsFilters with
				{
					DictionaryId = _view.MyWordsDictionaryId,
					Language = _view.MyWordsLanguage,
					Search = _view.MyWordsSearch,
					DateFrom = _view.MyWordsDateFrom,
					DateTo = _view.MyWordsDateTo,
					PageSize = MyWordsBatchSize
				};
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
				await LoadMyWordsPageAsync(append: true);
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

			var loadedPages = _myWordsPage;
			var firstVisibleRow = _view.MyWordsFirstVisibleRow;
			var saved = false;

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

					if (result.Successful)
					{
						saved = true;
						break;
					}

					_view.ShowError(DisplayError(result));

					if (result.ErrorCode is "word.stale" or "word.not_found") break;

					word = word with { Value = update.Value, Translations = update.Translations };
				}
			}

			_wordTrainerService.ResetWords();
			if (!await LoadMyWordsPageAsync(restorePages: loadedPages)) return;

			if (!_view.SelectMyWord(selected.Id, firstVisibleRow) && saved)
			{
				_view.ShowMyWordsStatus(Constants.MyWordsSavedMoved, false);
			}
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
				_myWordsFilters = new GetWordsPagedRequest { PageSize = MyWordsBatchSize };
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

		private async Task<bool> LoadMyWordsPageAsync(bool append = false, int restorePages = 1)
		{
			var requestedPage = append ? _myWordsPage + 1 : 1;
			var request = _myWordsFilters with
			{
				Page = requestedPage,
				PageSize = MyWordsBatchSize,
				SortBy = _myWordsSortBy,
				SortDesc = _myWordsSortDesc,
			};

			_view.SetMyWordsLoading(true);
			_view.ShowMyWordsStatus(append ? "Loading more words…" : "Updating results…", false);

			try
			{
				var result = await _wordsClient.GetPagedAsync(request);
				if (!append && restorePages > 1)
				{
					var items = result.Items.ToList();
					var seen = items.Select(word => word.Id).ToHashSet();

					while (result.HasNextPage && requestedPage < restorePages)
					{
						requestedPage++;
						result = await _wordsClient.GetPagedAsync(request with { Page = requestedPage });
						foreach (var word in result.Items)
						{
							if (seen.Add(word.Id)) items.Add(word);
						}
					}

					result = result with { Items = items };
				}

				var message = string.Empty;
				if (!append && result.TotalCount == 0)
				{
					var unfiltered = new GetWordsPagedRequest { PageSize = 1 };
					var collection = await _wordsClient.GetPagedAsync(unfiltered);
					message = collection.TotalCount == 0
						? "Your collection is empty. Choose Add words to get started."
						: "No words match these filters. Choose Reset to see all words.";
				}

				_myWordsPage = requestedPage;
				_retryMyWordsAppend = false;
				_view.LoadMyWordsPage(result, append);
				_view.ShowMyWordsFilters(_myWordsFilters);
				_view.ShowMyWordsStatus(message, false);
				if (!append && result.TotalCount == 0) _view.ShowMyWordDetails(null, Constants.MyWordsNoDetails);
				return true;
			}
			catch (SessionExpiredException)
			{
				throw;
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Failed to load words");
				_retryMyWordsAppend = append;
				var message = append
					? "Could not load more words. Try again."
					: Constants.MyWordsStaleResults;
				_view.ShowMyWordsStatus(message, true, stale: !append);
				return false;
			}
			finally
			{
				_view.SetMyWordsLoading(false);
			}
		}
	}
}
