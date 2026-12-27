using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Application.Abstractions;

namespace VocabularyTrainer.Api.Controllers
{
	[Route("api/v1/words")]
	[Route("api/words")]
	public sealed class PronunciationController(IApiPronunciationService service) : BaseApiController
	{
		[HttpGet("{wordId:int}/pronunciation")]
		[ProducesResponseType(typeof(FileContentResult), 200, "audio/wav")]
		[ProducesResponseType(202)]
		[ProducesResponseType(typeof(ProblemDetails), 400)]
		[ProducesResponseType(typeof(ProblemDetails), 404)]
		[ProducesResponseType(typeof(ProblemDetails), 502, "application/problem+json")]
		[ProducesResponseType(typeof(ProblemDetails), 503, "application/problem+json")]
		[ProducesResponseType(typeof(ProblemDetails), 504, "application/problem+json")]
		public async Task<IActionResult> Get(int wordId, CancellationToken cancellationToken)
		{
			var result = await service.GetAsync(wordId, CurrentUserId, cancellationToken);

			if (result.Successful)
			{
				Response.Headers.CacheControl = "no-store";
				return File(result.Value, "audio/wav");
			}

			if (result.ErrorCode == "pronunciation.pending")
			{
				Response.Headers.CacheControl = "no-store";
				Response.Headers.RetryAfter = "2";
				return StatusCode(202);
			}

			var status = result.ErrorCode switch
			{
				"pronunciation.unavailable" => 503,
				"pronunciation.provider_error" => 502,
				"pronunciation.timeout" => 504,
				_ => 0,
			};

			if (status == 0) return ResolveFailure(result);

			var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, detail: result.ErrorMessage);
			problem.Extensions["code"] = result.ErrorCode;
			return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
		}
	}
}

