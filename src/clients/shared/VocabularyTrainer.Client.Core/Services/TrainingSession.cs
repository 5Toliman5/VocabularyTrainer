using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	internal sealed class TrainingSession
	{
		public Guid ReviewId { get; set; }
		public List<WordDto> Words { get; } = [];
		public WordDto? CurrentWord { get; set; }
		public bool EarlyBatch { get; set; }
		public Stack<AnsweredCard> Answered { get; } = [];

		public DictionaryScope Scope { get; set; } = DictionaryScope.All;
	}

	internal sealed record AnsweredCard(WordDto Card, Guid ReviewId, bool Requeued);
}
