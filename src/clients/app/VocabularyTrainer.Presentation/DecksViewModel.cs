using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>The decks screen: which deck is on the table, and what has to be left before that changes.</summary>
public sealed partial class DecksViewModel : ObservableObject
{
	public static IReadOnlyList<int> Palette { get; } =
		[0x385391, 0x8d1c30, 0x146b4a, 0x4b2a78, 0xb8791b, 0x1d4f8a, 0x2f6f73, 0x6b4226, 0x3c3c46, 0xa34a6b];

	private readonly DeckSelection _selection;
	private readonly IAlgorithmCatalog _catalog;
	private readonly DeckBacks _backs;
	private readonly UiSettings _settings;

	public DecksViewModel(DeckSelection selection, CardEditorViewModel cards, TranslationSuggestionsViewModel suggestions,
		DeckSettingsEditor editor, IAlgorithmCatalog catalog, DeckBacks backs, UiSettings settings, ActionRunner runner)
	{
		_selection = selection;
		_catalog = catalog;
		_backs = backs;
		_settings = settings;
		Cards = cards;
		Suggestions = suggestions;
		Editor = editor;
		Runner = runner;
		selection.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(DeckSelection.Current)) OnPropertyChanged(nameof(Selected));
		};
	}

	public CardEditorViewModel Cards { get; }
	public TranslationSuggestionsViewModel Suggestions { get; }
	public DeckSettingsEditor Editor { get; }
	public ActionRunner Runner { get; }
	public IReadOnlyList<DeckDto> Decks => _selection.Decks;
	public IReadOnlyList<AlgorithmInfo> Algorithms { get; private set; } = [];

	public DeckDto? Selected
	{
		get => _selection.Current;
		set => _selection.Current = value;
	}

	/// <summary>Raised when the deck list was reloaded, even with the same content.</summary>
	public event Action? DecksChanged
	{
		add => _selection.Reloaded += value;
		remove => _selection.Reloaded -= value;
	}

	public CardBack BackOf(int deckId) => _backs.Of(deckId);
	public CardFace FaceOf(int? deckId) => _settings.DeckFace(deckId);

	public Task EnterAsync() => Runner.RunAsync(async () =>
	{
		if (Algorithms.Count == 0)
			Algorithms = await _catalog.GetAllAsync();
		await _selection.ReloadAsync(Selected?.Id);
	});

	public void Select(int id) => _ = SelectAsync(id);

	public async Task<bool> SelectAsync(int id)
	{
		if (Runner.IsBusy) return false;
		if (Selected?.Id == id) return true;
		if (!await Cards.LeaveAsync()) return false;
		_selection.Choose(id);
		Cards.AddError = Cards.AddedNote = "";
		return true;
	}

	public void NewDeck() => _ = NewDeckAsync();

	private async Task NewDeckAsync()
	{
		if (await Cards.LeaveAsync())
			Editor.New();
	}

	public void EditDeck() => Editor.Edit();

	public async Task EditDeckForCardsAsync()
	{
		if (await Cards.LeaveAsync()) EditDeck();
	}
}
