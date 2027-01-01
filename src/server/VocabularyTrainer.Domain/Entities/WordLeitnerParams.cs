using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Entities
{
	public class WordLeitnerParams : IScheduledCardState
	{
		public int WordId { get; set; }
		public TargetKind TargetKind { get; set; }
		public int Level { get; set; }
		public DateTime? NextDueAt { get; set; }
		public Word Word { get; set; } = null!;
	}
}
