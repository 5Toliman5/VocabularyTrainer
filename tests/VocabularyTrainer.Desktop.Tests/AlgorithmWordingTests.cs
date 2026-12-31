using System.Globalization;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;

namespace VocabularyTrainer.Desktop.Tests;

public class AlgorithmWordingTests
{
	[Theory]
	[InlineData("en")]
	[InlineData("ru")]
	[InlineData("de")]
	[InlineData("es")]
	public void EveryAlgorithm_IsWordedInEveryLanguage(string language)
	{
		var previous = CultureInfo.CurrentUICulture;
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
		try
		{
			Assert.Equal(
				[AlgorithmCodes.Fsrs, AlgorithmCodes.Leitner, AlgorithmCodes.WeightBased],
				AlgorithmPresentation.All.Select(item => item.Code).Order(StringComparer.Ordinal));
			Assert.All(AlgorithmPresentation.All, item => Assert.All(
				new[] { item.Name(), item.Summary(), item.HelpTitle(), item.HelpText(), item.Again(), item.Good() },
				text => Assert.False(string.IsNullOrWhiteSpace(text))));
		}
		finally
		{
			CultureInfo.CurrentUICulture = previous;
		}
	}

	[Theory]
	[InlineData("ru", "Не помню", "Помню", "коробок")]
	[InlineData("en", "Don't remember", "Remember", "boxes")]
	public void Leitner_HasItsOwnHelpAndTwoPlainGrades(string language, string again, string good, string help)
	{
		var previous = CultureInfo.CurrentUICulture;
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
		try
		{
			Assert.Equal(again, AlgorithmPresentation.GradeName(ReviewGrade.Again, AlgorithmCodes.Leitner));
			Assert.Equal(good, AlgorithmPresentation.GradeName(ReviewGrade.Good, AlgorithmCodes.Leitner));
			Assert.Contains(help, AlgorithmPresentation.Find(AlgorithmCodes.Leitner)!.HelpText());
		}
		finally
		{
			CultureInfo.CurrentUICulture = previous;
		}
	}
}
