using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

/// <summary>The wording that differs per training algorithm: a new algorithm is one more entry here.</summary>
/// <remarks>How an algorithm behaves is not repeated here: the server declares it.</remarks>
public sealed record AlgorithmPresentation(string Code, Func<string> Name, Func<string> Summary, Func<string> HelpTitle, Func<string> HelpText, Func<string> Again, Func<string> Good)
{
	public static IReadOnlyList<AlgorithmPresentation> All { get; } =
	[
		new(AlgorithmCodes.WeightBased, () => Strings.TrainingAlgorithmWeight, () => Strings.AlgorithmSummaryWeight, () => Strings.TrainingHelpWeightTitle, () => Strings.TrainingHelpWeight,
			() => Strings.DontRememberGrade, () => Strings.RememberGrade),
		new(AlgorithmCodes.Fsrs, () => Strings.TrainingAlgorithmFsrs, () => Strings.AlgorithmSummaryFsrs, () => Strings.TrainingHelpFsrsTitle, () => Strings.TrainingHelpFsrs,
			() => Strings.AgainGrade, () => Strings.GoodGrade),
		new(AlgorithmCodes.Leitner, () => Strings.TrainingAlgorithmLeitner, () => Strings.AlgorithmSummaryLeitner, () => Strings.TrainingHelpLeitnerTitle, () => Strings.TrainingHelpLeitner,
			() => Strings.DontRememberGrade, () => Strings.RememberGrade),
	];

	public static AlgorithmPresentation? Find(string? code) =>
		All.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));

	public static string GradeName(ReviewGrade grade, string? code) => grade switch
	{
		ReviewGrade.Again => Find(code)?.Again() ?? Strings.DontRememberGrade,
		ReviewGrade.Hard => Strings.HardGrade,
		ReviewGrade.Good => Find(code)?.Good() ?? Strings.RememberGrade,
		_ => Strings.EasyGrade,
	};
}
