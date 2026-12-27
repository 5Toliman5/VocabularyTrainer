using System.Text.Json;

namespace VocabularyTrainer.Desktop.Session;

/// <summary>Where the server is: "--api" wins over appsettings.json next to the program.</summary>
public static class ClientConfig
{
	public const string FileName = "appsettings.json";

	/// <summary>Null when there is no usable http or https address; there is no default to fall back on.</summary>
	public static Uri? ApiAddress(string[] args, string folder)
	{
		var option = Array.IndexOf(args, "--api");
		var text = option < 0
			? FromFile(Path.Combine(folder, FileName))
			: args.ElementAtOrDefault(option + 1);

		if (!Uri.TryCreate(text, UriKind.Absolute, out var address) || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
			return null;

		// Without the slash a path such as /vocabulary would be dropped from every request.
		return address.AbsoluteUri.EndsWith('/')
			? address
			: new Uri(address.AbsoluteUri + "/");
	}

	private static string? FromFile(string path)
	{
		try
		{
			using var document = JsonDocument.Parse(File.ReadAllText(path));
			return document.RootElement.TryGetProperty("ApiBaseUrl", out var value) && value.ValueKind == JsonValueKind.String
				? value.GetString()
				: null;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
		{
			return null;
		}
	}
}
