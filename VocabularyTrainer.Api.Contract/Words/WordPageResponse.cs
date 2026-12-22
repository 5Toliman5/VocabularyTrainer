namespace VocabularyTrainer.Api.Contract.Words
{
	public record WordPageResponse(
		IReadOnlyList<WordPageItem> Items,
		int TotalCount,
		int Page,
		int PageSize,
		int TotalPages,
		bool HasPreviousPage,
		bool HasNextPage
	);
}
