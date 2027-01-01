using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using VocabularyTrainer.Api.Controllers;

namespace VocabularyTrainer.Api.Infrastructure.Pronunciation
{
	internal sealed class PronunciationOperationFilter : IOperationFilter
	{
		public void Apply(OpenApiOperation operation, OperationFilterContext context)
		{
			if (context.MethodInfo.DeclaringType != typeof(PronunciationController)) return;
			if (!operation.Responses.TryGetValue("202", out var response)) return;

			response.Headers["Retry-After"] = new OpenApiHeader
			{
				Description = "Suggested polling delay in seconds.",
				Schema = new OpenApiSchema { Type = "integer", Format = "int32" },
			};
		}
	}
}
