using Common;
using Microsoft.Extensions.Logging;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Features.Words
{
	public class MyWordsPresenter
	{
		private readonly IMyWordsView _view;
		private readonly IShellView _shell;
		private readonly IWordsClient _wordsClient;
		private readonly IWordTrainerService _wordTrainerService;
		private readonly DeckCatalog _decks;
		private readonly ViewActionRunner _runner;
		private readonly ILogger<MyWordsPresenter> _logger;

		public MyWordsPresenter(
			IMyWordsView view,
			IShellView shell,
			IWordsClient wordsClient,
			IWordTrainerService wordTrainerService,
			DeckCatalog decks,
			ViewActionRunner runner,
			ILogger<MyWordsPresenter> logger)
		{
			_view = view;
			_shell = shell;
			_wordsClient = wordsClient;
			_wordTrainerService = wordTrainerService;
			_decks = decks;
			_runner = runner;
			_logger = logger;

			_view.MyWordsPageEntered += OnMyWordsPageEntered;
			_view.ApplyWordFilterRequested += OnApplyWordFilterRequested;
			_view.NextWordPageRequested += OnNextWordPageRequested;
			_view.EditWordRequested += OnEditWordRequested;
			_view.DeleteMyWordsWordRequested += OnDeleteMyWordsWordRequested;
			_view.MyWordsSortChanged += OnMyWordsSortChanged;
			_view.ResetWordFilterRequested += OnResetWordFilterRequested;
			_view.MyWordsSelectionChanged += OnMyWordsSelectionChanged;
			_view.MyWordsPageSizeChanged += OnMyWordsPageSizeChanged;
			_view.RetryMyWordsRequested += OnRetryMyWordsRequested;
			_view.RemoveMyWordsFilterRequested += OnRemoveMyWordsFilterRequested;
		}

		private int _myWordsPage = 1;
		private WordSortBy _myWordsSortBy = WordSortBy.DateAdded;
		private bool _myWordsSortDesc = true;
		private int _myWordsSelectionVersion;
		private GetWordsPagedRequest _myWordsFilters = new();
		private bool _retryMyWordsAppend;
		private const int MyWordsBatchSize = 50;

		private async void OnRetryMyWordsRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				if (!_retryMyWordsAppend) await RefreshMyWordsDictionariesAsync();
				await LoadMyWordsPageAsync(_retryMyWordsAppend);
			});
		}

		private async Task RefreshMyWordsDictionariesAsync()
		{
			try
			{
				await _decks.RefreshAsync();
			}
			catch
			{
				_view.ShowMyWordsStatus(Constants.MyWordsStaleResults, true, stale: true);
				throw;
			}
		}

		private async void OnRemoveMyWordsFilterRequested(object? sender, WordFilter filter)
		{
			await _runner.RunAsync(async () =>
			{
				_myWordsFilters = filter switch
				{
					WordFilter.Search => _myWordsFilters with { Search = null },
					WordFilter.Deck => _myWordsFilters with { DictionaryId = null },
					WordFilter.Language => _myWordsFilters with { Language = null },
					WordFilter.From => _myWordsFilters with { DateFrom = null },
					WordFilter.To => _myWordsFilters with { DateTo = null },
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
				_view.ShowMyWordDetails(null, Constants.MyWordsSelectWord);
				return;
			}

			_view.ShowMyWordDetails(null, Constants.MyWordsLoadingWord);

			try
			{
				var word = await _wordsClient.GetByIdAsync(selected.Id);
				if (version != _myWordsSelectionVersion) return;

				_view.ShowMyWordDetails(word, Constants.MyWordsUnavailableWord);
			}
			catch (SessionExpiredException)
			{
				_runner.EndExpiredSession();
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Failed to load word details");
				if (version == _myWordsSelectionVersion)
				{
					_view.ShowMyWordDetails(null, Constants.MyWordsDetailsFailed, canRetry: true);
				}
			}
		}

		private async void OnMyWordsPageEntered(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				await RefreshMyWordsDictionariesAsync();

				if (_myWordsFilters.DictionaryId is int dictionaryId && _decks.Find(dictionaryId) is null)
				{
					_myWordsFilters = _myWordsFilters with { DictionaryId = null };
					_shell.ShowError(Constants.MyWordsDeckUnavailable);
				}

				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnMyWordsPageSizeChanged(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				_myWordsFilters = _myWordsFilters with { PageSize = _view.MyWordsPageSize };
				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnApplyWordFilterRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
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

		private async void OnNextWordPageRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				await LoadMyWordsPageAsync(append: true);
			});
		}

		private async void OnEditWordRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(EditSelectedWordAsync);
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
				_shell.ShowError(Constants.MissingWord);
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

					_shell.ShowError(ResultMessages.DisplayError(result));

					if (result.ErrorCode is ErrorCodes.Word.Stale or ErrorCodes.Word.NotFound) break;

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
			await _runner.RunAsync(async () =>
			{
				var word = _view.SelectedMyWordsWord;
				if (word is null) return;

				var deletion = await _wordsClient.DeleteAsync(word.Id);

				if (!deletion.Successful)
				{
					_shell.ShowError(ResultMessages.DisplayError(deletion));
					return;
				}

				_wordTrainerService.ResetWords();
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnResetWordFilterRequested(object? sender, EventArgs e)
		{
			await _runner.RunAsync(async () =>
			{
				_myWordsSortBy = WordSortBy.DateAdded;
				_myWordsSortDesc = true;
				_view.ResetMyWordsFilters();
				_myWordsFilters = new GetWordsPagedRequest { PageSize = MyWordsBatchSize };
				_myWordsPage = 1;
				await LoadMyWordsPageAsync();
			});
		}

		private async void OnMyWordsSortChanged(object? sender, WordSortBy sortBy)
		{
			await _runner.RunAsync(async () =>
			{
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
			_view.ShowMyWordsStatus(append ? Constants.MyWordsLoadingMore : Constants.MyWordsUpdating, false);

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
						? Constants.MyWordsEmptyCollection
						: Constants.MyWordsNoMatches;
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
					? Constants.MyWordsLoadMoreFailed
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
