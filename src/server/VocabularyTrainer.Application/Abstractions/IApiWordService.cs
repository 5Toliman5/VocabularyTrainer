using Common.Wrappers;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Abstractions
{
	public interface IApiWordService
	{
		Task<WordDto?> GetByIdAsync(int wordId, int userId);

		Task<List<WordDto>> GetAllAsync(int userId, int? dictionaryId = null);
		Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request);
		Task<Result<int>> AddAsync(AddWordRequest request);
		Task<Result> UpdateAsync(UpdateWordRequest request);
		Task<Result> DeleteAsync(int wordId, int userId);
	}
}
