using VocabularyTrainer.Application.Resources;
using VocabularyTrainer.Application.Abstractions;
using Common;
using Common.Wrappers;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services
{
	public class TrainingService(
		ITrainingAlgorithmRegistry registry,
		IDeckRepository decks,
		IWordRepository words,
		ITrainingReviewRepository reviews)
		: IApiTrainingService
	{
		public async Task<Result<List<WordDto>>> GetCandidatesAsync(int userId, DeckScope scope, int limit, bool includeEarly = false, int afterWordId = 0, DateTime? dayStartUtc = null, TargetKind target = TargetKind.Recognition)
		{
			if (limit is < 1 or > ValidationLimits.MaxCandidateLimit)
			{
				return Result<List<WordDto>>.Failure(
					string.Format(Messages.InvalidTrainingLimit, ValidationLimits.MaxCandidateLimit),
					ResultErrorKind.Validation,
					ErrorCodes.Training.InvalidLimit
				);
			}

			if (!Enum.IsDefined(target)) return Result<List<WordDto>>.Failure(UnknownTarget());

			Dictionary<int, IWordTrainingAlgorithm> algorithms = [];

			if (scope.IsAll)
			{
				var available = (await decks.GetAllAsync(userId)).ToArray();

				// Randomize first pick so later decks can appear even when limit is small.
				Random.Shared.Shuffle(available);

				foreach (var deck in available)
				{
					if (!registry.IsKnown(deck.AlgorithmCode)) continue;

					algorithms.Add(deck.Id, registry.GetByCode(deck.AlgorithmCode));
				}
			}
			else
			{
				var id = scope.DeckId!.Value;
				var resolved = await ResolveAlgorithmAsync(id, userId);

				if (!resolved.Successful) return Result<List<WordDto>>.Failure(resolved);

				algorithms.Add(id, resolved.Value);
			}

			var ids = await SelectIdsAsync(userId, algorithms, limit, includeEarly, afterWordId, ResolveDayStart(dayStartUtc), target);
			var loaded = await words.GetByIdsAsync(userId, ids);
			var byId = loaded.ToDictionary(word => word.Id);

			List<WordDto> cards = [];

			foreach (var id in ids)
			{
				if (!byId.TryGetValue(id, out var word)) continue;
				if (!algorithms.TryGetValue(word.DeckId, out var algorithm)) continue;

				cards.Add(word with
				{
					AlgorithmCode = algorithm.Info.Code,
					SupportedGrades = algorithm.Info.SupportedGrades,
					RepeatGrades = algorithm.Info.RepeatGrades
				});
			}

			return Result<List<WordDto>>.Success(cards);
		}

		private static async Task<List<int>> SelectIdsAsync(
			int userId,
			Dictionary<int, IWordTrainingAlgorithm> algorithms,
			int limit,
			bool includeEarly,
			int afterWordId,
			DateTime dayStartUtc,
			TargetKind target)
		{
			if (includeEarly)
			{
				List<int> earlyIds = [];
				foreach (var (deckId, algorithm) in algorithms)
				{
					if (algorithm is not IScheduledTrainingAlgorithm scheduled) continue;

					var ids = await scheduled.GetEarlyCandidateIdsAsync(userId, deckId, limit, afterWordId, target);
					earlyIds.AddRange(ids);
				}

				return earlyIds.OrderBy(id => id).Take(limit).ToList();
			}

			Queue<Queue<int>> batches = new();

			// Algorithms share a scoped DbContext and must run sequentially.
			foreach (var (deckId, algorithm) in algorithms)
			{
				var ids = await algorithm.GetCandidateIdsAsync(userId, deckId, limit, dayStartUtc, target);

				if (ids.Count == 0) continue;

				batches.Enqueue(new Queue<int>(ids));

				if (batches.Count == limit) break;
			}

			List<int> selected = [];

			while (selected.Count < limit && batches.TryDequeue(out var batch))
			{
				selected.Add(batch.Dequeue());

				if (batch.Count > 0) batches.Enqueue(batch);
			}

			return selected;
		}

		public async Task<Result<TrainingStatus>> GetStatusAsync(int userId, DeckScope scope, DateTime? dayStartUtc = null, TargetKind target = TargetKind.Recognition)
		{
			if (!Enum.IsDefined(target)) return Result<TrainingStatus>.Failure(UnknownTarget());

			var available = await decks.GetAllAsync(userId);
			if (!scope.IsAll && !available.Any(deck => deck.Id == scope.DeckId))
			{
				return Result<TrainingStatus>.Failure(Messages.DeckNotFound, ResultErrorKind.NotFound, ErrorCodes.Deck.NotFound);
			}

			var dayStart = ResolveDayStart(dayStartUtc);
			DateTime? next = null;
			var dueCount = 0;
			var newCount = 0;
			var scoped = available.Where(deck => scope.IsAll || deck.Id == scope.DeckId);

			foreach (var deck in scoped)
			{
				if (!registry.IsKnown(deck.AlgorithmCode)) continue;
				if (registry.GetByCode(deck.AlgorithmCode) is not IScheduledTrainingAlgorithm scheduled) continue;

				var due = await scheduled.GetNextDueAtAsync(userId, deck.Id, target);
				if (due.HasValue && (!next.HasValue || due < next)) next = due;

				var counts = await scheduled.GetQueueCountsAsync(userId, deck.Id, dayStart, target);
				dueCount += counts.Due;
				newCount += counts.New;
			}

			var reviewed = await reviews.CountSinceAsync(userId, scope.DeckId, dayStart, target);

			return Result<TrainingStatus>.Success(new TrainingStatus(next, dueCount, newCount, reviewed));
		}

		public async Task<Result> UndoReviewAsync(int userId, Guid reviewId)
		{
			var outcome = await reviews.UndoAsync(userId, reviewId, RestoreAsync);

			return outcome switch
			{
				UndoOutcome.Undone => Result.Success(),
				UndoOutcome.NotFound => Result.Failure(Messages.ReviewNotFound, ResultErrorKind.NotFound, ErrorCodes.Training.ReviewNotFound),
				_ => Result.Failure(Messages.UndoUnavailable, ResultErrorKind.Conflict, ErrorCodes.Training.UndoUnavailable)
			};

			Task RestoreAsync(string algorithmCode, int wordId, string state, TargetKind target)
			{
				// An answer given under a removed algorithm has no state left to put back.
				return registry.IsKnown(algorithmCode)
					? registry.GetByCode(algorithmCode).RestoreStateAsync(wordId, state, target)
					: Task.CompletedTask;
			}
		}

		private static Result UnknownTarget()
		{
			return Result.Failure(Messages.UnknownTarget, ResultErrorKind.Validation, ErrorCodes.Training.InvalidTarget);
		}

		private static DateTime ResolveDayStart(DateTime? dayStartUtc)
		{
			return dayStartUtc?.ToUniversalTime() ?? DateTime.UtcNow.Date;
		}

		public async Task<Result> ApplyReviewAsync(ReviewWordRequest request)
		{
			if (request.ReviewId == Guid.Empty)
			{
				return Result.Failure(Messages.EmptyReviewId, ResultErrorKind.Validation, ErrorCodes.Training.InvalidReviewId);
			}

			if (!Enum.IsDefined(request.Target)) return Result.Failure(UnknownTarget());

			var outcome = Result.Success();

			try
			{
				await reviews.ApplyOnceAsync(request, TryApplyAlgorithmAsync);

				return outcome;
			}
			catch (EntityNotFoundException)
			{
				return Result.Failure(Messages.WordNotFound, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
			}
			catch (DuplicateKeyException)
			{
				return Result.Failure(Messages.ReviewConflict, ResultErrorKind.Conflict, ErrorCodes.Training.ReviewConflict);
			}

			async Task<string> TryApplyAlgorithmAsync(string algorithmCode)
			{
				if (!registry.IsKnown(algorithmCode))
				{
					outcome = Result.Failure(
						Messages.AlgorithmUnavailable,
						ResultErrorKind.Validation,
						ErrorCodes.Training.UnknownAlgorithm
					);

					return null;
				}

				var algorithm = registry.GetByCode(algorithmCode);

				if (!algorithm.Info.SupportedGrades.Contains(request.Grade))
				{
					outcome = Result.Failure(
						Messages.UnsupportedGrade,
						ResultErrorKind.Validation,
						ErrorCodes.Training.InvalidGrade
					);

					return null;
				}

				if (request.Target != TargetKind.Recognition && !await reviews.IsAvailableAsync(request.WordId, request.Target))
				{
					outcome = Result.Failure(
						Messages.TargetUnavailable,
						ResultErrorKind.Validation,
						ErrorCodes.Training.TargetUnavailable
					);

					return null;
				}

				var previous = await algorithm.CaptureStateAsync(request.WordId, request.Target);
				await algorithm.ApplyReviewAsync(request.WordId, request.Grade, request.Target);

				return previous;
			}
		}

		public async Task<Result<IReadOnlyList<ReviewGrade>>> GetSupportedGradesAsync(int deckId, int userId)
		{
			var algorithmResult = await ResolveAlgorithmAsync(deckId, userId);

			if (!algorithmResult.Successful)
			{
				return Result<IReadOnlyList<ReviewGrade>>.Failure(algorithmResult);
			}

			return Result<IReadOnlyList<ReviewGrade>>.Success(algorithmResult.Value.Info.SupportedGrades);
		}

		private async Task<Result<IWordTrainingAlgorithm>> ResolveAlgorithmAsync(int deckId, int userId)
		{
			var deck = await decks.GetByIdAsync(deckId, userId);

			if (deck is null)
			{
				return Result<IWordTrainingAlgorithm>.Failure(
					Messages.DeckNotFound, ResultErrorKind.NotFound);
			}

			if (!registry.IsKnown(deck.AlgorithmCode))
			{
				return Result<IWordTrainingAlgorithm>.Failure(
					string.Format(Messages.UnknownAlgorithm, deck.AlgorithmCode), ResultErrorKind.Validation);
			}

			return Result<IWordTrainingAlgorithm>.Success(registry.GetByCode(deck.AlgorithmCode));
		}
	}
}
