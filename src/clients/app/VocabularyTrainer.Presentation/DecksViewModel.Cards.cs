using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public sealed partial class DecksViewModel
{
	private IReadOnlyList<WordDto> _browseWords = [];
	private WordDraft? _newCardDraft;
	private bool _newPinEntries;
	private int _browseIndex = -1;

	[ObservableProperty]
	private WordDto? _viewedWord;

	public string CardPosition => ViewedWord is null ? "" : $"{_browseIndex + 1} / {_browseWords.Count}";
	public bool IsViewingCard => ViewedWord is not null;
	public bool CanBrowsePrevious => ViewedWord is not null && _browseIndex > 0;
	public bool CanBrowseNext => Selected is { WordCount: > 0 } && (ViewedWord is null || _browseIndex < _browseWords.Count - 1);

	private bool ViewedChanged => ViewedWord is { } word &&
		(NewWord.Value != word.Value || !NewWord.FilledTranslations().SequenceEqual(word.Translations));

	private async Task<bool> LeaveCardAsync()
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

	public Task ReturnToNewCardAsync() => Runner.RunAsync(async () => { await LeaveCardAsync(); });

	public Task BrowseCardAsync(int direction) => Runner.RunAsync(async () =>
	{
		if (Selected is not { } deck) return;
		int index;
		if (ViewedWord is null)
		{
			var words = await _words.GetAllAsync(deck.Id);
			if (Selected?.Id != deck.Id) return;
			_browseWords = words.OrderByDescending(word => word.DateAdded).ThenByDescending(word => word.Id).ToArray();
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

		if (Selected?.Id != deck.Id) return;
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
