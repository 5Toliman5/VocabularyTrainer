using System.Text.Json;

namespace VocabularyTrainer.Desktop.Session;

/// <summary>appsettings.json next to the program; "--api" wins over the server address in it.</summary>
public static class ClientConfig
{
	public const string FileName = "appsettings.json";
	public const string OfflineMarker = "offline-only";

	public static bool IsOfflineOnly(string folder) => File.Exists(Path.Combine(folder, OfflineMarker));

	/// <summary>Null when there is no usable http or https address; there is no default to fall back on.</summary>
	public static Uri? ApiAddress(string[] args, string folder)
	{
		var option = Array.IndexOf(args, "--api");
		var text = option < 0
			? FromFile(Path.Combine(folder, FileName), "ApiBaseUrl")
			: args.ElementAtOrDefault(option + 1);

		if (!Uri.TryCreate(text, UriKind.Absolute, out var address) || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
			return null;

		// Without the slash a path such as /vocabulary would be dropped from every request.
		return address.AbsoluteUri.EndsWith('/')
			? address
			: new Uri(address.AbsoluteUri + "/");
	}

	/// <summary>Where new versions are published; null switches the check off.</summary>
	public static string? UpdateSource(string folder) => FromFile(Path.Combine(folder, FileName), "UpdateSource");

	private static string? FromFile(string path, string property)
	{
		try
		{
			using var document = JsonDocument.Parse(File.ReadAllText(path));
			return document.RootElement.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
				? value.GetString()
				: null;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
		{
			return null;
		}
	}
}
