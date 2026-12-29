using Common;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Domain.Models;
using ReviewWordRequest = VocabularyTrainer.Api.Contract.Words.ReviewWordRequest;
using ReviewGrade = VocabularyTrainer.Api.Contract.Words.ReviewGrade;
using WordResponse = VocabularyTrainer.Api.Contract.Words.WordResponse;
using DomainReviewGrade = VocabularyTrainer.Domain.Models.ReviewGrade;
using VocabularyTrainer.Application.Abstractions;
using TargetKind = VocabularyTrainer.Api.Contract.Words.TargetKind;
using DomainTargetKind = VocabularyTrainer.Domain.Models.TargetKind;

namespace VocabularyTrainer.Api.Controllers
{
	[Route("api/v1/training")]
	[Route("api/training")]
	public class TrainingController(IApiTrainingService service) : BaseApiController
	{
		[HttpGet("candidates")]
		[ProducesResponseType(200, Type = typeof(IEnumerable<WordResponse>))]
		public async Task<IActionResult> GetCandidates(
			[FromQuery] DictionaryScope scope,
			[FromQuery, Range(1, ValidationLimits.MaxCandidateLimit)] int limit = WordConstants.DefaultCandidateBatchSize,
			[FromQuery] bool includeEarly = false,
			[FromQuery, Range(0, int.MaxValue)] int afterWordId = 0,
			[FromQuery] DateTimeOffset? dayStart = null,
			[FromQuery] TargetKind target = TargetKind.Recognition)
		{
			var result = await service.GetCandidatesAsync(CurrentUserId, scope, limit, includeEarly, afterWordId, dayStart?.UtcDateTime, (DomainTargetKind)target);

			if (!result.Successful) return ResolveFailure(result);

			return Ok(result.Value.Select(ApiMappings.ToResponse));
		}

		[HttpGet("status")]
		[ProducesResponseType(200, Type = typeof(VocabularyTrainer.Api.Contract.Words.TrainingStatusResponse))]
		public async Task<IActionResult> GetStatus([FromQuery] DictionaryScope scope, [FromQuery] DateTimeOffset? dayStart = null, [FromQuery] TargetKind target = TargetKind.Recognition)
		{
			var result = await service.GetStatusAsync(CurrentUserId, scope, dayStart?.UtcDateTime, (DomainTargetKind)target);
			if (!result.Successful) return ResolveFailure(result);

			var status = result.Value;
			var next = status.NextDueAt.HasValue
				? DateTime.SpecifyKind(status.NextDueAt.Value, DateTimeKind.Utc)
				: (DateTime?)null;
			var response = new VocabularyTrainer.Api.Contract.Words.TrainingStatusResponse(
				next,
				status.DueCount,
				status.NewCount,
				status.ReviewedToday
			);

			return Ok(response);
		}

		[HttpDelete("review/{reviewId:guid}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Undo(Guid reviewId)
		{
			var result = await service.UndoReviewAsync(CurrentUserId, reviewId);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}

		[HttpPost("review/{wordId:int}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Review(int wordId, [FromBody] ReviewWordRequest request)
		{
			var domainRequest = new VocabularyTrainer.Domain.Models.ReviewWordRequest(
				wordId,
				CurrentUserId,
				request.DictionaryId,
				(DomainReviewGrade)request.Grade,
				request.ReviewId,
				request.AnswerShown,
				(VocabularyTrainer.Domain.Models.GradeSource?)request.GradeSource,
				(DomainTargetKind)(request.Target ?? TargetKind.Recognition)
			);

			var result = await service.ApplyReviewAsync(domainRequest);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}

		[HttpGet("supported-grades")]
		[ProducesResponseType(200, Type = typeof(IEnumerable<ReviewGrade>))]
		public async Task<IActionResult> GetSupportedGrades([FromQuery] int dictionaryId)
		{
			var result = await service.GetSupportedGradesAsync(dictionaryId, CurrentUserId);

			if (!result.Successful) return ResolveFailure(result);

			return Ok(result.Value.Select(g => (ReviewGrade)g));
		}
	}
}

