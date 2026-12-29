using System.Text.Json;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	public class FsrsAlgorithm(IWordFsrsParamsRepository fsrsRepository, IWordSm2ParamsRepository sm2Repository) : IScheduledTrainingAlgorithm
	{
		public const string Code = AlgorithmCodes.Fsrs;

		// The word had no FSRS state but was not new either: undo removes the state, and it does not count against the daily limit.
		private const string FromSm2State = "sm2";

		public AlgorithmInfo Info { get; } = new(
			Code,
			"FSRS (spaced repetition)",
			"Free Spaced Repetition Scheduler: models how well each word is remembered and brings it back " +
			"when the chance of recalling it drops to 90%.",
			AlgorithmCost.Free,
			[ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy])
		{
			HasSchedule = true,
			RepeatGrades = [ReviewGrade.Again],
		};

		public Task<List<int>> GetCandidateIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc, TargetKind target)
			=> fsrsRepository.GetDueIdsAsync(userId, dictionaryId, limit, dayStartUtc, target);

		public Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target)
			=> fsrsRepository.GetQueueCountsAsync(userId, dictionaryId, dayStartUtc, target);

		public Task<List<int>> GetEarlyCandidateIdsAsync(int userId, int dictionaryId, int limit, int afterWordId, TargetKind target)
			=> fsrsRepository.GetEarlyIdsAsync(userId, dictionaryId, limit, afterWordId, target);

		public Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId, TargetKind target)
			=> fsrsRepository.GetNextDueAtAsync(userId, dictionaryId, target);

		public async Task ApplyReviewAsync(int wordId, ReviewGrade grade, TargetKind target)
		{
			var current = await fsrsRepository.GetAsync(wordId, target);
			var sm2 = current is null ? await ScheduledSm2Async(wordId, target) : null;
			var nowUtc = DateTime.UtcNow;

			// As in SM-2: practising ahead of the date does not move it, unless the word was forgotten.
			if ((current?.NextDueAt ?? sm2?.NextDueAt) > nowUtc && grade != ReviewGrade.Again) return;

			FsrsMemory? memory = current is not null
				? new FsrsMemory(current.Stability, current.Difficulty)
				: sm2 is not null ? FsrsScheduler.FromSm2(sm2.IntervalDays, sm2.EaseFactor) : null;
			var last = current?.LastReviewedAt ?? sm2?.LastReviewedAt;
			var next = FsrsScheduler.Next(memory, grade, last is null ? 0 : (int)(nowUtc - last.Value).TotalDays);
			var forgotten = grade == ReviewGrade.Again && memory is not null;

			await fsrsRepository.UpsertAsync(new WordFsrsParams
			{
				WordId = wordId,
				TargetKind = target,
				Stability = next.Stability,
				Difficulty = next.Difficulty,
				Lapses = (current?.Lapses ?? sm2?.Lapses ?? 0) + (forgotten ? 1 : 0),
				LastReviewedAt = nowUtc,
				NextDueAt = nowUtc.AddDays(FsrsScheduler.IntervalDays(next.Stability)),
			});
		}

		public async Task<string> CaptureStateAsync(int wordId, TargetKind target)
		{
			var current = await fsrsRepository.GetAsync(wordId, target);

			if (current is null) return await ScheduledSm2Async(wordId, target) is null ? AlgorithmStates.None : FromSm2State;

			return JsonSerializer.Serialize(new Snapshot(
				current.Stability, current.Difficulty, current.Lapses, current.LastReviewedAt, current.NextDueAt));
		}

		public Task RestoreStateAsync(int wordId, string state, TargetKind target)
		{
			if (state is AlgorithmStates.None or FromSm2State) return fsrsRepository.DeleteAsync(wordId, target);

			var snapshot = JsonSerializer.Deserialize<Snapshot>(state)!;

			return fsrsRepository.UpsertAsync(new WordFsrsParams
			{
				WordId = wordId,
				TargetKind = target,
				Stability = snapshot.Stability,
				Difficulty = snapshot.Difficulty,
				Lapses = snapshot.Lapses,
				LastReviewedAt = snapshot.LastReviewedAt,
				NextDueAt = snapshot.NextDueAt,
			});
		}

		private async Task<WordSm2Params?> ScheduledSm2Async(int wordId, TargetKind target)
		{
			var sm2 = await sm2Repository.GetAsync(wordId, target);

			return sm2?.NextDueAt is null ? null : sm2;
		}

		private sealed record Snapshot(double Stability, double Difficulty, int Lapses, DateTime? LastReviewedAt, DateTime? NextDueAt);
	}
}
