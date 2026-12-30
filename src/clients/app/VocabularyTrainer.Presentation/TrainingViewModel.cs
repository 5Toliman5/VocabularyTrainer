using CommunityToolkit.Mvvm.ComponentModel;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>The movements of the table. Each ends when the cards have come to rest.</summary>
public interface ITrainingStage
{
	/// <summary>A card leaves the deck and lands face up in the middle.</summary>
	Task DealAsync(WordDto card);

	/// <summary>The current card turns over to the side that <see cref="TrainingViewModel.AnswerSide"/> names.</summary>
	Task FlipAsync();

	/// <summary>The current card is thrown onto the pile.</summary>
	Task DiscardAsync(WordDto card);

	/// <summary>The pile is swept back into the deck and shuffled.</summary>
	Task RecycleAsync();

	/// <summary>The scissors cut the current card.</summary>
	Task DestroyAsync(WordDto card);

	/// <summary>The current card goes back into the deck and, if it was thrown, the last one leaves the pile.</summary>
	Task TakeBackAsync(WordDto? current, WordDto returning);

	/// <summary>Everything is taken off the table at once.</summary>
	void Clear();
}

public sealed record EmptyTable(string Title, string Message, bool CanRefresh, bool CanPracticeNow, bool CanAddWord);

public sealed partial class TrainingViewModel : ObservableObject, IDeckChanges
{
	private readonly IWordTrainerService _trainer;
	private readonly DeckCatalog _decks;
	private readonly IDialogs _dialogs;
	private readonly INavigation _navigation;
	private readonly Func<DateTime> _now;
	private readonly UiSettings _settings;
	private readonly DeckBacks _backs;

	// Whether each answer of this sitting was "forgotten", the newest on top.
	private readonly Stack<bool> _answers = [];
	private int? _scope;
	private int? _topDeck;
	private readonly List<(int Deck, int Word)> _pileCards = [];
	private DateTime? _nextDueAt;

	public TrainingViewModel(IWordTrainerService trainer, DeckCatalog decks, ActionRunner runner, IDialogs dialogs, INavigation navigation, UiSettings settings, DeckBacks backs, Func<DateTime>? now = null)
	{
		_settings = settings;
		_backs = backs;
		_trainer = trainer;
		_decks = decks;
		Runner = runner;
		_dialogs = dialogs;
		_navigation = navigation;
		_now = now ?? (() => DateTime.UtcNow);
	}

	public ActionRunner Runner { get; }

	/// <summary>Set by the view before the first action.</summary>
	public ITrainingStage Stage { get; set; } = null!;

	[ObservableProperty]
	private WordDto? _current;

	/// <summary>Which side of the current card is up.</summary>
	[ObservableProperty]
	private bool _answerSide;

	/// <summary>The answer has been seen, so the grades may be chosen.</summary>
	[ObservableProperty]
	private bool _revealed;

	[ObservableProperty]
	private int _deckCount;

	[ObservableProperty]
	private int _pileCount;

	[ObservableProperty]
	private bool _canUndo;

	[ObservableProperty]
	private EmptyTable? _empty;

	[ObservableProperty]
	private TrainingStatus _status = new(null);

	[ObservableProperty]
	private string _deckName = "";

	[ObservableProperty]
	private string _algorithmName = "";

	/// <summary>True when "due" and "new" mean something for the decks in scope.</summary>
	[ObservableProperty]
	private bool _hasSchedule;

	public int? SelectedDeckId => _scope;

	/// <summary>The back the cards of a deck wear.</summary>
	public CardBack BackOfDeck(int deck) => _backs.Of(deck);

	/// <summary>The decks in training that are cut paper; their cards have no printed face.</summary>
	public IReadOnlyList<string> PaperDecks => DecksWearing(CardBack.Paper);

	/// <summary>Those on typed sheets, which bring their own face too.</summary>
	public IReadOnlyList<string> SheetDecks => DecksWearing(CardBack.Sheets);

	private IReadOnlyList<string> DecksWearing(CardBack back) => [.. InScope().Where(deck => _backs.Of(deck.Id) == back).Select(deck => deck.Name)];

	/// <summary>The deck of the card lying on top of the stack; with all decks mixed, of the next card.</summary>
	public int? TopDeckId => _scope ?? _topDeck;

	/// <summary>The cards in the discard pile with their decks, the lowest first.</summary>
	public IReadOnlyList<(int Deck, int Word)> PileCards => _pileCards;

	public CardFace CardFace => _settings.DefaultFace;
	public CardFace FaceOfDeck(int deck) => _settings.DeckFace(deck);

	public IReadOnlyList<DictionaryDto> Decks => _decks.Decks;

	public IReadOnlyList<ReviewGrade> Grades => Current is null
		? []
		: Current.SupportedGrades ?? [ReviewGrade.Again, ReviewGrade.Good];

	/// <summary>The algorithm the help should explain; null when decks of several algorithms are mixed.</summary>
	public string? HelpAlgorithm => Current?.AlgorithmCode ?? _decks.Find(_scope)?.AlgorithmCode;

	public bool HelpIsMixed => Current is null && _scope is null && _decks.Decks.Select(deck => deck.AlgorithmCode).Distinct().Count() > 1;

	/// <summary>The screen was opened: decks may have changed elsewhere.</summary>
	public Task EnterAsync() => LoadTableAsync(EnterCoreAsync);

	public Task SelectDeckAsync(int? deckId) => LoadTableAsync(async () =>
	{
		_scope = deckId;
		if (!_trainer.SetScope(DictionaryScope.FromNullableId(deckId)))
			return;

		ResetTable();
		await ShowNextAsync();
	});

	public Task FlipAsync() => Runner.RunAsync(async () =>
	{
		if (Current is null)
			return;

		AnswerSide = !AnswerSide;
		Revealed |= AnswerSide;
		await Stage.FlipAsync();
	});

	/// <summary>A grade chosen after the answer was seen.</summary>
	public Task GradeAsync(ReviewGrade grade) => LoadTableAsync(async () =>
	{
		if (Revealed && Grades.Contains(grade))
			await AnswerAsync(grade, GradeSource.Chosen);
	});

	/// <summary>"I remember", with or without the answer. Without a card it refreshes.</summary>
	public Task RememberAsync() => LoadTableAsync(async () =>
	{
		if (Current is null)
			await RefreshCoreAsync();
		else if (Grades.Count > 0)
			await AnswerAsync(RememberedGrade, GradeSource.Quick);
	});

	/// <summary>Thrown onto the pile by hand: the same as "I remember".</summary>
	public Task DiscardAsync() => LoadTableAsync(async () =>
	{
		if (Current is not null && Grades.Count > 0)
			await AnswerAsync(RememberedGrade, GradeSource.Quick);
	});

	// A quick movement must not claim that the word was easy: "Easy" is only ever chosen by name.
	private ReviewGrade RememberedGrade => Grades.Contains(ReviewGrade.Good) ? ReviewGrade.Good : Grades.Max();

	public Task RefreshAsync() => LoadTableAsync(RefreshCoreAsync);

	public Task PracticeNowAsync() => LoadTableAsync(async () =>
	{
		await _trainer.StartEarlyPracticeAsync();
		await RecycleAsync();
		await ShowNextAsync();
	});

	public Task UndoAsync() => Runner.RunAsync(async () =>
	{
		if (!_trainer.CanUndo)
			return;

		var current = Current;
		var result = await _trainer.UndoReviewAsync();
		if (!result.Successful)
		{
			_dialogs.ShowError(Messages.Of(result));
			CanUndo = false;
			return;
		}

		var card = _trainer.GetCurrentWord()!;
		var counted = _answers.TryPop(out _) && PileCount > 0;
		if (counted)
		{
			_pileCards.RemoveAt(_pileCards.Count - 1);
			PileCount--;
		}
		Current = null;
		SetCard(card);
		await Stage.TakeBackAsync(current, card);
		await RefreshStatusAsync();
	});

	/// <summary>Asks first: the word and its history are gone for good.</summary>
	public Task DeleteAsync() => Runner.RunAsync(async () =>
	{
		if (Current is not { } word)
			return;

		var message = $"{word.Value}\n\n{Strings.DeleteWordWarning}";
		if (!await _dialogs.ConfirmAsync(Strings.DeleteCardTitle, message, Strings.Delete))
			return;

		var result = await _trainer.DeleteCurrentWordAsync();
		if (!result.Successful)
		{
			_dialogs.ShowError(Messages.Of(result));
			return;
		}

		await Stage.DestroyAsync(word);
		await ShowNextAsync();
	});

	public void AddWord() => _navigation.GoTo(AppPage.Decks);

	/// <summary>Words or decks were changed on another screen: the loaded batch is stale.</summary>
	public void Invalidate()
	{
		_trainer.ResetWords();
		Current = null;
		Stage?.Clear();
		_pileCards.Clear();
		PileCount = 0;
		DeckCount = 0;
		CanUndo = false;
		Empty = null;
	}

	/// <summary>Called now and then: a card may have become due while the empty table was shown.</summary>
	public void Tick()
	{
		if (Empty is { CanRefresh: false } empty && _nextDueAt <= _now())
			Empty = empty with { CanRefresh = true };
	}

	// A table left bare by a lost server says so and can be tried again; it must not look like an empty dictionary.
	private Task LoadTableAsync(Func<Task> action) => Runner.RunAsync(async () =>
	{
		try
		{
			await action();
		}
		catch (Exception ex) when (Current is null && ServerFailures.IsTemporary(ex))
		{
			Empty = new EmptyTable(Strings.ServerUnavailableTitle, Strings.ServerUnavailable, true, false, false);
			throw;
		}
	});

	private async Task EnterCoreAsync()
	{
		await _decks.RefreshAsync();
		if (_scope is { } id && _decks.Find(id) is null)
		{
			_scope = null;
			_trainer.SetScope(DictionaryScope.All);
			ResetTable();
		}

		UpdateHeader();
		if (Current is null)
			await ShowNextAsync();
		else
			await RefreshStatusAsync();
	}

	private async Task RefreshCoreAsync()
	{
		await RecycleAsync();
		await EnterCoreAsync();
	}

	private async Task AnswerAsync(ReviewGrade grade, GradeSource source)
	{
		var card = Current!;
		var result = await _trainer.ReviewCurrentWordAsync(grade, Revealed, source);
		if (!result.Successful)
		{
			_dialogs.ShowError(Messages.Of(result));
			// The card stays unless the server says it cannot be answered any more.
			if (result.ErrorKind is ResultErrorKind.NotFound or ResultErrorKind.Validation or ResultErrorKind.Conflict)
			{
				_trainer.ResetWords();
				Current = null;
				Stage.Clear();
				_pileCards.Clear();
				PileCount = 0;
				await ShowNextAsync();
			}

			return;
		}

		_answers.Push(grade == ReviewGrade.Again);
		Current = null;
		await Stage.DiscardAsync(card);
		_pileCards.Add((card.DictionaryId, card.Id));
		PileCount++;
		await ShowNextAsync();
	}

	private async Task RecycleAsync()
	{
		if (PileCount == 0)
			return;

		_pileCards.Clear();
		PileCount = 0;
		await Stage.RecycleAsync();
	}

	private async Task ShowNextAsync()
	{
		var startsNewRound = _trainer.GetWordsCount() <= (_trainer.GetCurrentWord() is null ? 0 : 1);
		Current = null;
		var word = await _trainer.GetNewWordAsync();
		if (word is not null)
		{
			if (startsNewRound)
				await RecycleAsync();
			SetCard(word);
			await Stage.DealAsync(word);
			await RefreshStatusAsync();
			return;
		}

		DeckCount = 0;
		var status = await RefreshStatusAsync();
		Empty = DescribeEmpty(status);
		CanUndo = _trainer.CanUndo;
		UpdateHeader();
	}

	private void SetCard(WordDto word)
	{
		Empty = null;
		AnswerSide = false;
		Revealed = false;
		DeckCount = Math.Max(0, _trainer.GetWordsCount() - 1);
		// The batch may be at its end; the stack then keeps the back of the card just taken off it.
		_topDeck = _trainer.PeekNextWord()?.DictionaryId ?? word.DictionaryId;
		Current = word;
		CanUndo = _trainer.CanUndo;
		UpdateHeader();
	}

	private void ResetTable()
	{
		Current = null;
		Empty = null;
		_pileCards.Clear();
		PileCount = 0;
		DeckCount = 0;
		CanUndo = false;
		Stage.Clear();
		UpdateHeader();
	}

	private void UpdateHeader()
	{
		DeckName = _decks.Find(_scope)?.Name ?? Strings.AllDecks;
		var codes = Current is null
			? [.. InScope().Select(deck => deck.AlgorithmCode).Distinct()]
			: new[] { Current.AlgorithmCode ?? "" };
		AlgorithmName = codes.Length > 1
			? Strings.TrainingAlgorithmMixed
			: AlgorithmPresentation.Find(codes.FirstOrDefault())?.Name() ?? Strings.TrainingAlgorithmUnknown;
	}

	private IEnumerable<DictionaryDto> InScope() => _decks.Decks.Where(deck => _scope is null || deck.Id == _scope);

	private async Task<TrainingStatus> RefreshStatusAsync()
	{
		var status = await _trainer.GetStatusAsync();
		HasSchedule = InScope().Any(deck => deck.HasSchedule);
		return Status = status;
	}

	private EmptyTable DescribeEmpty(TrainingStatus status)
	{
		var hasWords = InScope().Any(deck => deck.WordCount > 0);
		var scheduled = InScope().Any(deck => deck.WordCount > 0 && deck.HasSchedule);
		var message = _decks.Decks.Count == 0
			? Strings.StartDictionary
			: hasWords ? Strings.NoCards : Strings.StartWords;
		_nextDueAt = scheduled ? status.NextDueAt : null;
		if (scheduled)
		{
			message = Strings.FsrsScheduledMessage;
			if (_nextDueAt is { } next)
				message += $"\n\n{string.Format(Strings.NextReview, next.ToLocalTime())}";
			message += $"\n\n{Strings.PracticeNowExplanation}";
		}

		if (_answers.Count > 0)
			message = $"{string.Format(Strings.SessionSummary, _answers.Count, _answers.Count(forgotten => forgotten))}\n\n{message}";

		var title = !hasWords
			? Strings.NoWordsTitle
			: scheduled ? Strings.DoneForNowTitle : Strings.NoCardsTitle;
		// Refreshing right after an empty answer finds nothing new, unless there is a pile to bring back.
		return new EmptyTable(title, message, PileCount > 0 || _nextDueAt <= _now(), scheduled, !hasWords);
	}
}
