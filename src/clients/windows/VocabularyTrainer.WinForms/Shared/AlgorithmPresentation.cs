using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.WinForms.Shared
{
	// Everything the client shows differently per training algorithm: a new algorithm is one more entry here.
	internal sealed record AlgorithmPresentation(
		string Code,
		string Name,
		string DeckName,
		string HelpTitle,
		string HelpText,
		string AgainLabel,
		string GoodLabel,
		string? ScheduledMessage = null)
	{
		public static IReadOnlyList<AlgorithmPresentation> All { get; } =
		[
			new(AlgorithmCodes.WeightBased, Constants.TrainingAlgorithmWeight, Constants.DeckAlgorithmWeight,
				Constants.TrainingHelpWeightTitle, Constants.TrainingHelpWeight, Constants.DontRememberGrade, Constants.RememberGrade),
			new(AlgorithmCodes.Fsrs, Constants.TrainingAlgorithmFsrs, Constants.DeckAlgorithmFsrs,
				Constants.TrainingHelpFsrsTitle, Constants.TrainingHelpFsrs, Constants.AgainGrade, Constants.GoodGrade, Constants.FsrsScheduledMessage),
		];

		// Algorithms that put cards off until a due date, which also makes early practice possible.
		public bool HasSchedule => ScheduledMessage is not null;

		public static AlgorithmPresentation? Find(string? code)
		{
			return All.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
		}
	}
}
