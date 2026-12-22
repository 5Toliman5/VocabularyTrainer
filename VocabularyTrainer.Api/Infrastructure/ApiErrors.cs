namespace VocabularyTrainer.Api.Infrastructure;

internal static class ApiErrors
{
	internal static void Customize(ProblemDetailsContext context)
	{
		var problem = context.ProblemDetails;
		var status = problem.Status ?? context.HttpContext.Response.StatusCode;

		problem.Extensions.TryAdd("code", DefaultCode(status));
	}

	internal static string DefaultCode(int status) => status switch
	{
		400 => "request.invalid",
		401 => "auth.unauthorized",
		403 => "auth.forbidden",
		404 => "resource.not_found",
		405 => "request.method_not_allowed",
		409 => "resource.conflict",
		415 => "request.unsupported_media_type",
		429 => "request.rate_limited",
		_ => "server.error",
	};
}
