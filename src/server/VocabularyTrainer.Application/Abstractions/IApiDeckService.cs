using Common.Wrappers;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Abstractions
{
	public interface IApiDeckService
	{
		Task<List<DeckDto>> GetAllAsync(int userId);
		Task<DeckDto?> GetByIdAsync(int deckId, int userId);
		Task<Result<DeckDto>> AddAsync(AddDeckRequest request);
		Task<Result> UpdateAsync(UpdateDeckRequest request);
		Task<Result> DeleteAsync(int deckId, int userId);
	}
}
