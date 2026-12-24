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

		public async Task<List<int>> GetCandidateIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc)
		{
			var pool = await weightRepository.GetCandidatePoolAsync(userId, dictionaryId);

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

		public async Task ApplyReviewAsync(WordDto card, ReviewGrade grade)
		{
			var current = (await weightRepository.GetAsync(card.Id))?.Weight ?? NewCardWeight;
			var updated = grade switch
			{
				ReviewGrade.Again => Math.Min(MaxWeight, current + 1),
				ReviewGrade.Hard => Math.Min(MaxWeight, current + 1),
				ReviewGrade.Good => Math.Max(MinWordWeight, current - 1),
				ReviewGrade.Easy => Math.Max(MinWordWeight, current - 2),
				_ => current,
			};

			await weightRepository.UpsertAsync(card.Id, updated);
		}

		public async Task<string> CaptureStateAsync(int wordId)
		{
			var current = await weightRepository.GetAsync(wordId);

			return current?.Weight.ToString(CultureInfo.InvariantCulture) ?? AlgorithmStates.None;
		}

		public Task RestoreStateAsync(int wordId, string state)
		{
			if (state == AlgorithmStates.None) return weightRepository.DeleteAsync(wordId);

			return weightRepository.UpsertAsync(wordId, int.Parse(state, CultureInfo.InvariantCulture));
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
