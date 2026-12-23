using System.Globalization;
using Common.Wrappers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using IDomainResult = Common.Wrappers.IResult;

namespace VocabularyTrainer.Api.Infrastructure
{
	[ApiController]
	public abstract class BaseApiController : ControllerBase
	{
		// The user id always comes from the validated access token, never from the request body or query.
		protected int CurrentUserId => ReadClaimId(JwtRegisteredClaimNames.Sub);
		protected int CurrentSessionId => ReadClaimId("sid");

		private int ReadClaimId(string name)
		{
			var value = User.FindFirst(name)?.Value
				?? throw new InvalidOperationException($"Authenticated request has no '{name}' claim.");

			return int.Parse(value, CultureInfo.InvariantCulture);
		}

		protected IActionResult Missing(string code) => FailureResponse(404, code);

		protected IActionResult ResolveFailure(IDomainResult result)
		{
			var status = result.ErrorKind switch
			{
				ResultErrorKind.Validation => 400,
				ResultErrorKind.NotFound => 404,
				ResultErrorKind.Conflict => 409,
				ResultErrorKind.Unauthorized => 401,
				ResultErrorKind.TooManyRequests => 429,
				_ => 500,
			};

			return FailureResponse(status, result.ErrorCode ?? ApiErrors.DefaultCode(status), result.ErrorMessage);
		}

		private ObjectResult FailureResponse(int status, string code, string? detail = null)
		{
			var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, detail: detail);

			// The global customizer already assigned the generic code for this HTTP status.
			problem.Extensions["code"] = code;

			return new ObjectResult(problem)
			{
				StatusCode = status,
				ContentTypes = { "application/problem+json" }
			};
		}
	}
}
