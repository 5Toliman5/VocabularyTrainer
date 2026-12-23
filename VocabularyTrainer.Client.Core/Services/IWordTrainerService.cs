using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface IWordTrainerService
	{
		// Includes the current word when it belongs to the loaded candidate batch.
		int GetWordsCount();
		// Returns false, without touching the current word/session, when scope is unchanged.
		bool SetScope(DictionaryScope scope);

		// Drops the queued and current words, e.g. after their dictionary was deleted.
		void ResetWords();

		Task LoadWordsAsync();
		Task StartEarlyPracticeAsync();
		Task<DateTime?> GetNextDueAtAsync();
		WordDto? GetCurrentWord();
		Task<WordDto?> GetNewWordAsync();

		Task<Result> AddWordAsync(AddWordRequest request);
		Task<Result> ReviewCurrentWordAsync(ReviewGrade grade);
		Task<Result> DeleteCurrentWordAsync();
	}
}
