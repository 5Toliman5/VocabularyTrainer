using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.SampleData;

/// <summary>The data of the "server" held in memory; it is back to the demo set after a restart.</summary>
public sealed class FakeBackend
{
	public FakeBackend(Func<DateTime>? now = null)
	{
		Now = now ?? (() => DateTime.UtcNow);
		DemoData.Fill(this);
	}

	public Func<DateTime> Now { get; }

	/// <summary>Makes every call slow enough to see loading states.</summary>
	public TimeSpan Latency { get; set; }

	/// <summary>Every call fails as if there were no server.</summary>
	public bool Unreachable { get; set; }
	public ReminderSettings Reminders { get; set; } = new(false, new TimeOnly(19, 0), Enum.GetValues<DayOfWeek>());
	public int DueForecast { get; set; }

	internal List<FakeDeck> Decks { get; } = [];
	internal List<FakeWord> Words { get; } = [];
	internal List<FakeReview> Reviews { get; } = [];
	internal int LastDeckId { get; set; }
	internal int LastWordId { get; set; }

	internal async Task CallAsync()
	{
		if (Latency > TimeSpan.Zero)
			await Task.Delay(Latency);

		if (Unreachable)
			throw new HttpRequestException("The demo server is switched off.");
	}

	internal FakeDeck? Deck(int id) => Decks.FirstOrDefault(deck => deck.Id == id);

	internal FakeWord? Word(int id) => Words.FirstOrDefault(word => word.Id == id);

	internal WordDto ToDto(FakeWord word)
	{
		var deck = Deck(word.DeckId)!;
		return new WordDto
		{
			Id = word.Id,
			DictionaryId = deck.Id,
			DictionaryName = deck.Name,
			Value = word.Value,
			LanguageCode = deck.LanguageCode ?? "",
			Translations = [.. word.Translations],
			DateAdded = word.DateAdded,
			DateModified = word.DateModified,
			AlgorithmCode = deck.AlgorithmCode,
			SupportedGrades = Grades(deck.AlgorithmCode),
			RepeatGrades = HasSchedule(deck.AlgorithmCode) ? [ReviewGrade.Again] : [],
		};
	}

	internal static IReadOnlyList<ReviewGrade> Grades(string algorithm) => algorithm is AlgorithmCodes.Fsrs
		? [ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy]
		: [ReviewGrade.Again, ReviewGrade.Good];

	internal static bool HasSchedule(string algorithm) => algorithm is AlgorithmCodes.Fsrs or AlgorithmCodes.Leitner;

	internal static Result<T> Fail<T>(string message, ResultErrorKind kind, string code) => Result<T>.Failure(message, kind, code);
}

internal sealed class FakeDeck
{
	public int Id { get; init; }
	public string Name { get; set; } = "";
	public string? LanguageCode { get; set; }
	public string? TranslationLanguageCode { get; set; }
	public string AlgorithmCode { get; set; } = AlgorithmCodes.Default;
	public int? ColorRgb { get; set; }
	public int? CardBack { get; set; }
	public int NewWordsPerDay { get; set; } = Common.ValidationLimits.DefaultNewWordsPerDay;
}

internal sealed class FakeWord
{
	public int Id { get; init; }
	public int DeckId { get; init; }
	public string Value { get; set; } = "";
	public List<WordTranslationDto> Translations { get; set; } = [];
	public DateTime DateAdded { get; init; }
	public DateTime DateModified { get; set; }
	public Schedule Schedule { get; set; }
}

/// <summary>A rough stand-in for both algorithms; the real ones live on the server.</summary>
internal readonly record struct Schedule(DateTime? NextDueAt, int Repetitions, int Weight)
{
	public static Schedule New => new(null, 0, 5);
}

internal sealed record FakeReview(Guid Id, int WordId, ReviewGrade Grade, DateTime At, Schedule Before, bool? AnswerShown = null, GradeSource? GradeSource = null);
