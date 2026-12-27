using System.Text.Json;
using System.Text.Json.Serialization;

namespace VocabularyTrainer.Api.Infrastructure;

// The database keeps UTC without saying so; a client in another language must not have to know that.
internal sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
	public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
		reader.GetDateTime();

	public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
		writer.WriteStringValue(value.Kind == DateTimeKind.Unspecified
			? DateTime.SpecifyKind(value, DateTimeKind.Utc)
			: value.ToUniversalTime());
}
