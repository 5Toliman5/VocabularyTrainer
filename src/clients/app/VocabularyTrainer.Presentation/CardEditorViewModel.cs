using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

/// <summary>The card on the table: the one being added, or a stored one being looked through.</summary>
public sealed partial class CardEditorViewModel : ObservableObject
{
	private readonly DeckSelection _selection;
	private readonly IWordsClient _words;
	private readonly IWordTrainerService _trainer;
	private readonly ActionRunner _runner;
	private readonly IDialogs _dialogs;
	private readonly IDeckChanges _training;
	private IReadOnlyList<WordDto> _browseWords = [];
	private WordDraft? _newCardDraft;
	private bool _newPinEntries;
	private int _browseIndex = -1;

	[ObservableProperty]
	private WordDto? _viewedWord;

	/// <summary>Keep the lines for the next word.</summary>
	[ObservableProperty]
	private bool _pinEntries;

	[ObservableProperty]
	private string _addError = "";

	[ObservableProperty]
	private string _addedNote = "";

	public CardEditorViewModel(DeckSelection selection, IWordsClient words, IWordTrainerService trainer, ActionRunner runner,
		IDialogs dialogs, IDeckChanges training)
	{
		_selection = selection;
		_words = words;
		_trainer = trainer;
		_runner = runner;
		_dialogs = dialogs;
		_training = training;
		// With a single line there is nothing to keep, and no control to turn pinning off.
		NewWord.Entries.CollectionChanged += (_, _) => { if (NewWord.Entries.Count <= 1) PinEntries = false; };
	}

	/// <summary>The card being added.</summary>
	public WordDraft NewWord { get; } = new();

	/// <summary>A card was saved: its word and first translation, before the fields are emptied.</summary>
	public event Action<string, string>? CardSaved;

	public string CardPosition => ViewedWord is null ? "" : $"{_browseIndex + 1} / {_browseWords.Count}";
	public bool IsViewingCard => ViewedWord is not null;
	public bool CanBrowsePrevious => ViewedWord is not null && _browseIndex > 0;
	public bool CanBrowseNext => _selection.Current is { WordCount: > 0 } && (ViewedWord is null || _browseIndex < _browseWords.Count - 1);

	private bool ViewedChanged => ViewedWord is { } word &&
		(NewWord.Value != word.Value || !NewWord.FilledTranslations().SequenceEqual(word.Translations));

	/// <summary>Puts the new card back, unless the user stays with changes to a stored one.</summary>
	internal async Task<bool> LeaveAsync()
	{
		if (ViewedWord is null) return true;
		if (!await ResolveViewedChangesAsync()) return false;

		ViewedWord = null;
		_browseIndex = -1;
		if (_newCardDraft is { } draft) CopyDraft(draft, NewWord);
		PinEntries = _newPinEntries;
		_newCardDraft = null;
		OnPropertyChanged(nameof(IsViewingCard));
		OnPropertyChanged(nameof(CardPosition));
		return true;
	}

	public Task ReturnToNewAsync() => _runner.RunAsync(async () => { await LeaveAsync(); });

	public Task BrowseAsync(int direction) => _runner.RunAsync(async () =>
	{
		if (_selection.Current is not { } deck) return;
		int index;
		if (ViewedWord is null)
		{
			var found = await _words.GetAllAsync(deck.Id);
			if (_selection.Current?.Id != deck.Id) return;
			_browseWords = found.OrderByDescending(word => word.DateAdded).ThenByDescending(word => word.Id).ToArray();
			if (_browseWords.Count == 0) return;
			index = direction < 0 ? _browseWords.Count - 1 : 0;
		}
		else
		{
			index = _browseIndex + direction;
			if (index < 0 || index >= _browseWords.Count) return;
			if (!await ResolveViewedChangesAsync()) return;
		}

		var word = await _words.GetByIdAsync(_browseWords[index].Id);
		if (word is null)
		{
			_dialogs.ShowError(Strings.MissingWord);
			return;
		}

		if (_selection.Current?.Id != deck.Id) return;
		if (ViewedWord is null)
		{
			_newCardDraft = CloneDraft(NewWord);
			_newPinEntries = PinEntries;
		}
		_browseIndex = index;
		ViewedWord = word;
		CopyDraft(WordDraft.Of(word), NewWord);
		AddError = AddedNote = "";
		OnPropertyChanged(nameof(IsViewingCard));
		OnPropertyChanged(nameof(CardPosition));
	});

	public Task AddAsync() => _runner.RunAsync(async () =>
	{
		if (ViewedWord is not null)
		{
			await SaveViewedWordAsync();
			return;
		}
		AddedNote = "";
		if (_selection.Current is not { } deck)
		{
			AddError = Strings.NoDeckAvailable;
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

		await _selection.ReloadAsync(deck.Id);
		AddedNote = string.Format(Strings.WordAdded, value, deck.Name);
	});

	private async Task<bool> ResolveViewedChangesAsync()
	{
		if (!ViewedChanged) return true;
		var choice = await _dialogs.UnsavedChangesAsync(Strings.EditWord, Strings.DiscardCardChanges);
		if (choice == UnsavedChoice.Stay) return false;
		if (choice == UnsavedChoice.Discard) return true;
		return await SaveViewedWordAsync();
	}

	private async Task<bool> SaveViewedWordAsync()
	{
		if (ViewedWord is not { } word) return false;
		AddError = NewWord.CardProblem() ?? "";
		if (AddError.Length > 0) return false;

		var request = new UpdateWordRequest(word.Id, NewWord.Value.Trim(), NewWord.FilledTranslations(), word.DateModified);
		var result = await _words.UpdateAsync(request);
		if (!result.Successful)
		{
			AddError = Messages.Of(result);
			return false;
		}

		_training.Invalidate();
		ViewedWord = await _words.GetByIdAsync(word.Id) ?? word;
		AddedNote = Strings.CardChangesSaved;
		return true;
	}

	private static WordDraft CloneDraft(WordDraft source)
	{
		var result = new WordDraft();
		CopyDraft(source, result);
		return result;
	}

	private static void CopyDraft(WordDraft source, WordDraft target)
	{
		target.Value = source.Value;
		target.Entries.Clear();
		foreach (var entry in source.Entries)
		{
			target.Entries.Add(new EntryDraft { Text = entry.Text, Kind = entry.Kind });
		}
		if (target.Entries.Count == 0) target.AddEntry();
	}
}
