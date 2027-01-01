using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

/// <summary>Translations offered for the word on the card, and where a chosen one goes.</summary>
public sealed partial class TranslationSuggestionsViewModel : ObservableObject
{
	private readonly ITranslationSuggestionsClient _client;
	private readonly DeckSelection _selection;
	private readonly CardEditorViewModel _cards;
	private readonly ActionRunner _runner;
	private int _revision;
	private CancellationTokenSource? _cancellation;
	private IReadOnlyList<TranslationOption> _found = [];

	[ObservableProperty]
	private string _language = "";

	[ObservableProperty]
	private bool _busy;

	[ObservableProperty]
	private string _message = "";

	[ObservableProperty]
	private IReadOnlyList<TranslationOption> _options = [];

	[ObservableProperty]
	private bool _comma;

	public TranslationSuggestionsViewModel(ITranslationSuggestionsClient client, DeckSelection selection,
		CardEditorViewModel cards, ActionRunner runner)
	{
		_client = client;
		_selection = selection;
		_cards = cards;
		_runner = runner;
		selection.CurrentChanged += () =>
		{
			Clear();
			Language = selection.Current?.TranslationLanguageCode ?? "";
		};
		cards.NewWord.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(WordDraft.Value)) Clear(); };
		cards.NewWord.Entries[0].PropertyChanged += EntryChanged;
		cards.NewWord.Entries.CollectionChanged += (_, _) =>
		{
			foreach (var entry in cards.NewWord.Entries)
			{
				entry.PropertyChanged -= EntryChanged;
				entry.PropertyChanged += EntryChanged;
			}
			Refresh();
		};
	}

	public bool Available => _client.Available;

	/// <summary>The line being typed in, where a suggestion after a comma goes.</summary>
	public EntryDraft? ActiveEntry { get; set; }

	private void EntryChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Refresh();

	partial void OnLanguageChanged(string value) => Clear();

	private void Clear()
	{
		_revision++;
		_cancellation?.Cancel();
		_found = [];
		Options = [];
		Message = "";
	}

	public async Task FindAsync()
	{
		if (_selection.Current is not { LanguageCode: { Length: > 0 } source } || string.IsNullOrWhiteSpace(_cards.NewWord.Value)
			|| string.IsNullOrWhiteSpace(Language))
		{
			Message = Strings.SuggestionChooseLanguages;
			return;
		}

		var neutralSource = source.Split('-')[0].ToLowerInvariant();
		var neutralTarget = Language.Split('-')[0].ToLowerInvariant();
		if (neutralSource is not ("en" or "ru" or "de" or "es") || neutralTarget is not ("en" or "ru" or "de" or "es"))
		{
			Message = Strings.SuggestionUnsupported;
			return;
		}

		var word = _cards.NewWord.Value.Trim();
		var deckId = _selection.Current.Id;
		var target = Language;
		var revision = _revision;
		_cancellation?.Cancel();
		var cancellation = new CancellationTokenSource();
		_cancellation = cancellation;
		Options = [];
		Message = Strings.SuggestionLoading;
		Busy = true;
		try
		{
			var found = await _client.FindAsync(word, source, target, cancellation.Token);
			if (revision != _revision || _selection.Current?.Id != deckId || _cards.NewWord.Value.Trim() != word || Language != target) return;

			_found = found;
			Refresh();
			Message = found.Count == 0 ? Strings.SuggestionNone : Strings.SuggestionSelect;
		}
		catch (Exception ex) when (_runner.IsRequestFailure(ex))
		{
			if (revision == _revision) Message = Strings.SuggestionUnavailable;
		}
		finally
		{
			if (_cancellation == cancellation)
			{
				_cancellation = null;
				Busy = false;
			}
			cancellation.Dispose();
		}
	}

	private void Refresh()
	{
		var used = _cards.NewWord.Entries.Where(entry => entry.Kind == TranslationKind.Translation)
			.SelectMany(entry => entry.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
			.ToHashSet(StringComparer.CurrentCultureIgnoreCase);
		Options = _found.Where(option => !used.Contains(option.Text)).DistinctBy(option => option.Text, StringComparer.CurrentCultureIgnoreCase).Take(4).ToArray();
	}

	public void Use(TranslationOption option)
	{
		if (Comma)
		{
			var first = ActiveEntry is { Kind: TranslationKind.Translation } active && _cards.NewWord.Entries.Contains(active)
				? active : _cards.NewWord.Entries.FirstOrDefault(entry => entry.Kind == TranslationKind.Translation);
			if (first is not null)
			{
				first.Text = string.IsNullOrWhiteSpace(first.Text) ? option.Text : first.Text.TrimEnd() + ", " + option.Text;
				Refresh();
				return;
			}
		}
		var empty = _cards.NewWord.Entries.FirstOrDefault(entry => entry.Kind == TranslationKind.Translation && string.IsNullOrWhiteSpace(entry.Text));
		if (empty is null)
		{
			_cards.NewWord.AddEntry();
			empty = _cards.NewWord.Entries[^1];
		}

		if (empty is null)
		{
			Message = Strings.SuggestionNoRoom;
			return;
		}

		empty.Text = option.Text;
		Refresh();
	}
}
