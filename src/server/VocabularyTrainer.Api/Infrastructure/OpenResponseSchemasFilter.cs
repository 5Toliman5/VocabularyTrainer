using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace VocabularyTrainer.Api.Infrastructure;

// Later releases of v1 add response fields, so a response schema must not forbid unknown ones:
// the compatibility check would report every new field as a breaking change.
internal sealed class OpenResponseSchemasFilter : IDocumentFilter
{
	public void Apply(OpenApiDocument document, DocumentFilterContext context)
	{
		var pending = new Stack<OpenApiSchema>(document.Paths.Values
			.SelectMany(path => path.Operations.Values)
			.SelectMany(operation => operation.Responses.Values)
			.SelectMany(response => response.Content.Values)
			.Select(content => content.Schema)
			.OfType<OpenApiSchema>());
		var visited = new HashSet<OpenApiSchema>();

		while (pending.TryPop(out var schema))
		{
			if (schema.Reference is { } reference)
			{
				schema = document.Components.Schemas[reference.Id];
			}

			if (!visited.Add(schema)) continue;

			schema.AdditionalPropertiesAllowed = true;

			foreach (var child in schema.Properties.Values
				.Concat(schema.AllOf)
				.Concat(schema.AnyOf)
				.Concat(schema.OneOf)
				.Append(schema.Items)
				.Append(schema.AdditionalProperties)
				.OfType<OpenApiSchema>())
			{
				pending.Push(child);
			}
		}
	}
}
