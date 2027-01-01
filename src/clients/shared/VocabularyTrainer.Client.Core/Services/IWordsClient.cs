using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface IWordsClient
	{
		Task<List<WordDto>> GetAllAsync(int? deckId = null);
		Task<WordDto?> GetByIdAsync(int wordId);
		Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request);
		Task<Result<int>> AddAsync(AddWordRequest request);
		Task<Result> UpdateAsync(UpdateWordRequest request);
		Task<Result> DeleteAsync(int wordId);
	}
}
