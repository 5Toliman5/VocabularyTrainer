using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using Server = VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Client.Local.Clients
{
	internal sealed class LocalTrainingClient(LocalSession session) : ITrainingClient
	{
		public Task<List<WordDto>> GetCandidatesAsync(DictionaryScope scope, int limit, bool includeEarly = false, int afterWordId = 0)
		{
			ArgumentOutOfRangeException.ThrowIfNegative(afterWordId);

			return session.RunAsync<IApiTrainingService, List<WordDto>>(async (service, userId) =>
			{
				var result = await service.GetCandidatesAsync(userId, ToDomain(scope), limit, includeEarly, afterWordId, DayStart());

				return Required(result).Select(ClientMapping.ToWord).ToList();
			});
		}

		public Task<TrainingStatus> GetStatusAsync(DictionaryScope scope) =>
			session.RunAsync<IApiTrainingService, TrainingStatus>(async (service, userId) =>
			{
				var status = Required(await service.GetStatusAsync(userId, ToDomain(scope), DayStart()));
				DateTime? next = status.NextDueAt is { } due ? DateTime.SpecifyKind(due, DateTimeKind.Utc) : null;

				return new TrainingStatus(next, status.DueCount, status.NewCount, status.ReviewedToday);
			});

		public Task<Result> UndoReviewAsync(Guid reviewId) =>
			session.RunAsync<IApiTrainingService, Result>(async (service, userId) =>
				(await service.UndoReviewAsync(userId, reviewId)).Coded());

		public Task<Result> ApplyReviewAsync(ReviewWordRequest request) =>
			session.RunAsync<IApiTrainingService, Result>(async (service, userId) =>
				(await service.ApplyReviewAsync(new Server.ReviewWordRequest(
					request.WordId, userId, request.DictionaryId, (Server.ReviewGrade)request.Grade, request.ReviewId,
					request.AnswerShown, (Server.GradeSource?)request.GradeSource))).Coded());

		public Task<IReadOnlyList<ReviewGrade>> GetSupportedGradesAsync(int dictionaryId) =>
			session.RunAsync<IApiTrainingService, IReadOnlyList<ReviewGrade>>(async (service, userId) =>
				Required(await service.GetSupportedGradesAsync(dictionaryId, userId)).Select(ClientMapping.ToGrade).ToList());

		// Local midnight, in UTC: daily limits and counters follow the user's clock.
		private static DateTime DayStart() => DateTime.Today.ToUniversalTime();

		private static Server.DictionaryScope ToDomain(DictionaryScope scope) => Server.DictionaryScope.FromNullableId(scope.DictionaryId);

		// These calls have no Result to answer with: over HTTP a failure is an exception as well.
		private static T Required<T>(Result<T> result) =>
			result.Successful
				? result.Value
				: throw new LocalDataException(result.ErrorKind == ResultErrorKind.NotFound ? LocalDataError.NotFound : LocalDataError.Failed);
	}
}
