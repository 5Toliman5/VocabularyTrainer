using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Entities
{
	public class WordFsrsParams : IScheduledCardState
	{
		public int WordId { get; set; }
		public TargetKind TargetKind { get; set; }
		public double Stability { get; set; }
		public double Difficulty { get; set; }
		public int Lapses { get; set; }
		public DateTime? LastReviewedAt { get; set; }
		public DateTime? NextDueAt { get; set; }
		public Word Word { get; set; } = null!;
	}
}
