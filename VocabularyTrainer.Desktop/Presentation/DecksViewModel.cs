using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;

namespace VocabularyTrainer.Desktop.Presentation;

public sealed partial class EntryDraft : ObservableObject
{
	[ObservableProperty]
	private string _text = "";

	[ObservableProperty]
	private TranslationKind _kind = TranslationKind.Translation;
}

/// <summary>A word with its lines while it is typed, new or edited.</summary>
public sealed partial class WordDraft : ObservableObject
{
	[ObservableProperty]
	private string _value = "";

	public ObservableCollection<EntryDraft> Entries { get; } = [new()];

	public static WordDraft Of(WordDto word)
	{
		var draft = new WordDraft { Value = word.Value };
		draft.Entries.Clear();
		foreach (var entry in word.Translations)
			draft.Entries.Add(new EntryDraft { Text = entry.Text, Kind = entry.Kind });
		return draft;
	}

	public void AddEntry(TranslationKind kind = TranslationKind.Translation) => Entries.Add(new EntryDraft { Kind = kind });

	// A new card takes three translations, one explanation and one mnemonic; editing a saved word has no such limit.
	private static int Limit(TranslationKind kind) => kind == TranslationKind.Translation ? 3 : 1;

	private bool HasRoom(TranslationKind kind) => Entries.Count(entry => entry.Kind == kind) < Limit(kind);

	/// <summary>The kinds a line may take: those with room left and its own.</summary>
	public IReadOnlyList<TranslationKind> KindsFor(EntryDraft entry) =>
		[.. Enum.GetValues<TranslationKind>().Where(kind => kind == entry.Kind || HasRoom(kind))];

	/// <summary>The kind of the line added next, translations first; null when the card is full.</summary>
	public TranslationKind? NextKind => Enum.GetValues<TranslationKind>().Where(HasRoom).Select(kind => (TranslationKind?)kind).FirstOrDefault();

	/// <summary>Empties the fields and keeps the lines with their kinds.</summary>
	public void ClearTexts()
	{
		Value = "";
		foreach (var entry in Entries)
			entry.Text = "";
	}

	/// <summary>What is wrong with a new card, or null. Lines left empty are no trouble.</summary>
	public string? CardProblem()
	{
		if (string.IsNullOrWhiteSpace(Value))
			return Strings.WordRequired;
		return FilledTranslations().All(entry => entry.Kind != TranslationKind.Translation)
			? Strings.TranslationRequired
			: null;
	}

	public IReadOnlyList<WordTranslationDto> FilledTranslations() => [.. Translations().Where(entry => entry.Text.Length > 0)];

	public void Clear()
	{
		Value = "";
		Entries.Clear();
		AddEntry();
	}

	/// <summary>What is wrong with the input, or null.</summary>
	public string? Problem()
	{
		if (string.IsNullOrWhiteSpace(Value))
			return Strings.WordRequired;
		if (Entries.Any(entry => string.IsNullOrWhiteSpace(entry.Text)))
			return Strings.EmptyEntry;
		return Entries.All(entry => entry.Kind != TranslationKind.Translation)
			? Strings.TranslationRequired
			: null;
	}

	public IReadOnlyList<WordTranslationDto> Translations() => [.. Entries.Select(entry => new WordTranslationDto(entry.Text.Trim(), entry.Kind))];
}

public sealed record LanguageChoice(string Code, string Name)
{
	public override string ToString() => Name;

	public static IReadOnlyList<LanguageChoice> All() =>
	[
		.. CultureInfo.GetCultures(CultureTypes.NeutralCultures)
			.Where(culture => culture.Name.Length is > 0 and <= ValidationLimits.LanguageCodeLength)
			.Select(culture => new LanguageChoice(culture.Name, culture.DisplayName))
			.OrderBy(choice => choice.Name, StringComparer.CurrentCultureIgnoreCase),
	];

	public static string NameOf(string? code)
	{
		if (string.IsNullOrEmpty(code))
			return Strings.NoLanguage;

		try
		{
			return CultureInfo.GetCultureInfo(code).DisplayName;
		}
		catch (CultureNotFoundException)
		{
			return code;
		}
	}
}

/// <summary>The settings of a deck while its window is open.</summary>
public sealed partial class DeckDraft : ObservableObject
{
	private (string, string, string, int, int, CardBack) _original;

	public DeckDraft(DictionaryDto? deck, CardBack back = CardBack.Classic)
	{
		Back = back;
		Id = deck?.Id;
		Name = deck?.Name ?? "";
		Language = deck?.LanguageCode ?? "";
		Algorithm = deck?.AlgorithmCode ?? AlgorithmCodes.Default;
		Color = deck?.ColorRgb ?? DecksViewModel.Palette[0];
		NewWordsPerDay = deck?.NewWordsPerDay ?? ValidationLimits.DefaultNewWordsPerDay;
		WordCount = deck?.WordCount ?? 0;
		_original = Snapshot();
	}

	/// <summary>Null for a deck that does not exist yet.</summary>
	public int? Id { get; }

	public int WordCount { get; }

	[ObservableProperty]
	private string _name = "";

	/// <summary>A culture code; empty for none.</summary>
	[ObservableProperty]
	private string _language = "";

	[ObservableProperty]
	private string _algorithm = AlgorithmCodes.Default;

	[ObservableProperty]
	private int _color;

	[ObservableProperty]
	private int _newWordsPerDay;

	[ObservableProperty]
	private CardBack _back;

	[ObservableProperty]
	private string _error = "";

	public bool Changed => Snapshot() != _original;

	private (string, string, string, int, int, CardBack) Snapshot() => (Name, Language, Algorithm, Color, NewWordsPerDay, Back);
}

public sealed partial class DecksViewModel : ObservableObject
{
	public static IReadOnlyList<int> Palette { get; } =
		[0x385391, 0x8d1c30, 0x146b4a, 0x4b2a78, 0xb8791b, 0x1d4f8a, 0x2f6f73, 0x6b4226, 0x3c3c46, 0xa34a6b];

	private readonly IDictionariesClient _client;
	private readonly IAlgorithmCatalog _catalog;
	private readonly IWordTrainerService _trainer;
	private readonly DeckCatalog _decks;
	private readonly IDialogs _dialogs;
	private readonly TrainingViewModel _training;
	private readonly UiSettings _settings;

	public DecksViewModel(IDictionariesClient client, IAlgorithmCatalog catalog, IWordTrainerService trainer, DeckCatalog decks,
		ActionRunner runner, IDialogs dialogs, TrainingViewModel training, UiSettings settings)
	{
		_settings = settings;
		_client = client;
		_catalog = catalog;
		_trainer = trainer;
		_decks = decks;
		Runner = runner;
		_dialogs = dialogs;
		_training = training;
		NewWord.Entries.CollectionChanged += (_, _) =>
		{
			// With a single line there is nothing to keep, and no control to turn pinning off.
			if (NewWord.Entries.Count <= 1)
				PinEntries = false;
		};
	}

	public CardBack BackOf(int deckId) => _settings.DeckBack(deckId);

	public ActionRunner Runner { get; }
	public IReadOnlyList<DictionaryDto> Decks => _decks.Decks;
	public IReadOnlyList<AlgorithmInfo> Algorithms { get; private set; } = [];

	[ObservableProperty]
	private DictionaryDto? _selected;

	[ObservableProperty]
	private DeckDraft? _editing;

	/// <summary>The card being added.</summary>
	public WordDraft NewWord { get; } = new();

	/// <summary>Keep the lines for the next word.</summary>
	[ObservableProperty]
	private bool _pinEntries;

	[ObservableProperty]
	private string _addError = "";

	[ObservableProperty]
	private string _addedNote = "";

	/// <summary>Raised when the deck list was reloaded, even with the same content.</summary>
	public event Action? DecksChanged;

	/// <summary>A card was saved: its word and first translation, before the fields are emptied.</summary>
	public event Action<string, string>? CardSaved;

	public Task EnterAsync() => Runner.RunAsync(async () =>
	{
		await LoadAlgorithmsAsync();
		await ReloadAsync(Selected?.Id);
	});

	public void Select(int id)
	{
		Selected = _decks.Find(id);
		AddError = AddedNote = "";
	}

	// A new deck starts as slips of white paper.
	public void NewDeck() => Editing = new DeckDraft(null, CardBack.Paper);

	public void EditDeck()
	{
		if (Selected is { } deck)
			Editing = new DeckDraft(deck, _settings.DeckBack(deck.Id));
	}

	/// <summary>Closes the settings, asking first when something was changed.</summary>
	public Task CancelEditAsync() => Runner.RunAsync(async () =>
	{
		if (Editing is not { } draft || (draft.Changed && !await _dialogs.ConfirmAsync(Strings.DeckSettings, Strings.DiscardDeckSettings, Strings.Discard)))
			return;

		Editing = null;
	});

	public Task SaveDeckAsync() => Runner.RunAsync(async () =>
	{
		if (Editing is not { } draft)
			return;

		var name = draft.Name.Trim();
		if (name.Length == 0)
		{
			draft.Error = Strings.DictionaryNameRequired;
			return;
		}

		var language = draft.Language.Length == 0 ? null : draft.Language;
		int saved;
		if (draft.Id is { } id)
		{
			var result = await _client.UpdateAsync(new UpdateDictionaryRequest(id, name, language, draft.Algorithm, draft.Color, draft.NewWordsPerDay));
			if (!result.Successful)
			{
				draft.Error = Messages.Of(result);
				return;
			}

			saved = id;
		}
		else
		{
			var result = await _client.AddAsync(new AddDictionaryRequest(name, language, draft.Algorithm, draft.Color, draft.NewWordsPerDay));
			if (!result.Successful)
			{
				draft.Error = Messages.Of(result);
				return;
			}

			saved = result.Value.Id;
		}

		_settings.SetDeckBack(saved, draft.Back);
		Editing = null;
		_training.Invalidate();
		await ReloadAsync(saved);
	});

	public Task DeleteDeckAsync() => Runner.RunAsync(async () =>
	{
		if (Editing?.Id is not { } id || _decks.Find(id) is not { } deck)
			return;

		if (_decks.Decks.Count <= 1)
		{
			Editing.Error = Strings.CannotDeleteLastDictionary;
			return;
		}

		var message = string.Format(Strings.DeleteDictionaryConfirmation, deck.Name, deck.WordCount);
		if (!await _dialogs.ConfirmAsync(Strings.DeleteDeckTitle, message, Strings.Delete))
			return;

		var result = await _client.DeleteAsync(id);
		if (!result.Successful)
		{
			Editing.Error = Messages.Of(result);
			return;
		}

		_settings.SetDeckBack(id, CardBack.Classic);
		Editing = null;
		_training.Invalidate();
		await ReloadAsync(null);
	});

	public Task AddWordAsync() => Runner.RunAsync(async () =>
	{
		AddedNote = "";
		if (Selected is not { } deck)
		{
			AddError = Strings.NoDictionaryAvailable;
			return;
		}

		AddError = NewWord.CardProblem() ?? "";
		if (AddError.Length > 0)
			return;

		var value = NewWord.Value.Trim();
		var translations = NewWord.FilledTranslations();
		var result = await _trainer.AddWordAsync(new AddWordRequest(value, translations, deck.Id));
		if (!result.Successful)
		{
			AddError = Messages.Of(result);
			return;
		}

		CardSaved?.Invoke(value, translations.First(entry => entry.Kind == TranslationKind.Translation).Text);
		if (PinEntries)
			NewWord.ClearTexts();
		else
			NewWord.Clear();

		await ReloadAsync(deck.Id);
		AddedNote = string.Format(Strings.WordAdded, value, deck.Name);
	});

	private async Task LoadAlgorithmsAsync()
	{
		if (Algorithms.Count == 0)
			Algorithms = await _catalog.GetAllAsync();
	}

	private async Task ReloadAsync(int? selectId)
	{
		await _decks.RefreshAsync();
		Selected = _decks.Find(selectId) ?? _decks.Decks.FirstOrDefault();
		DecksChanged?.Invoke();
	}
}
