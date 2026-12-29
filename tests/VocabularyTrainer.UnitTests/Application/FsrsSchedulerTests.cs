using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.UnitTests.Application;

// The reference values are those of py-fsrs (tests/test_basic.py), default parameters, retention 0.9.
public class FsrsSchedulerTests
{
	[Fact]
	public void MemoryState_MatchesPyFsrs()
	{
		ReviewGrade[] grades = [ReviewGrade.Again, ReviewGrade.Good, ReviewGrade.Good, ReviewGrade.Good, ReviewGrade.Good, ReviewGrade.Good];
		int[] elapsed = [0, 0, 1, 3, 8, 21];
		FsrsMemory? memory = null;

		for (var i = 0; i < grades.Length; i++)
			memory = FsrsScheduler.Next(memory, grades[i], elapsed[i]);

		Assert.Equal(53.62691, memory!.Value.Stability, 1e-4);
		Assert.Equal(6.3574867, memory.Value.Difficulty, 1e-4);
	}

	// Only the answers that py-fsrs schedules in days: its minute steps are not used here.
	[Fact]
	public void Intervals_MatchPyFsrs()
	{
		const ReviewGrade good = ReviewGrade.Good, again = ReviewGrade.Again;
		ReviewGrade[] grades = [good, good, good, good, good, good, again, again, good, good, good, good, good];
		int[] intervals = [0, 2, 11, 46, 163, 498, 0, 0, 2, 4, 7, 12, 21];
		FsrsMemory? memory = null;

		for (var i = 0; i < grades.Length; i++)
		{
			memory = FsrsScheduler.Next(memory, grades[i], i == 0 ? 0 : intervals[i - 1]);
			if (intervals[i] > 0)
				Assert.Equal(intervals[i], FsrsScheduler.IntervalDays(memory.Value.Stability));
		}
	}

	[Fact]
	public void RepeatedEasy_ReachesTheLowestDifficulty()
	{
		FsrsMemory? memory = null;

		for (var i = 0; i < 10; i++)
			memory = FsrsScheduler.Next(memory, ReviewGrade.Easy, 0);

		Assert.Equal(1, memory!.Value.Difficulty);
	}

	[Fact]
	public void AnSm2State_KeepsItsIntervalAndEase()
	{
		var usual = FsrsScheduler.FromSm2(30, 2.5m);

		Assert.Equal(30, usual.Stability);
		Assert.Equal(FsrsScheduler.Next(null, ReviewGrade.Good, 0).Difficulty, usual.Difficulty, 1e-9);
		Assert.Equal(10, FsrsScheduler.FromSm2(1, 1.3m).Difficulty, 1e-9);
	}
}
