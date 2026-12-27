namespace VocabularyTrainer.Domain.Models
{
	public record AlgorithmInfo
	(
		string Code,
		string DisplayName,
		string Description,
		AlgorithmCost Cost,
		IReadOnlyList<ReviewGrade> SupportedGrades
	)
	{
		/// <summary>Cards are put off until a due date, so they can also be practised ahead of it.</summary>
		public bool HasSchedule { get; init; }

		/// <summary>Grades after which a client shows the card once more in the same batch.</summary>
		public IReadOnlyList<ReviewGrade> RepeatGrades { get; init; } = [];
	}
}
