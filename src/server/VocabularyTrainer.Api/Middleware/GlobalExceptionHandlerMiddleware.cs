using VocabularyTrainer.Application.Resources;
namespace VocabularyTrainer.Api.Middleware
{
	public class GlobalExceptionHandlerMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlerMiddleware> logger)
	{
		public async Task InvokeAsync(HttpContext context)
		{
			try
			{
				await next(context);
			}
			catch (Exception ex)
			{
				logger.LogError(
					ex,
					"Unhandled exception for {Method} {Path}",
					context.Request.Method,
					context.Request.Path
				);

				if (context.Response.HasStarted) throw;

				context.Response.Clear();

				await Results.Problem(
					title: Messages.ServerErrorTitle,
					statusCode: StatusCodes.Status500InternalServerError,
					detail: Messages.ServerErrorDetail
				).ExecuteAsync(context);
			}
		}
	}
}
