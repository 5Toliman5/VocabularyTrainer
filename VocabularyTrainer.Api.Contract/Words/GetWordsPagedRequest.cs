using System.ComponentModel.DataAnnotations;

namespace VocabularyTrainer.Api.Contract.Words
{
	public record GetWordsPagedRequest
	{
		[Range(1, 10000000)]
		public int Page { get; init; } = 1;

		[Range(1, 200)]
		public int PageSize { get; init; } = 10;
		public int? DictionaryId { get; init; }
		public string? Language { get; init; }
		public string? Search { get; init; }
		public DateTime? DateFrom { get; init; }
		public DateTime? DateTo { get; init; }
		public WordSortBy SortBy { get; init; } = WordSortBy.DateAdded;
		public bool SortDesc { get; init; } = true;
	}
}

