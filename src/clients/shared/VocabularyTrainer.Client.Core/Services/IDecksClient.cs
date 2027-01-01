using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface IDecksClient
	{
		Task<List<DeckDto>> GetAllAsync();
		Task<DeckDto?> GetByIdAsync(int deckId);
		Task<Result<DeckDto>> AddAsync(AddDeckRequest request);
		Task<Result> UpdateAsync(UpdateDeckRequest request);
		Task<Result> DeleteAsync(int deckId);
	}
}
