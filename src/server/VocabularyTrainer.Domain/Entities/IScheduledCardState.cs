using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Domain.Entities
{
	// What the queue of a scheduling algorithm needs to know about a card's state.
	public interface IScheduledCardState
	{
		int WordId { get; }
		TargetKind TargetKind { get; }
		DateTime? NextDueAt { get; }
	}
}
