using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApplicationTests;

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
