using CommunityToolkit.Mvvm.ComponentModel;
using Common;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;

namespace VocabularyTrainer.Desktop.Presentation;

public enum WordFilter { Search, Deck, Language, From, To }

public enum WordsState { Ready, Loading, Empty, NoMatches, Failed }

public enum QuickDates { AnyTime, Today, Last7Days, Last30Days, Custom }

public sealed partial class WordsViewModel : ObservableObject
{
	public const int BatchSize = 50;

	private readonly IWordsClient _client;
	private readonly DeckCatalog _decks;
	private readonly IDialogs _dialogs;
	private readonly UiSettings _settings;
	private readonly TrainingViewModel _training;
	private readonly INavigation _navigation;

	private GetWordsPagedRequest _applied = new();
	private List<WordDto> _words = [];
	private int _page = 1;
	private int _detailsVersion;
	private bool _retryAppend;

	public WordsViewModel(IWordsClient client, DeckCatalog decks, ActionRunner runner, IDialogs dialogs, UiSettings settings, TrainingViewModel training, INavigation navigation)
	{
		_navigation = navigation;
		_client = client;
		_decks = decks;
		Runner = runner;
		_dialogs = dialogs;
		_settings = settings;
		_training = training;
	}

	public ActionRunner Runner { get; }
	public IReadOnlyList<DictionaryDto> Decks => _decks.Decks;

	public IReadOnlyList<string> Languages => [.. _decks.Decks
		.Select(deck => deck.LanguageCode ?? "")
		.Where(code => code.Length > 0)
		.Distinct()
		.Order()];

	// The filters as typed; they act when applied.
	[ObservableProperty]
	private string _search = "";

	[ObservableProperty]
	private int? _deckId;

	[ObservableProperty]
	private string _language = "";

	[ObservableProperty]
	private DateTime? _dateFrom;

	[ObservableProperty]
	private DateTime? _dateTo;

	[ObservableProperty]
	private string _dateError = "";

	[ObservableProperty]
	private WordSortBy _sortBy = WordSortBy.DateAdded;

	[ObservableProperty]
	private bool _sortDescending = true;

	[ObservableProperty]
	private IReadOnlyList<WordDto> _items = [];

	[ObservableProperty]
	private int _totalCount;

	[ObservableProperty]
	private WordsState _state = WordsState.Loading;

	/// <summary>A problem with loading; the list keeps what it had.</summary>
	[ObservableProperty]
	private string _failure = "";

	[ObservableProperty]
	private WordDto? _selected;

	/// <summary>The selected word with every line.</summary>
	[ObservableProperty]
	private WordDto? _details;

	[ObservableProperty]
	private string _detailsMessage = "";

	[ObservableProperty]
	private bool _detailsCanRetry;

	[ObservableProperty]
	private WordDraft? _editing;

	[ObservableProperty]
	private string _editError = "";

	/// <summary>Which word the open editor belongs to.</summary>
	private WordDto? _edited;

	public IReadOnlyList<(WordFilter Filter, string Text)> Chips
	{
		get
		{
			var chips = new List<(WordFilter, string)>();
			if (!string.IsNullOrEmpty(_applied.Search))
				chips.Add((WordFilter.Search, string.Format(Strings.SearchChip, _applied.Search)));
			if (_applied.DictionaryId is { } deck)
				chips.Add((WordFilter.Deck, string.Format(Strings.DeckChip, _decks.Find(deck)?.Name)));
			if (!string.IsNullOrEmpty(_applied.Language))
				chips.Add((WordFilter.Language, string.Format(Strings.LanguageChip, LanguageChoice.NameOf(_applied.Language))));
			if (_applied.DateFrom is { } from)
				chips.Add((WordFilter.From, string.Format(Strings.FromChip, from)));
			if (_applied.DateTo is { } to)
				chips.Add((WordFilter.To, string.Format(Strings.ToChip, to)));
			return chips;
		}
	}

	public bool HasMore => Items.Count < TotalCount;

	/// <summary>What the list was last searched for.</summary>
	public string AppliedSearch => _applied.Search ?? "";

	/// <summary>That the typed filters are not in effect yet, or that a search looks into every line.</summary>
	public string FilterHint
	{
		get
		{
			var search = Search.Trim();
			var changed = (search.Length == 0 ? null : search) != _applied.Search || DeckId != _applied.DictionaryId
				|| (Language.Length == 0 ? null : Language) != _applied.Language
				|| DateFrom?.Date != _applied.DateFrom || DateTo?.Date != _applied.DateTo?.Date;
			return changed ? Strings.MyWordsDraftFilters
				: _applied.Search is not null && TotalCount > 0 ? Strings.MyWordsSearchHint : "";
		}
	}

	public void AddWords() => _navigation.GoTo(AppPage.Decks);

	public Task EnterAsync() => Runner.RunAsync(async () =>
	{
		try
		{
			await _decks.RefreshAsync();
		}
		catch (Exception ex) when (ex is not SessionExpiredException)
		{
			// The page offers Retry instead of loading for ever.
			_retryAppend = false;
			State = WordsState.Failed;
			Failure = Strings.MyWordsStaleResults;
			throw;
		}

		if (_applied.DictionaryId is { } id && _decks.Find(id) is null)
		{
			_applied = _applied with { DictionaryId = null };
			DeckId = null;
			_dialogs.ShowError(Strings.MyWordsDeckUnavailable);
		}

		await LoadAsync();
	});

	public Task ApplyAsync() => Runner.RunAsync(async () =>
	{
		DateError = DateFrom > DateTo ? Strings.InvalidDates : "";
		if (DateError.Length > 0)
			return;

		var search = Search.Trim();
		_applied = new GetWordsPagedRequest
		{
			Search = search.Length == 0 ? null : search,
			DictionaryId = DeckId,
			Language = Language.Length == 0 ? null : Language,
			DateFrom = DateFrom?.Date,
			// The server compares moments, so the chosen day lasts until its last tick.
			DateTo = DateTo?.Date.AddDays(1).AddTicks(-1),
		};
		await LoadAsync();
	});

	public Task QuickFilterAsync(QuickDates range)
	{
		var today = DateTime.Today;
		(DateFrom, DateTo) = range switch
		{
			QuickDates.Today => (today, today),
			QuickDates.Last7Days => (today.AddDays(-6), today),
			QuickDates.Last30Days => (today.AddDays(-29), today),
			QuickDates.AnyTime => (null, null),
			_ => (DateFrom, DateTo),
		};
		return range == QuickDates.Custom ? Task.CompletedTask : ApplyAsync();
	}

	public Task RemoveFilterAsync(WordFilter filter) => Runner.RunAsync(async () =>
	{
		switch (filter)
		{
			case WordFilter.Search:
				Search = "";
				_applied = _applied with { Search = null };
				break;
			case WordFilter.Deck:
				DeckId = null;
				_applied = _applied with { DictionaryId = null };
				break;
			case WordFilter.Language:
				Language = "";
				_applied = _applied with { Language = null };
				break;
			case WordFilter.From:
				DateFrom = null;
				_applied = _applied with { DateFrom = null };
				break;
			default:
				DateTo = null;
				_applied = _applied with { DateTo = null };
				break;
		}

		await LoadAsync();
	});

	public Task ResetAsync() => Runner.RunAsync(async () =>
	{
		Search = Language = DateError = "";
		DeckId = null;
		DateFrom = DateTo = null;
		SortBy = WordSortBy.DateAdded;
		SortDescending = true;
		_applied = new GetWordsPagedRequest();
		await LoadAsync();
	});

	public Task SortAsync(WordSortBy column) => Runner.RunAsync(async () =>
	{
		SortDescending = SortBy == column && !SortDescending;
		SortBy = column;
		await LoadAsync();
	});

	public Task LoadMoreAsync() => HasMore && Failure.Length == 0
		? Runner.RunAsync(() => LoadAsync(append: true))
		: Task.CompletedTask;

	public Task RetryAsync() => Runner.RunAsync(async () =>
	{
		if (!_retryAppend)
			await _decks.RefreshAsync();
		await LoadAsync(_retryAppend);
	});

	public async Task SelectAsync(WordDto? word)
	{
		var version = ++_detailsVersion;
		Selected = word;
		Details = null;
		DetailsCanRetry = false;
		if (word is null)
		{
			DetailsMessage = Strings.MyWordsSelectWord;
			return;
		}

		DetailsMessage = Strings.MyWordsLoadingWord;
		// Not through the runner: the list stays usable and only the latest selection counts.
		try
		{
			var full = await _client.GetByIdAsync(word.Id);
			if (version != _detailsVersion)
				return;

			Details = full;
			DetailsMessage = full is null ? Strings.MyWordsUnavailableWord : "";
		}
		catch (SessionExpiredException)
		{
			await Runner.RunAsync(() => throw new SessionExpiredException());
		}
		catch (Exception ex)
		{
			ErrorLog.Write(ex);
			if (version != _detailsVersion)
				return;

			DetailsMessage = Strings.MyWordsDetailsFailed;
			DetailsCanRetry = true;
		}
	}

	public Task EditAsync() => Runner.RunAsync(async () =>
	{
		if (Selected is not { } selected)
			return;

		if (await _client.GetByIdAsync(selected.Id) is not { } word)
		{
			_dialogs.ShowError(Strings.MissingWord);
			await ReloadKeepingPlaceAsync(selected.Id);
			return;
		}

		_edited = word;
		EditError = "";
		Editing = WordDraft.Of(word);
	});

	public void CancelEdit() => Editing = null;

	public Task SaveEditAsync() => Runner.RunAsync(async () =>
	{
		if (Editing is not { } draft || _edited is not { } word)
			return;

		EditError = draft.Problem() ?? "";
		if (EditError.Length > 0)
			return;

		var result = await _client.UpdateAsync(new UpdateWordRequest(word.Id, draft.Value.Trim(), draft.Translations(), word.DateModified));
		if (!result.Successful)
		{
			// The typed text stays for every failure it can be fixed after.
			if (result.ErrorCode is not (ErrorCodes.Word.Stale or ErrorCodes.Word.NotFound))
			{
				EditError = Messages.Of(result);
				return;
			}

			_dialogs.ShowError(Messages.Of(result));
		}

		Editing = null;
		_training.Invalidate();
		await ReloadKeepingPlaceAsync(word.Id);
		// Saved, but the list no longer shows it: say so, or it looks lost.
		if (result.Successful && State != WordsState.Failed && Selected?.Id != word.Id)
			_dialogs.ShowInfo(Strings.MyWordsSavedMoved);
	});

	public Task DeleteAsync() => Runner.RunAsync(async () =>
	{
		if (Selected is not { } word)
			return;

		if (!_settings.SkipDeleteConfirmation)
		{
			var message = $"{word.Value}\n\n{Strings.DeleteWordWarning}";
			var (confirmed, skip) = await _dialogs.ConfirmSkippableAsync(Strings.DeleteCardTitle, message, Strings.Delete);
			if (!confirmed)
				return;

			if (skip)
				_settings.SkipDeleteConfirmation = true;
		}

		var result = await _client.DeleteAsync(word.Id);
		if (!result.Successful)
		{
			_dialogs.ShowError(Messages.Of(result));
			return;
		}

		_training.Invalidate();
		await ReloadKeepingPlaceAsync(null);
	});

	// After a change the same number of batches is loaded again and the same word selected.
	private async Task ReloadKeepingPlaceAsync(int? selectId)
	{
		if (await LoadAsync(restorePages: _page))
			await SelectAsync(Items.FirstOrDefault(word => word.Id == selectId));
	}

	private async Task<bool> LoadAsync(bool append = false, int restorePages = 1)
	{
		var page = append ? _page + 1 : 1;
		var request = _applied with { Page = page, PageSize = BatchSize, SortBy = SortBy, SortDesc = SortDescending };
		Failure = "";
		State = WordsState.Loading;
		try
		{
			var result = await _client.GetPagedAsync(request);
			List<WordDto> items = append ? [.. _words, .. result.Items] : [.. result.Items];
			while (!append && result.HasNextPage && page < restorePages)
			{
				result = await _client.GetPagedAsync(request with { Page = ++page });
				items.AddRange(result.Items);
			}

			var state = WordsState.Ready;
			if (result.TotalCount == 0)
				state = (await _client.GetPagedAsync(new GetWordsPagedRequest { PageSize = 1 })).TotalCount == 0
					? WordsState.Empty
					: WordsState.NoMatches;

			_page = page;
			_retryAppend = false;
			_words = [.. items.DistinctBy(word => word.Id)];
			TotalCount = result.TotalCount;
			Items = _words;
			State = state;
			if (!append)
				await SelectAsync(null);
			return true;
		}
		catch (SessionExpiredException)
		{
			throw;
		}
		catch (Exception ex)
		{
			ErrorLog.Write(ex);
			_retryAppend = append;
			State = WordsState.Failed;
			Failure = append ? Strings.MyWordsLoadMoreFailed : Strings.MyWordsStaleResults;
			return false;
		}
	}
}
