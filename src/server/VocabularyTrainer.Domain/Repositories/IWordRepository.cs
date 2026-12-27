using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IWordRepository
	{
		Task<WordDto?> GetByIdAsync(int wordId, int userId);

		Task<List<WordDto>> GetAllAsync(int userId, int? dictionaryId = null);

		Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request);

		Task<List<WordDto>> GetByIdsAsync(int userId, IReadOnlyCollection<int> wordIds);

		Task<int> AddAsync(AddWordRequest request, string normalizedText);

		Task<bool> UpdateAsync(UpdateWordRequest request, string normalizedText);

		Task<int> DeleteAsync(int wordId, int userId);
	}
}
