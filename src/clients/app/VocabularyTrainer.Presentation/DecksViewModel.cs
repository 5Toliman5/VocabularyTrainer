using CommunityToolkit.Mvvm.ComponentModel;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

public sealed partial class DecksViewModel : ObservableObject
{
	public static IReadOnlyList<int> Palette { get; } =
		[0x385391, 0x8d1c30, 0x146b4a, 0x4b2a78, 0xb8791b, 0x1d4f8a, 0x2f6f73, 0x6b4226, 0x3c3c46, 0xa34a6b];

	private readonly IDictionariesClient _client;
	private readonly IAlgorithmCatalog _catalog;
	private readonly IWordTrainerService _trainer;
	private readonly DeckCatalog _decks;
	private readonly IDialogs _dialogs;
	private readonly IDeckChanges _training;
	private readonly DeckBacks _backs;
	private readonly UiSettings _settings;
	private readonly ShellViewModel _shell;

	public DecksViewModel(IDictionariesClient client, IAlgorithmCatalog catalog, IWordTrainerService trainer, DeckCatalog decks,
		ActionRunner runner, IDialogs dialogs, IDeckChanges training, DeckBacks backs, UiSettings settings, ShellViewModel shell)
	{
		_backs = backs;
		_settings = settings;
		_shell = shell;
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

	public CardBack BackOf(int deckId) => _backs.Of(deckId);
	public CardFace FaceOf(int? deckId) => _settings.DeckFace(deckId);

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

	// A new deck starts as playing cards, so that the face chosen for the app shows on it.
	public void NewDeck() => Editing = new DeckDraft(null, CardBack.Classic, _settings.DefaultDeckLanguage, _settings.DefaultFace);

	public void EditDeck()
	{
		if (Selected is { } deck)
			Editing = new DeckDraft(deck, _backs.Of(deck.Id), face: _settings.DeckFace(deck.Id));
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
			var result = await _client.UpdateAsync(new UpdateDictionaryRequest(id, name, language, draft.Algorithm, draft.Color, draft.NewWordsPerDay, (int)draft.Back));
			if (!result.Successful)
			{
				draft.Error = Messages.Of(result);
				return;
			}

			saved = id;
		}
		else
		{
			var result = await _client.AddAsync(new AddDictionaryRequest(name, language, draft.Algorithm, draft.Color, draft.NewWordsPerDay, (int)draft.Back));
			if (!result.Successful)
			{
				draft.Error = Messages.Of(result);
				return;
			}

			saved = result.Value.Id;
		}

		_settings.SetDeckFace(saved, draft.Face);
		_shell.CardsRestyled();
		Editing = null;
		_training.Invalidate();
		await ReloadAsync(saved);
		if (_decks.Find(saved) is { } stored)
			_backs.Show(stored, draft.Back);
	});

	public Task DeleteDeckAsync() => Runner.RunAsync(async () =>
	{
		if (Editing?.Id is not { } id || _decks.Find(id) is not { } deck)
			return;

		var message = string.Format(Strings.DeleteDictionaryConfirmation, deck.Name, deck.WordCount);
		if (!await _dialogs.ConfirmAsync(Strings.DeleteDeckTitle, message, Strings.Delete))
			return;

		var result = await _client.DeleteAsync(id);
		if (!result.Successful)
		{
			Editing.Error = Messages.Of(result);
			return;
		}

		_backs.Forget(id);
		_settings.ForgetDeckFace(id);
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

		CardSaved?.Invoke(value, translations.FirstOrDefault(entry => entry.Kind == TranslationKind.Translation)?.Text ?? "");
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
