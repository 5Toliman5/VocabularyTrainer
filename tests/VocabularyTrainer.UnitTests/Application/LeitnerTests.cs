using NSubstitute;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.UnitTests.Application;

public class LeitnerTests
{
	private static readonly DateTime Now = new(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);

	[Theory]
	[InlineData(null, ReviewGrade.Good, 1, 1)]
	[InlineData(null, ReviewGrade.Again, 1, 1)]
	[InlineData(1, ReviewGrade.Good, 2, 3)]
	[InlineData(2, ReviewGrade.Good, 3, 7)]
	[InlineData(3, ReviewGrade.Good, 4, 14)]
	[InlineData(4, ReviewGrade.Good, 5, 30)]
	[InlineData(5, ReviewGrade.Good, 5, 30)]
	[InlineData(1, ReviewGrade.Again, 1, 1)]
	[InlineData(5, ReviewGrade.Again, 1, 1)]
	public void DueCard_MovesByTheTable(int? level, ReviewGrade grade, int expected, int days)
	{
		var dueAt = level is null ? (DateTime?)null : Now.AddDays(-2);

		Assert.Equal((expected, Now.AddDays(days)), LeitnerBoxes.Next(level, dueAt, grade, Now));
	}

	[Fact]
	public void Card_DueRightNow_IsNotEarly() =>
		Assert.Equal((4, Now.AddDays(14)), LeitnerBoxes.Next(3, Now, ReviewGrade.Good, Now));

	[Fact]
	public void EarlyGood_LeavesTheCard_AndEarlyAgain_SendsItToTheFirstBox()
	{
		Assert.Null(LeitnerBoxes.Next(3, Now.AddTicks(1), ReviewGrade.Good, Now));
		Assert.Equal((1, Now.AddDays(1)), LeitnerBoxes.Next(3, Now.AddDays(5), ReviewGrade.Again, Now));
	}

	[Theory]
	[InlineData(ReviewGrade.Hard)]
	[InlineData(ReviewGrade.Easy)]
	public void OtherGrades_AreRefused(ReviewGrade grade) =>
		Assert.Throws<ArgumentOutOfRangeException>(() => LeitnerBoxes.Next(1, Now, grade, Now));

	[Fact]
	public async Task State_IsCapturedAndPutBack()
	{
		var repository = Substitute.For<IWordLeitnerParamsRepository>();
		var algorithm = new LeitnerAlgorithm(repository);

		Assert.Equal(AlgorithmStates.None, await algorithm.CaptureStateAsync(7, TargetKind.Listening));
		await algorithm.RestoreStateAsync(7, AlgorithmStates.None, TargetKind.Listening);
		await repository.Received().DeleteAsync(7, TargetKind.Listening);

		repository.GetAsync(7, TargetKind.Listening).Returns(new WordLeitnerParams { WordId = 7, Level = 4, NextDueAt = Now });
		var state = await algorithm.CaptureStateAsync(7, TargetKind.Listening);
		await algorithm.RestoreStateAsync(7, state, TargetKind.Listening);

		await repository.Received().UpsertAsync(Arg.Is<WordLeitnerParams>(p =>
			p.WordId == 7 && p.TargetKind == TargetKind.Listening && p.Level == 4 && p.NextDueAt == Now));
	}
}
