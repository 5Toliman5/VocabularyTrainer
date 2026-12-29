using System.Globalization;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	public class WeightBasedAlgorithm(IWordWeightBasedParamsRepository weightRepository) : IWordTrainingAlgorithm
	{
		public const string Code = AlgorithmCodes.WeightBased;
		public const int MaxWeight = 10;
		public const int NewCardWeight = MaxWeight / 2;

		private const int MinWordWeight = 0;
		private const double MinExclusiveUniformSample = 1e-12;

		public AlgorithmInfo Info { get; } = new(
			Code,
			"Weight-based",
			"Each word carries an integer weight; words with higher weight are shown more often. " +
			"Weight goes up on incorrect answers and down on correct ones.",
			AlgorithmCost.Free,
			[ReviewGrade.Again, ReviewGrade.Good]);

		public async Task<List<int>> GetCandidateIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc, TargetKind target)
		{
			var pool = await weightRepository.GetCandidatePoolAsync(userId, dictionaryId, target);

			var samples = new PriorityQueue<int, double>();

			// Negative keys put the worst retained sample first for eviction.
			foreach (var entry in pool)
			{
				var key = Math.Log(SafeUniform()) / ((entry.Weight ?? NewCardWeight) + 1);

				samples.Enqueue(entry.WordId, key);

				if (samples.Count > limit) samples.Dequeue();
			}

			var ids = new List<int>(samples.Count);

			while (samples.TryDequeue(out var id, out _))
			{
				ids.Add(id);
			}

			ids.Reverse();

			return ids;
		}

		public async Task ApplyReviewAsync(int wordId, ReviewGrade grade, TargetKind target)
		{
			var current = (await weightRepository.GetAsync(wordId, target))?.Weight ?? NewCardWeight;
			var updated = grade switch
			{
				ReviewGrade.Again => Math.Min(MaxWeight, current + 1),
				ReviewGrade.Hard => Math.Min(MaxWeight, current + 1),
				ReviewGrade.Good => Math.Max(MinWordWeight, current - 1),
				ReviewGrade.Easy => Math.Max(MinWordWeight, current - 2),
				_ => current,
			};

			await weightRepository.UpsertAsync(wordId, updated, target);
		}

		public async Task<string> CaptureStateAsync(int wordId, TargetKind target)
		{
			var current = await weightRepository.GetAsync(wordId, target);

			return current?.Weight.ToString(CultureInfo.InvariantCulture) ?? AlgorithmStates.None;
		}

		public Task RestoreStateAsync(int wordId, string state, TargetKind target)
		{
			if (state == AlgorithmStates.None) return weightRepository.DeleteAsync(wordId, target);

			return weightRepository.UpsertAsync(wordId, int.Parse(state, CultureInfo.InvariantCulture), target);
		}

		// NextDouble() can be 0; -log(0) is undefined.
		private static double SafeUniform()
		{
			var uniformSample = Random.Shared.NextDouble();

			return uniformSample <= 0
				? MinExclusiveUniformSample
				: uniformSample;
		}
	}
}
