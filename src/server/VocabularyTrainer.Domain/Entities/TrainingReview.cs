using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Entities
{
	public sealed class TrainingReview
	{
		public long Id { get; set; }
		public int UserId { get; set; }
		public Guid ReviewId { get; set; }

		public int WordId { get; set; }
		public int DictionaryId { get; set; }

		public string AlgorithmCode { get; set; }
		public ReviewGrade Grade { get; set; }
		public DateTime ReviewedAt { get; set; }

		public TargetKind? TargetKind { get; set; }

		// Null in both: the client did not say.
		public bool? AnswerShown { get; set; }
		public GradeSource? GradeSource { get; set; }

		// The word's DateModified when it was answered; a later one means the card has changed since.
		public DateTime? ContentDate { get; set; }

		// The algorithm's parameters before this review; null when it cannot be undone.
		public string PreviousState { get; set; }
	}
}
