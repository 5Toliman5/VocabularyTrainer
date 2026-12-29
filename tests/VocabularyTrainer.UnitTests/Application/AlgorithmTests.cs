using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

public class Sm2AlgorithmTests
{
	private readonly IWordSm2ParamsRepository _repository = Substitute.For<IWordSm2ParamsRepository>();
	private readonly Sm2Algorithm _algorithm;
	private WordSm2Params? _saved;

	public Sm2AlgorithmTests()
	{
		_repository.UpsertAsync(Arg.Do<WordSm2Params>(value => _saved = value)).Returns(Task.CompletedTask);
		_algorithm = new Sm2Algorithm(_repository);
	}

	private void Prior(int repetitions, int interval, decimal ease, int lapses = 0, DateTime? due = null) =>
		_repository.GetAsync(1, TargetKind.Recognition).Returns(new WordSm2Params
		{
			WordId = 1,
			Repetitions = repetitions,
			IntervalDays = interval,
			EaseFactor = ease,
			Lapses = lapses,
			NextDueAt = due ?? DateTime.UtcNow.AddDays(-1),
		});

	private Task ReviewAsync(ReviewGrade grade) => _algorithm.ApplyReviewAsync(1, grade, TargetKind.Recognition);

	[Theory]
	[InlineData(ReviewGrade.Hard, 2.36, 1, 1, 0)]
	[InlineData(ReviewGrade.Good, 2.50, 1, 1, 0)]
	[InlineData(ReviewGrade.Easy, 2.60, 1, 1, 0)]
	[InlineData(ReviewGrade.Again, 1.70, 0, 1, 1)]
	public async Task FirstReview(ReviewGrade grade, double ease, int repetitions, int interval, int lapses)
	{
		await ReviewAsync(grade);

		Assert.NotNull(_saved);
		Assert.Equal((decimal)ease, _saved.EaseFactor);
		Assert.Equal(repetitions, _saved.Repetitions);
		Assert.Equal(interval, _saved.IntervalDays);
		Assert.Equal(lapses, _saved.Lapses);
		Assert.Equal(_saved.LastReviewedAt!.Value.AddDays(interval), _saved.NextDueAt);
	}

	[Fact]
	public async Task SecondSuccessfulReview_WaitsSixDays()
	{
		Prior(1, 1, 2.50m);

		await ReviewAsync(ReviewGrade.Good);

		Assert.Equal((2, 6), (_saved!.Repetitions, _saved.IntervalDays));
	}

	[Theory]
	[InlineData(6, 2.50, 15)]
	[InlineData(5, 2.50, 13)]
	[InlineData(0, 2.50, 1)]
	public async Task LaterReview_MultipliesIntervalByEaseRoundingAwayFromZero(int interval, double ease, int expected)
	{
		Prior(2, interval, (decimal)ease);

		await ReviewAsync(ReviewGrade.Good);

		Assert.Equal(expected, _saved!.IntervalDays);
		Assert.Equal(3, _saved.Repetitions);
	}

	[Fact]
	public async Task Ease_NeverDropsBelowMinimum()
	{
		Prior(4, 30, Sm2Algorithm.MinEaseFactor, lapses: 2);

		await ReviewAsync(ReviewGrade.Again);

		Assert.Equal(Sm2Algorithm.MinEaseFactor, _saved!.EaseFactor);
		Assert.Equal((0, 1, 3), (_saved.Repetitions, _saved.IntervalDays, _saved.Lapses));
	}

	[Theory]
	[InlineData(ReviewGrade.Hard)]
	[InlineData(ReviewGrade.Good)]
	[InlineData(ReviewGrade.Easy)]
	public async Task EarlySuccessfulReview_KeepsTheSchedule(ReviewGrade grade)
	{
		Prior(3, 15, 2.50m, due: DateTime.UtcNow.AddDays(5));

		await ReviewAsync(grade);

		Assert.Null(_saved);
	}

	[Fact]
	public async Task EarlyFailure_ResetsTheSchedule()
	{
		Prior(3, 15, 2.50m, due: DateTime.UtcNow.AddDays(5));

		await ReviewAsync(ReviewGrade.Again);

		Assert.Equal((0, 1), (_saved!.Repetitions, _saved.IntervalDays));
	}

	[Fact]
	public async Task UnknownGrade_Throws()
	{
		await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ReviewAsync((ReviewGrade)9));
	}

	[Fact]
	public async Task Queries_DelegateToTheRepository()
	{
		var due = DateTime.UtcNow;
		_repository.GetDueIdsAsync(1, 2, 3, due.Date, TargetKind.Recognition).Returns([4]);
		_repository.GetEarlyIdsAsync(1, 2, 3, 5, TargetKind.Recognition).Returns([6]);
		_repository.GetNextDueAtAsync(1, 2, TargetKind.Recognition).Returns(due);

		Assert.Equal([4], await _algorithm.GetCandidateIdsAsync(1, 2, 3, due.Date, TargetKind.Recognition));
		Assert.Equal([6], await _algorithm.GetEarlyCandidateIdsAsync(1, 2, 3, 5, TargetKind.Recognition));
		Assert.Equal(due, await _algorithm.GetNextDueAtAsync(1, 2, TargetKind.Recognition));
		Assert.Equal(4, _algorithm.Info.SupportedGrades.Count);
	}
}

public class WeightBasedAlgorithmTests
{
	private readonly IWordWeightBasedParamsRepository _repository = Substitute.For<IWordWeightBasedParamsRepository>();
	private readonly WeightBasedAlgorithm _algorithm;

	public WeightBasedAlgorithmTests() => _algorithm = new WeightBasedAlgorithm(_repository);

	[Theory]
	[InlineData(3, ReviewGrade.Again, 4)]
	[InlineData(3, ReviewGrade.Hard, 4)]
	[InlineData(3, ReviewGrade.Good, 2)]
	[InlineData(3, ReviewGrade.Easy, 1)]
	[InlineData(3, (ReviewGrade)9, 3)]
	[InlineData(WeightBasedAlgorithm.MaxWeight, ReviewGrade.Again, WeightBasedAlgorithm.MaxWeight)]
	[InlineData(0, ReviewGrade.Good, 0)]
	[InlineData(1, ReviewGrade.Easy, 0)]
	public async Task ApplyReview_MovesWeightWithinBounds(int current, ReviewGrade grade, int expected)
	{
		_repository.GetAsync(1, TargetKind.Recognition).Returns(new WordWeightBasedParams { WordId = 1, Weight = current });

		await _algorithm.ApplyReviewAsync(1, grade, TargetKind.Recognition);

		await _repository.Received(1).UpsertAsync(1, expected, TargetKind.Recognition);
	}

	[Fact]
	public async Task ApplyReview_NewCardStartsFromTheMiddle()
	{
		await _algorithm.ApplyReviewAsync(1, ReviewGrade.Good, TargetKind.Recognition);

		await _repository.Received(1).UpsertAsync(1, WeightBasedAlgorithm.NewCardWeight - 1, TargetKind.Recognition);
	}

	[Theory]
	[InlineData(3, 3)]
	[InlineData(10, 5)]
	[InlineData(1, 1)]
	public async Task Candidates_AreDistinctAndLimited(int limit, int expected)
	{
		_repository.GetCandidatePoolAsync(1, 2, TargetKind.Recognition)
			.Returns([(1, 0), (2, 10), (3, null), (4, 2), (5, 7)]);

		var ids = await _algorithm.GetCandidateIdsAsync(1, 2, limit, DateTime.UtcNow.Date, TargetKind.Recognition);

		Assert.Equal(expected, ids.Count);
		Assert.Equal(expected, ids.Distinct().Count());
		Assert.All(ids, id => Assert.InRange(id, 1, 5));
	}

	[Fact]
	public async Task Candidates_EmptyPool()
	{
		_repository.GetCandidatePoolAsync(1, 2, TargetKind.Recognition).Returns([]);

		Assert.Empty(await _algorithm.GetCandidateIdsAsync(1, 2, 5, DateTime.UtcNow.Date, TargetKind.Recognition));
	}

	[Fact]
	public async Task HeavierWords_ComeFirstMoreOften()
	{
		_repository.GetCandidatePoolAsync(1, 2, TargetKind.Recognition).Returns([(1, 0), (2, 10)]);
		var heavyFirst = 0;

		for (var i = 0; i < 2000; i++)
		{
			var ids = await _algorithm.GetCandidateIdsAsync(1, 2, 2, DateTime.UtcNow.Date, TargetKind.Recognition);
			if (ids[0] == 2) heavyFirst++;
		}

		// Expected share is 11/12; the bounds leave a wide margin for chance.
		Assert.InRange(heavyFirst, 1700, 1960);
	}
}

public class AlgorithmRegistryTests
{
	private static IWordTrainingAlgorithm Stub(string code, string name, AlgorithmCost cost)
	{
		var algorithm = Substitute.For<IWordTrainingAlgorithm>();
		algorithm.Info.Returns(new AlgorithmInfo(code, name, "d", cost, []));
		return algorithm;
	}

	[Fact]
	public void OrdersByCostThenName_AndLooksUpIgnoringCase()
	{
		var premium = Stub("p", "A", AlgorithmCost.Premium);
		var second = Stub("b", "B", AlgorithmCost.Free);
		var first = Stub("a", "A", AlgorithmCost.Free);
		var registry = new TrainingAlgorithmRegistry([premium, second, first]);

		Assert.Equal([first, second, premium], registry.All);
		Assert.Equal(["a", "b", "p"], registry.AllInfos.Select(info => info.Code));
		Assert.Same(first, registry.GetByCode("A"));
		Assert.True(registry.IsKnown("P"));
		Assert.False(registry.IsKnown("zzz"));
		Assert.Throws<InvalidOperationException>(() => registry.GetByCode("zzz"));
		Assert.Same(registry.AllInfos, new AlgorithmService(registry).GetAll());
	}

	[Fact]
	public async Task Seeder_EnsuresEveryAlgorithmExists()
	{
		var repository = Substitute.For<IAlgorithmRepository>();
		var registry = new TrainingAlgorithmRegistry([Stub("a", "A", AlgorithmCost.Free), Stub("b", "B", AlgorithmCost.Free)]);

		await new AlgorithmsSeeder(registry, repository).SeedAsync();

		await repository.Received(1).EnsureExistsAsync("a");
		await repository.Received(1).EnsureExistsAsync("b");
	}
}
