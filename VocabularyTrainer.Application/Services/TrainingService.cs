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
		IDictionaryRepository dictionaries,
		IWordRepository words,
		ITrainingReviewRepository reviews)
		: IApiTrainingService
	{
		public async Task<Result<List<WordDto>>> GetCandidatesAsync(int userId, DictionaryScope scope, int limit, bool includeEarly = false, int afterWordId = 0)
		{
			if (limit is < 1 or > ValidationLimits.MaxCandidateLimit)
			{
				return Result<List<WordDto>>.Failure(
					$"Training limit must be between 1 and {ValidationLimits.MaxCandidateLimit}.",
					ResultErrorKind.Validation,
					ErrorCodes.Training.InvalidLimit
				);
			}

			Dictionary<int, IWordTrainingAlgorithm> algorithms = [];

			if (scope.IsAll)
			{
				var available = (await dictionaries.GetAllAsync(userId)).ToArray();

				// Randomize first pick so later dictionaries can appear even when limit is small.
				Random.Shared.Shuffle(available);

				foreach (var dictionary in available)
				{
					if (!registry.IsKnown(dictionary.AlgorithmCode)) continue;

					algorithms.Add(dictionary.Id, registry.GetByCode(dictionary.AlgorithmCode));
				}
			}
			else
			{
				var id = scope.DictionaryId!.Value;
				var resolved = await ResolveAlgorithmAsync(id, userId);

				if (!resolved.Successful) return Result<List<WordDto>>.Failure(resolved);

				algorithms.Add(id, resolved.Value);
			}

			var ids = await SelectIdsAsync(userId, algorithms, limit, includeEarly, afterWordId);
			var loaded = await words.GetByIdsAsync(userId, ids);
			var byId = loaded.ToDictionary(word => word.Id);

			List<WordDto> cards = [];

			foreach (var id in ids)
			{
				if (!byId.TryGetValue(id, out var word)) continue;
				if (!algorithms.TryGetValue(word.DictionaryId, out var algorithm)) continue;

				cards.Add(word with
				{
					AlgorithmCode = algorithm.Info.Code,
					SupportedGrades = algorithm.Info.SupportedGrades
				});
			}

			return Result<List<WordDto>>.Success(cards);
		}

		private static async Task<List<int>> SelectIdsAsync(
			int userId,
			Dictionary<int, IWordTrainingAlgorithm> algorithms,
			int limit,
			bool includeEarly,
			int afterWordId)
		{
			if (includeEarly)
			{
				List<int> earlyIds = [];
				foreach (var (dictionaryId, algorithm) in algorithms)
				{
					if (algorithm is not IScheduledTrainingAlgorithm scheduled) continue;

					var ids = await scheduled.GetEarlyCandidateIdsAsync(userId, dictionaryId, limit, afterWordId);
					earlyIds.AddRange(ids);
				}

				return earlyIds.OrderBy(id => id).Take(limit).ToList();
			}

			Queue<Queue<int>> batches = new();

			// Algorithms share a scoped DbContext and must run sequentially.
			foreach (var (dictionaryId, algorithm) in algorithms)
			{
				var ids = await algorithm.GetCandidateIdsAsync(userId, dictionaryId, limit);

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

		public async Task<Result<DateTime?>> GetNextDueAtAsync(int userId, DictionaryScope scope)
		{
			var available = await dictionaries.GetAllAsync(userId);
			if (!scope.IsAll && !available.Any(dictionary => dictionary.Id == scope.DictionaryId))
			{
				return Result<DateTime?>.Failure("Deck not found.", ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
			}

			DateTime? next = null;
			var scoped = available.Where(dictionary => scope.IsAll || dictionary.Id == scope.DictionaryId);

			foreach (var dictionary in scoped)
			{
				if (!registry.IsKnown(dictionary.AlgorithmCode)) continue;
				if (registry.GetByCode(dictionary.AlgorithmCode) is not IScheduledTrainingAlgorithm scheduled) continue;

				var due = await scheduled.GetNextDueAtAsync(userId, dictionary.Id);
				if (due.HasValue && (!next.HasValue || due < next)) next = due;
			}

			return Result<DateTime?>.Success(next);
		}

		public async Task<Result> ApplyReviewAsync(ReviewWordRequest request)
		{
			if (request.ReviewId == Guid.Empty)
			{
				return Result.Failure("ReviewId cannot be empty.", ResultErrorKind.Validation, ErrorCodes.Training.InvalidReviewId);
			}

			var outcome = Result.Success();

			try
			{
				await reviews.ApplyOnceAsync(request, TryApplyAlgorithmAsync);

				return outcome;
			}
			catch (EntityNotFoundException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
			}
			catch (DuplicateKeyException ex)
			{
				return Result.Failure(ex.Message, ResultErrorKind.Conflict, ErrorCodes.Training.ReviewConflict);
			}

			async Task<bool> TryApplyAlgorithmAsync(string algorithmCode)
			{
				if (!registry.IsKnown(algorithmCode))
				{
					outcome = Result.Failure(
						"Training algorithm is unavailable for this word.",
						ResultErrorKind.Validation,
						ErrorCodes.Training.UnknownAlgorithm
					);

					return false;
				}

				var algorithm = registry.GetByCode(algorithmCode);

				if (!algorithm.Info.SupportedGrades.Contains(request.Grade))
				{
					outcome = Result.Failure(
						"This grade is not supported by the dictionary's algorithm.",
						ResultErrorKind.Validation,
						ErrorCodes.Training.InvalidGrade
					);

					return false;
				}

				var card = new WordDto
				{
					Id = request.WordId,
					UserId = request.UserId,
					DictionaryId = request.DictionaryId
				};

				await algorithm.ApplyReviewAsync(card, request.Grade);

				return true;
			}
		}

		public async Task<Result<IReadOnlyList<ReviewGrade>>> GetSupportedGradesAsync(int dictionaryId, int userId)
		{
			var algorithmResult = await ResolveAlgorithmAsync(dictionaryId, userId);

			if (!algorithmResult.Successful)
			{
				return Result<IReadOnlyList<ReviewGrade>>.Failure(algorithmResult);
			}

			return Result<IReadOnlyList<ReviewGrade>>.Success(algorithmResult.Value.Info.SupportedGrades);
		}

		private async Task<Result<IWordTrainingAlgorithm>> ResolveAlgorithmAsync(int dictionaryId, int userId)
		{
			var dictionary = await dictionaries.GetByIdAsync(dictionaryId, userId);

			if (dictionary is null)
			{
				return Result<IWordTrainingAlgorithm>.Failure(
					$"Dictionary {dictionaryId} was not found for user {userId}.", ResultErrorKind.NotFound);
			}

			if (!registry.IsKnown(dictionary.AlgorithmCode))
			{
				return Result<IWordTrainingAlgorithm>.Failure(
					$"Unknown training algorithm '{dictionary.AlgorithmCode}'.", ResultErrorKind.Validation);
			}

			return Result<IWordTrainingAlgorithm>.Success(registry.GetByCode(dictionary.AlgorithmCode));
		}
	}
}
