using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using VocabularyTrainer.Api.Contract.Words;

namespace VocabularyTrainer.Api.Infrastructure;

internal sealed class ContractSchemaFilter : ISchemaFilter
{
	public void Apply(OpenApiSchema schema, SchemaFilterContext context)
	{
		var type = context.Type;

		if (type.Assembly != typeof(WordResponse).Assembly) return;

		if (type.IsEnum)
		{
			// Give generated SDKs symbolic names while preserving numeric wire values.
			var names = new OpenApiArray();

			foreach (var name in Enum.GetNames(type))
			{
				names.Add(new OpenApiString(name));
			}

			schema.Extensions["x-enum-varnames"] = names;
			return;
		}

		var optional = type.GetConstructors()
			.SelectMany(constructor => constructor.GetParameters())
			.Where(parameter => parameter.HasDefaultValue)
			.Select(parameter => parameter.Name)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		foreach (var (name, property) in schema.Properties)
		{
			if (property.Nullable || optional.Contains(name)) continue;

			schema.Required.Add(name);
		}
	}
}
