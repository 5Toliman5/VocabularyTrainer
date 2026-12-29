using System.Text.Json;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	public class Sm2Algorithm(IWordSm2ParamsRepository sm2Repository) : IScheduledTrainingAlgorithm
	{
		public const string Code = AlgorithmCodes.Sm2;
		public const decimal MinEaseFactor = 1.30m;
		public const decimal DefaultEaseFactor = 2.50m;

		private const int ResponseQualityAgain = 0;
		private const int ResponseQualityHard = 3;
		private const int ResponseQualityGood = 4;
		private const int ResponseQualityEasy = 5;
		private const int MaxResponseQuality = 5;
		private const int MinimumSuccessfulResponseQuality = 3;
		private const int FirstRepetitionIntervalDays = 1;
		private const int SecondRepetitionIntervalDays = 6;
		private const int MinimumScheduledIntervalDays = 1;
		private const decimal EaseAdjustmentBase = 0.1m;
		private const decimal EaseAdjustmentLinearMultiplier = 0.08m;
		private const decimal EaseAdjustmentQuadraticMultiplier = 0.02m;

		public AlgorithmInfo Info { get; } = new(
			Code,
			"SM-2 (spaced repetition)",
			"Classic SuperMemo-2 algorithm: schedules each word at expanding intervals based on " +
			"how easy you found it. Cards become due after their interval and surface in the next session.",
			AlgorithmCost.Free,
			[ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy])
		{
			HasSchedule = true,
			// A forgotten card is due tomorrow, but should be seen again today.
			RepeatGrades = [ReviewGrade.Again],
		};

		public Task<List<int>> GetCandidateIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc, TargetKind target)
			=> sm2Repository.GetDueIdsAsync(userId, dictionaryId, limit, dayStartUtc, target);

		public Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target)
			=> sm2Repository.GetQueueCountsAsync(userId, dictionaryId, dayStartUtc, target);

		public async Task<string> CaptureStateAsync(int wordId, TargetKind target)
		{
			var current = await sm2Repository.GetAsync(wordId, target);

			if (current is null) return AlgorithmStates.None;

			var snapshot = new Snapshot(
				current.Repetitions,
				current.IntervalDays,
				current.EaseFactor,
				current.Lapses,
				current.LastReviewedAt,
				current.NextDueAt
			);

			return JsonSerializer.Serialize(snapshot);
		}

		public Task RestoreStateAsync(int wordId, string state, TargetKind target)
		{
			if (state == AlgorithmStates.None) return sm2Repository.DeleteAsync(wordId, target);

			var snapshot = JsonSerializer.Deserialize<Snapshot>(state)!;

			return sm2Repository.UpsertAsync(new WordSm2Params
			{
				WordId = wordId,
				TargetKind = target,
				Repetitions = snapshot.Repetitions,
				IntervalDays = snapshot.IntervalDays,
				EaseFactor = snapshot.EaseFactor,
				Lapses = snapshot.Lapses,
				LastReviewedAt = snapshot.LastReviewedAt,
				NextDueAt = snapshot.NextDueAt
			});
		}

		private sealed record Snapshot(
			int Repetitions,
			int IntervalDays,
			decimal EaseFactor,
			int Lapses,
			DateTime? LastReviewedAt,
			DateTime? NextDueAt);

		public Task<List<int>> GetEarlyCandidateIdsAsync(int userId, int dictionaryId, int limit, int afterWordId, TargetKind target)
			=> sm2Repository.GetEarlyIdsAsync(userId, dictionaryId, limit, afterWordId, target);

		public Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId, TargetKind target)
			=> sm2Repository.GetNextDueAtAsync(userId, dictionaryId, target);

		public async Task ApplyReviewAsync(int wordId, ReviewGrade grade, TargetKind target)
		{
			var responseQuality = MapToResponseQuality(grade);
			var priorParams = await sm2Repository.GetAsync(wordId, target);
			var nowUtc = DateTime.UtcNow;

			if (priorParams?.NextDueAt > nowUtc && grade != ReviewGrade.Again) return;

			var easeFactor = priorParams?.EaseFactor ?? DefaultEaseFactor;
			var repetitions = priorParams?.Repetitions ?? 0;
			var intervalDays = priorParams?.IntervalDays ?? 0;
			var lapses = priorParams?.Lapses ?? 0;

			// Decimal SM-2 update avoids float drift.
			var qualityDelta = MaxResponseQuality - responseQuality;
			easeFactor = Math.Max(
				MinEaseFactor,
				easeFactor
					+ (EaseAdjustmentBase
						- qualityDelta * (EaseAdjustmentLinearMultiplier + qualityDelta * EaseAdjustmentQuadraticMultiplier)));

			if (responseQuality < MinimumSuccessfulResponseQuality)
			{
				lapses += 1;
				repetitions = 0;
				intervalDays = FirstRepetitionIntervalDays;
			}
			else
			{
				intervalDays = repetitions switch
				{
					0 => FirstRepetitionIntervalDays,
					1 => SecondRepetitionIntervalDays,
					_ => Math.Max(
						MinimumScheduledIntervalDays,
						(int)Math.Round(intervalDays * easeFactor, MidpointRounding.AwayFromZero)),
				};
				repetitions += 1;
			}

			await sm2Repository.UpsertAsync(new WordSm2Params
			{
				WordId = wordId,
				TargetKind = target,
				Repetitions = repetitions,
				IntervalDays = intervalDays,
				EaseFactor = easeFactor,
				Lapses = lapses,
				LastReviewedAt = nowUtc,
				NextDueAt = nowUtc.AddDays(intervalDays),
			});
		}

		private static int MapToResponseQuality(ReviewGrade grade) => grade switch
		{
			ReviewGrade.Again => ResponseQualityAgain,
			ReviewGrade.Hard => ResponseQualityHard,
			ReviewGrade.Good => ResponseQualityGood,
			ReviewGrade.Easy => ResponseQualityEasy,
			_ => throw new ArgumentOutOfRangeException(nameof(grade), grade, "Unknown ReviewGrade for SM-2."),
		};
	}
}
