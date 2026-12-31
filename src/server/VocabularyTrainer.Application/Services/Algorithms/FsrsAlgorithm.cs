using System.Text.Json;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	public class FsrsAlgorithm(IWordFsrsParamsRepository fsrsRepository) : IScheduledTrainingAlgorithm
	{
		public const string Code = AlgorithmCodes.Fsrs;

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

		public Task<List<DateTime>> GetDueDatesAsync(int userId, int dictionaryId, DateTime untilUtc, TargetKind target)
			=> fsrsRepository.GetDueDatesAsync(userId, dictionaryId, untilUtc, target);

		public async Task ApplyReviewAsync(int wordId, ReviewGrade grade, TargetKind target)
		{
			var current = await fsrsRepository.GetAsync(wordId, target);
			var nowUtc = DateTime.UtcNow;

			// Practising ahead of the date does not move it, unless the word was forgotten.
			if (current?.NextDueAt > nowUtc && grade != ReviewGrade.Again) return;

			FsrsMemory? memory = current is not null ? new FsrsMemory(current.Stability, current.Difficulty) : null;
			var last = current?.LastReviewedAt;
			var next = FsrsScheduler.Next(memory, grade, last is null ? 0 : (int)(nowUtc - last.Value).TotalDays);
			var forgotten = grade == ReviewGrade.Again && memory is not null;

			await fsrsRepository.UpsertAsync(new WordFsrsParams
			{
				WordId = wordId,
				TargetKind = target,
				Stability = next.Stability,
				Difficulty = next.Difficulty,
				Lapses = (current?.Lapses ?? 0) + (forgotten ? 1 : 0),
				LastReviewedAt = nowUtc,
				NextDueAt = nowUtc.AddDays(FsrsScheduler.IntervalDays(next.Stability)),
			});
		}

		public async Task<string> CaptureStateAsync(int wordId, TargetKind target)
		{
			var current = await fsrsRepository.GetAsync(wordId, target);

			if (current is null) return AlgorithmStates.None;

			return JsonSerializer.Serialize(new Snapshot(
				current.Stability, current.Difficulty, current.Lapses, current.LastReviewedAt, current.NextDueAt));
		}

		public Task RestoreStateAsync(int wordId, string state, TargetKind target)
		{
			if (state == AlgorithmStates.None) return fsrsRepository.DeleteAsync(wordId, target);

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

		private sealed record Snapshot(double Stability, double Difficulty, int Lapses, DateTime? LastReviewedAt, DateTime? NextDueAt);
	}
}
