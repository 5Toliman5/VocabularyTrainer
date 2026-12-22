using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Domain.Models;
using ReviewWordRequest = VocabularyTrainer.Api.Contract.Words.ReviewWordRequest;
using ReviewGrade = VocabularyTrainer.Api.Contract.Words.ReviewGrade;
using WordResponse = VocabularyTrainer.Api.Contract.Words.WordResponse;
using DomainReviewGrade = VocabularyTrainer.Domain.Models.ReviewGrade;
using VocabularyTrainer.Application.Abstractions;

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
			[FromQuery, Range(1, 200)] int limit = WordConstants.DefaultCandidateBatchSize)
		{
			var result = await service.GetCandidatesAsync(CurrentUserId, scope, limit);

			if (!result.Successful) return ResolveFailure(result);

			return Ok(result.Value.Select(ApiMappings.ToResponse));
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
				request.ReviewId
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

