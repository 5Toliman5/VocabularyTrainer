using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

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
