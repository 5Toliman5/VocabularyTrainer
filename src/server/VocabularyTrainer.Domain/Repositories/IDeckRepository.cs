using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Repositories
{
	public interface IDeckRepository
	{
		Task<List<DeckDto>> GetAllAsync(int userId);

		Task<DeckDto?> GetByIdAsync(int deckId, int userId);

		Task<int> AddAsync(AddDeckRequest request, int algorithmPersistenceId);

		Task<int> UpdateAsync(UpdateDeckRequest request, int algorithmPersistenceId);

		Task<bool> DeleteAsync(int deckId, int userId);
	}
}
