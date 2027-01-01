using System.Text.Json;

namespace VocabularyTrainer.Presentation.Settings;

public enum AppLanguage { English, Russian, German, Spanish }

public enum TableTheme { Casino, Evening, Day, Chess, Night, Typewriter }

// Stored as numbers: 2 was the green fans, which are gone and read as the default.
public enum CardBack { Classic = 0, Midnight = 1, Emerald = 2, Chess = 3, Wheels = 4, Rosette = 5, Diamonds = 6, Gold = 7, Crown = 8, Compass = 9, Cube = 10, Stairs = 11, Paper = 12, Sheets = 13 }

public enum CardFace { Medallions, Parchment, Silver, Blueprint, Royal, Onyx }

/// <summary>The only thing that survives a restart. Saved on every change.</summary>
public sealed class UiSettings
{
	private readonly string? _path;
	private Data _data = new();

	/// <param name="path">Null keeps the settings in memory, for tests and measuring runs.</param>
	public UiSettings(string? path)
	{
		_path = path;
		if (path is null || !File.Exists(path))
			return;

		try
		{
			_data = JsonSerializer.Deserialize<Data>(File.ReadAllText(path)) ?? new Data();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			// A damaged file means default settings, not a failed start.
		}
	}

	public static string DefaultPath => InProfile("settings.json");
	public static string OfflinePath => InProfile("settings.offline.json");

	// Decks are known here by number, and the sample decks must not dress the real ones.
	public static string SamplePath => InProfile("settings.sample.json");

	private static string InProfile(string file) => Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VocabularyTrainer.Desktop", file);

	public AppLanguage? Language { get => _data.Language; set => Save(_data with { Language = value }); }
	public TableTheme Theme { get => Known(_data.Theme); set => Save(_data with { Theme = value }); }
	public CardFace Face { get => Known(_data.Face); set => Save(_data with { Face = value }); }
	public CardFace DefaultFace => Known((LocalMode ? _data.LocalDefaultFace : _data.ServerDefaultFace) ?? _data.Face);

	public CardFace DeckFace(int? deck)
	{
		var faces = LocalMode ? _data.LocalDeckFaces : _data.DeckFaces;
		return deck is { } id && faces?.TryGetValue(id, out var face) == true ? Known(face) : DefaultFace;
	}

	public void SetDeckFace(int deck, CardFace face)
	{
		var faces = new Dictionary<int, CardFace>((LocalMode ? _data.LocalDeckFaces : _data.DeckFaces) ?? []);
		faces[deck] = Known(face);
		Save(LocalMode ? _data with { LocalDeckFaces = faces } : _data with { DeckFaces = faces });
	}

	public void ForgetDeckFace(int deck)
	{
		var faces = new Dictionary<int, CardFace>((LocalMode ? _data.LocalDeckFaces : _data.DeckFaces) ?? []);
		if (!faces.Remove(deck)) return;
		Save(LocalMode ? _data with { LocalDeckFaces = faces } : _data with { DeckFaces = faces });
	}

	public void SetAllDeckFaces(CardFace face)
	{
		face = Known(face);
		Save(LocalMode
			? _data with { LocalDefaultFace = face, LocalDeckFaces = null }
			: _data with { ServerDefaultFace = face, DeckFaces = null });
	}
	public string? DefaultDeckLanguage { get => _data.DefaultDeckLanguage; set => Save(_data with { DefaultDeckLanguage = string.IsNullOrWhiteSpace(value) ? null : value }); }
	public string? NativeLanguage { get => _data.NativeLanguage; set => Save(_data with { NativeLanguage = string.IsNullOrWhiteSpace(value) ? null : value }); }
	public bool AutomaticSuggestions { get => _data.AutomaticSuggestions; set => Save(_data with { AutomaticSuggestions = value }); }

	/// <summary>The words are kept on this computer, without an account.</summary>
	public bool LocalMode { get => _data.LocalMode; set => Save(_data with { LocalMode = value }); }

	/// <summary>The back a deck wears, red unless another was chosen. The server knows nothing of it yet.</summary>
	public CardBack DeckBack(int? deck) => deck is { } id && Backs?.TryGetValue(id, out var back) == true ? Known(back) : CardBack.Classic;

	// Deck numbers of this computer and of the server name different decks.
	private Dictionary<int, CardBack>? Backs => LocalMode ? _data.LocalDeckBacks : _data.DeckBacks;

	public void SetDeckBack(int deck, CardBack back)
	{
		if (DeckBack(deck) == back)
			return;

		var backs = new Dictionary<int, CardBack>(Backs ?? []);
		if (back == CardBack.Classic)
			backs.Remove(deck);
		else
			backs[deck] = back;
		Save(LocalMode ? _data with { LocalDeckBacks = backs } : _data with { DeckBacks = backs });
	}

	public bool Sounds { get => _data.Sounds; set => Save(_data with { Sounds = value }); }
	/// <summary>Whether this computer shows the reminders of the account.</summary>
	public bool RemindHere { get => _data.RemindHere; set => Save(_data with { RemindHere = value }); }
	public bool SkipDeleteConfirmation { get => _data.SkipDeleteConfirmation; set => Save(_data with { SkipDeleteConfirmation = value }); }

	/// <summary>False when the last change could not be written.</summary>
	public bool Saved { get; private set; } = true;

	private static T Known<T>(T value) where T : struct, Enum => Enum.IsDefined(value) ? value : default;

	private void Save(Data data)
	{
		_data = data;
		if (_path is null)
			return;

		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
			File.WriteAllText(_path, JsonSerializer.Serialize(data));
			Saved = true;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			Saved = false;
		}
	}

	private sealed record Data
	{
		public AppLanguage? Language { get; init; }
		public TableTheme Theme { get; init; }
		public CardFace Face { get; init; }
		public CardFace? ServerDefaultFace { get; init; }
		public CardFace? LocalDefaultFace { get; init; }
		public Dictionary<int, CardFace>? DeckFaces { get; init; }
		public Dictionary<int, CardFace>? LocalDeckFaces { get; init; }
		public string? DefaultDeckLanguage { get; init; }
		public string? NativeLanguage { get; init; }
		public bool AutomaticSuggestions { get; init; } = true;
		public Dictionary<int, CardBack>? DeckBacks { get; init; }
		public bool LocalMode { get; init; }
		public Dictionary<int, CardBack>? LocalDeckBacks { get; init; }
		public bool Sounds { get; init; } = true;
		public bool RemindHere { get; init; } = true;
		public bool SkipDeleteConfirmation { get; init; }
	}
}
