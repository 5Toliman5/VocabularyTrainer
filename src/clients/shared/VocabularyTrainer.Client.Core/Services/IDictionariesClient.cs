using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface IDictionariesClient
	{
		Task<List<DictionaryDto>> GetAllAsync();
		Task<DictionaryDto?> GetByIdAsync(int dictionaryId);
		Task<Result<DictionaryDto>> AddAsync(AddDictionaryRequest request);
		Task<Result> UpdateAsync(UpdateDictionaryRequest request);
		Task<Result> DeleteAsync(int dictionaryId);
	}
}
