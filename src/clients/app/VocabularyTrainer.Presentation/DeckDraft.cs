using CommunityToolkit.Mvvm.ComponentModel;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>The settings of a deck while its window is open.</summary>
public sealed partial class DeckDraft : ObservableObject
{
	private (string, string, string, string, int, int, CardBack, CardFace) _original;

	public DeckDraft(DictionaryDto? deck, CardBack back = CardBack.Classic, string? defaultLanguage = null, CardFace face = CardFace.Medallions, string? defaultTranslationLanguage = null)
	{
		Back = back;
		Face = face;
		Id = deck?.Id;
		Name = deck?.Name ?? "";
		Language = deck is null ? defaultLanguage ?? "" : deck.LanguageCode ?? "";
		TranslationLanguage = deck is null ? defaultTranslationLanguage ?? "" : deck.TranslationLanguageCode ?? "";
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
	private string _translationLanguage = "";

	[ObservableProperty]
	private string _algorithm = AlgorithmCodes.Default;

	[ObservableProperty]
	private int _color;

	[ObservableProperty]
	private int _newWordsPerDay;

	[ObservableProperty]
	private CardBack _back;

	[ObservableProperty]
	private CardFace _face;

	[ObservableProperty]
	private string _error = "";

	public bool Changed => Snapshot() != _original;

	private (string, string, string, string, int, int, CardBack, CardFace) Snapshot() => (Name, Language, TranslationLanguage, Algorithm, Color, NewWordsPerDay, Back, Face);
}
