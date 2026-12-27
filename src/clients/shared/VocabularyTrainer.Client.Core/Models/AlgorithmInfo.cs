namespace VocabularyTrainer.Client.Core.Models
{
	public record AlgorithmInfo
	(
		string Code,
		string DisplayName,
		string Description,
		AlgorithmCost Cost,
		IReadOnlyList<ReviewGrade> SupportedGrades,
		bool HasSchedule = false
	);
}
