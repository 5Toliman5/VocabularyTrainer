using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Features.Words
{
	public enum WordFilter
	{
		Search,
		Deck,
		Language,
		From,
		To,
	}

	public interface IMyWordsView
	{
		event EventHandler? MyWordsPageEntered;
		event EventHandler? ApplyWordFilterRequested;
		event EventHandler? NextWordPageRequested;
		event EventHandler? EditWordRequested;
		event EventHandler? DeleteMyWordsWordRequested;
		event EventHandler<WordSortBy>? MyWordsSortChanged;
		event EventHandler? ResetWordFilterRequested;
		event EventHandler? MyWordsSelectionChanged;
		event EventHandler? MyWordsPageSizeChanged;
		event EventHandler? RetryMyWordsRequested;
		event EventHandler<WordFilter>? RemoveMyWordsFilterRequested;

		int? MyWordsDictionaryId { get; }
		string MyWordsLanguage { get; }
		string MyWordsSearch { get; }
		DateTime? MyWordsDateFrom { get; }
		DateTime? MyWordsDateTo { get; }
		WordDto SelectedMyWordsWord { get; }
		int MyWordsPageSize { get; }
		int MyWordsFirstVisibleRow { get; }

		UpdateWordRequest? EditWord(WordDto word);

		void LoadMyWordsPage(PagedResult<WordDto> result, bool append = false);
		void ResetMyWordsFilters();
		void ShowMyWordDetails(WordDto? word, string message, bool canRetry = false);
		void ShowMyWordsFilters(GetWordsPagedRequest filters);
		void ClearMyWordsFilter(WordFilter filter);
		void SetMyWordsLoading(bool loading);
		void ShowMyWordsStatus(string message, bool retry, bool stale = false);
		void ShowMyWordsDateError(string message);
		bool SelectMyWord(int wordId, int firstVisibleRow);
	}
}
