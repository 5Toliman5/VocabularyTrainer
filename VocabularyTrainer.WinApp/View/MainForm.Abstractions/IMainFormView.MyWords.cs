using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinApp.View
{
	public partial interface IMainFormView
	{
		event EventHandler? MyWordsPageEntered;
		event EventHandler? ApplyWordFilterRequested;
		event EventHandler? PreviousWordPageRequested;
		event EventHandler? NextWordPageRequested;
		event EventHandler? EditWordRequested;
		event EventHandler? DeleteMyWordsWordRequested;
		event EventHandler<string>? MyWordsSortChanged;
		event EventHandler? ResetWordFilterRequested;
		event EventHandler? MyWordsSelectionChanged;
		event EventHandler? MyWordsPageSizeChanged;
		event EventHandler? RetryMyWordsRequested;
		event EventHandler<string>? RemoveMyWordsFilterRequested;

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
		void ShowMyWordDetails(WordDto? word, string message);
		void ShowMyWordsFilters(GetWordsPagedRequest filters);
		void ClearMyWordsFilter(string filter);
		void SetMyWordsLoading(bool loading);
		void ShowMyWordsStatus(string message, bool retry, bool stale = false);
		void ShowMyWordsDateError(string message);
		bool SelectMyWord(int wordId, int firstVisibleRow);
	}
}
