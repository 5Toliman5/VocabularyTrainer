using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace VocabularyTrainer.Api.Infrastructure;

internal sealed class ApiOperationFilter : IOperationFilter
{
	public void Apply(OpenApiOperation operation, OperationFilterContext context)
	{
		var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;

		if (!metadata.OfType<IAllowAnonymous>().Any())
		{
			var bearer = new OpenApiSecurityScheme
			{
				Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
			};

			operation.Security = [new OpenApiSecurityRequirement { [bearer] = [] }];
		}

		if (operation.RequestBody is not null) operation.RequestBody.Required = true;

		var schema = context.SchemaGenerator.GenerateSchema(typeof(ProblemDetails), context.SchemaRepository);
		var definition = context.SchemaRepository.Schemas[schema.Reference.Id];

		definition.Properties["code"] = new OpenApiSchema { Type = "string" };
		definition.Required.Add("code");

		int[] errors = [400, 401, 403, 404, 409, 415, 429, 500];

		foreach (var status in errors)
		{
			var response = new OpenApiResponse { Description = ReasonPhrases.GetReasonPhrase(status) };
			response.Content["application/problem+json"] = new OpenApiMediaType { Schema = schema };

			operation.Responses[status.ToString()] = response;
		}
	}
}
