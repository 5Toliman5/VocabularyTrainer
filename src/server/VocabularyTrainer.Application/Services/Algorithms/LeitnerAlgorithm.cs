using System.Text.Json;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	public class LeitnerAlgorithm(IWordLeitnerParamsRepository leitnerRepository) : IScheduledTrainingAlgorithm
	{
		public const string Code = AlgorithmCodes.Leitner;

		public AlgorithmInfo Info { get; } = new(
			Code,
			"Leitner boxes",
			"Each word sits in one of five boxes with a fixed interval. A remembered word moves up a box, " +
			"a forgotten one goes back to the first.",
			AlgorithmCost.Free,
			[ReviewGrade.Again, ReviewGrade.Good])
		{
			HasSchedule = true,
			RepeatGrades = [ReviewGrade.Again],
		};

		public Task<List<int>> GetCandidateIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc, TargetKind target)
			=> leitnerRepository.GetDueIdsAsync(userId, dictionaryId, limit, dayStartUtc, target);

		public Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target)
			=> leitnerRepository.GetQueueCountsAsync(userId, dictionaryId, dayStartUtc, target);

		public Task<List<int>> GetEarlyCandidateIdsAsync(int userId, int dictionaryId, int limit, int afterWordId, TargetKind target)
			=> leitnerRepository.GetEarlyIdsAsync(userId, dictionaryId, limit, afterWordId, target);

		public Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId, TargetKind target)
			=> leitnerRepository.GetNextDueAtAsync(userId, dictionaryId, target);

		public Task<List<DateTime>> GetDueDatesAsync(int userId, int dictionaryId, DateTime untilUtc, TargetKind target)
			=> leitnerRepository.GetDueDatesAsync(userId, dictionaryId, untilUtc, target);

		public async Task ApplyReviewAsync(int wordId, ReviewGrade grade, TargetKind target)
		{
			var current = await leitnerRepository.GetAsync(wordId, target);

			if (LeitnerBoxes.Next(current?.Level, current?.NextDueAt, grade, DateTime.UtcNow) is not { } next) return;

			await SaveAsync(wordId, target, next.Level, next.NextDueAt);
		}

		public async Task<string> CaptureStateAsync(int wordId, TargetKind target)
		{
			var current = await leitnerRepository.GetAsync(wordId, target);

			return current is null
				? AlgorithmStates.None
				: JsonSerializer.Serialize(new Snapshot(current.Level, current.NextDueAt));
		}

		public Task RestoreStateAsync(int wordId, string state, TargetKind target)
		{
			if (state == AlgorithmStates.None) return leitnerRepository.DeleteAsync(wordId, target);

			var snapshot = JsonSerializer.Deserialize<Snapshot>(state)!;

			return SaveAsync(wordId, target, snapshot.Level, snapshot.NextDueAt);
		}

		private Task SaveAsync(int wordId, TargetKind target, int level, DateTime? nextDueAt)
			=> leitnerRepository.UpsertAsync(new WordLeitnerParams { WordId = wordId, TargetKind = target, Level = level, NextDueAt = nextDueAt });

		private sealed record Snapshot(int Level, DateTime? NextDueAt);
	}
}
