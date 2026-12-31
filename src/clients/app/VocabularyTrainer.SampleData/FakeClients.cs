using Common;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.SampleData;

public sealed class FakeDictionariesClient(FakeBackend backend) : IDictionariesClient
{
	public async Task<List<DictionaryDto>> GetAllAsync()
	{
		await backend.CallAsync();
		return [.. backend.Decks.Select(ToDto)];
	}

	public async Task<DictionaryDto?> GetByIdAsync(int dictionaryId)
	{
		await backend.CallAsync();
		return backend.Deck(dictionaryId) is { } deck ? ToDto(deck) : null;
	}

	public async Task<Result<DictionaryDto>> AddAsync(AddDictionaryRequest request)
	{
		await backend.CallAsync();
		var name = request.Name.Trim();
		if (name.Length == 0 || name.Length > ValidationLimits.DictionaryNameLength)
			return FakeBackend.Fail<DictionaryDto>(Strings.DictionaryNameRequired, ResultErrorKind.Validation, ErrorCodes.Dictionary.InvalidDetails);
		if (NameTaken(name, 0))
			return FakeBackend.Fail<DictionaryDto>(Strings.DuplicateDictionaryName, ResultErrorKind.Conflict, ErrorCodes.Dictionary.AlreadyExists);

		var deck = new FakeDeck
		{
			Id = ++backend.LastDeckId,
			Name = name,
			LanguageCode = request.LanguageCode,
			TranslationLanguageCode = string.IsNullOrWhiteSpace(request.TranslationLanguageCode) ? null : request.TranslationLanguageCode.Trim(),
			AlgorithmCode = request.AlgorithmCode,
			ColorRgb = request.ColorRgb,
			CardBack = request.CardBack,
			NewWordsPerDay = request.NewWordsPerDay ?? ValidationLimits.DefaultNewWordsPerDay,
		};
		backend.Decks.Add(deck);
		return Result<DictionaryDto>.Success(ToDto(deck));
	}

	public async Task<Result> UpdateAsync(UpdateDictionaryRequest request)
	{
		await backend.CallAsync();
		var name = request.Name.Trim();
		if (backend.Deck(request.DictionaryId) is not { } deck)
			return Result.Failure(Strings.DeckNotFound, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
		if (name.Length == 0 || name.Length > ValidationLimits.DictionaryNameLength)
			return Result.Failure(Strings.DictionaryNameRequired, ResultErrorKind.Validation, ErrorCodes.Dictionary.InvalidDetails);
		if (NameTaken(name, deck.Id))
			return Result.Failure(Strings.DuplicateDictionaryName, ResultErrorKind.Conflict, ErrorCodes.Dictionary.AlreadyExists);

		deck.Name = name;
		deck.LanguageCode = request.LanguageCode;
		if (request.TranslationLanguageCode is not null)
			deck.TranslationLanguageCode = string.IsNullOrWhiteSpace(request.TranslationLanguageCode) ? null : request.TranslationLanguageCode.Trim();
		deck.AlgorithmCode = request.AlgorithmCode;
		deck.ColorRgb = request.ColorRgb ?? deck.ColorRgb;
		deck.CardBack = request.CardBack ?? deck.CardBack;
		deck.NewWordsPerDay = request.NewWordsPerDay ?? deck.NewWordsPerDay;
		return Result.Success();
	}

	public async Task<Result> DeleteAsync(int dictionaryId)
	{
		await backend.CallAsync();
		if (backend.Deck(dictionaryId) is not { } deck)
			return Result.Failure(Strings.DeckNotFound, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);

		backend.Decks.Remove(deck);
		foreach (var word in backend.Words.Where(word => word.DeckId == dictionaryId).ToList())
			backend.Words.Remove(word);
		return Result.Success();
	}

	private bool NameTaken(string name, int except) =>
		backend.Decks.Any(deck => deck.Id != except && string.Equals(deck.Name, name, StringComparison.CurrentCultureIgnoreCase));

	private DictionaryDto ToDto(FakeDeck deck) => new(deck.Id, deck.Name, deck.LanguageCode, deck.AlgorithmCode,
		backend.Words.Count(word => word.DeckId == deck.Id), deck.ColorRgb, deck.NewWordsPerDay, deck.CardBack, FakeBackend.HasSchedule(deck.AlgorithmCode), deck.TranslationLanguageCode);
}

public sealed class FakeWordsClient(FakeBackend backend) : IWordsClient
{
	public async Task<List<WordDto>> GetAllAsync(int? dictionaryId = null)
	{
		await backend.CallAsync();
		return [.. backend.Words.Where(word => dictionaryId is null || word.DeckId == dictionaryId).Select(backend.ToDto)];
	}

	public async Task<WordDto?> GetByIdAsync(int wordId)
	{
		await backend.CallAsync();
		return backend.Word(wordId) is { } word ? backend.ToDto(word) : null;
	}

	public async Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request)
	{
		await backend.CallAsync();
		var words = backend.Words.Select(backend.ToDto);
		if (request.DictionaryId is { } deck)
			words = words.Where(word => word.DictionaryId == deck);
		if (!string.IsNullOrEmpty(request.Language))
			words = words.Where(word => word.LanguageCode == request.Language);
		if (!string.IsNullOrWhiteSpace(request.Search))
		{
			var search = request.Search.Trim();
			words = words.Where(word => word.Value.Contains(search, StringComparison.CurrentCultureIgnoreCase)
				|| word.Translations.Any(entry => entry.Text.Contains(search, StringComparison.CurrentCultureIgnoreCase)));
		}

		// The filter dates are local days; the stored moments are UTC.
		if (request.DateFrom is { } from)
			words = words.Where(word => word.DateAdded.ToLocalTime().Date >= from.Date);
		if (request.DateTo is { } to)
			words = words.Where(word => word.DateAdded.ToLocalTime().Date <= to.Date);

		Func<WordDto, object> key = request.SortBy switch
		{
			WordSortBy.Value => word => word.Value,
			WordSortBy.Translation => word => word.PrimaryTranslation,
			WordSortBy.DictionaryName => word => word.DictionaryName,
			WordSortBy.Language => word => word.LanguageCode,
			_ => word => word.DateAdded,
		};
		var sorted = request.SortDesc
			? words.OrderByDescending(key).ThenByDescending(word => word.Id).ToList()
			: words.OrderBy(key).ThenBy(word => word.Id).ToList();
		var items = sorted.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToList();
		return new PagedResult<WordDto>(items, sorted.Count, request.Page, request.PageSize);
	}

	public async Task<Result<int>> AddAsync(AddWordRequest request)
	{
		await backend.CallAsync();
		if (backend.Deck(request.DictionaryId) is null)
			return FakeBackend.Fail<int>(Strings.DeckNotFound, ResultErrorKind.NotFound, ErrorCodes.Dictionary.NotFound);
		if (Invalid(request.Value, request.Translations) is { } invalid)
			return FakeBackend.Fail<int>(invalid.ErrorMessage, invalid.ErrorKind, invalid.ErrorCode!);
		if (backend.Words.Any(word => word.DeckId == request.DictionaryId && string.Equals(word.Value, request.Value.Trim(), StringComparison.CurrentCultureIgnoreCase)))
			return FakeBackend.Fail<int>(Strings.DuplicateWord, ResultErrorKind.Conflict, ErrorCodes.Word.AlreadyExists);

		var now = backend.Now();
		var added = new FakeWord
		{
			Id = ++backend.LastWordId,
			DeckId = request.DictionaryId,
			Value = request.Value.Trim(),
			Translations = [.. request.Translations],
			DateAdded = now,
			DateModified = now,
			Schedule = Schedule.New,
		};
		backend.Words.Add(added);
		return Result<int>.Success(added.Id);
	}

	public async Task<Result> UpdateAsync(UpdateWordRequest request)
	{
		await backend.CallAsync();
		if (backend.Word(request.WordId) is not { } word)
			return Result.Failure(Strings.MissingWord, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);
		if (word.DateModified != request.ExpectedDateModified)
			return Result.Failure(Strings.StaleWord, ResultErrorKind.Conflict, ErrorCodes.Word.Stale);
		if (Invalid(request.Value, request.Translations) is { } invalid)
			return invalid;
		if (backend.Words.Any(other => other.Id != word.Id && other.DeckId == word.DeckId && string.Equals(other.Value, request.Value.Trim(), StringComparison.CurrentCultureIgnoreCase)))
			return Result.Failure(Strings.DuplicateWord, ResultErrorKind.Conflict, ErrorCodes.Word.AlreadyExists);

		word.Value = request.Value.Trim();
		word.Translations = [.. request.Translations];
		word.DateModified = backend.Now();
		return Result.Success();
	}

	public async Task<Result> DeleteAsync(int wordId)
	{
		await backend.CallAsync();
		if (backend.Word(wordId) is not { } word)
			return Result.Failure(Strings.MissingWord, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);

		backend.Words.Remove(word);
		return Result.Success();
	}

	private static Result? Invalid(string value, IReadOnlyList<WordTranslationDto> translations)
	{
		if (string.IsNullOrWhiteSpace(value) || value.Length > ValidationLimits.WordLength)
			return Result.Failure(Strings.WordRequired, ResultErrorKind.Validation, ErrorCodes.Word.InvalidValue);
		if (translations.Any(entry => string.IsNullOrWhiteSpace(entry.Text) || entry.Text.Length > ValidationLimits.TranslationLength))
			return Result.Failure(Strings.EmptyEntry, ResultErrorKind.Validation, ErrorCodes.Word.InvalidTranslation);
		return null;
	}
}

public sealed class FakeTrainingClient(FakeBackend backend) : ITrainingClient
{
	private readonly Random _random = new(7);

	public async Task<List<WordDto>> GetCandidatesAsync(DictionaryScope scope, int limit, bool includeEarly = false, int afterWordId = 0)
	{
		await backend.CallAsync();
		var now = backend.Now();
		var queues = new List<List<FakeWord>>();
		foreach (var deck in InScope(scope))
		{
			var words = backend.Words.Where(word => word.DeckId == deck.Id);
			if (!FakeBackend.HasSchedule(deck.AlgorithmCode))
			{
				if (!includeEarly)
					queues.Add([.. words.OrderBy(word => -Math.Log(1 - _random.NextDouble()) / (word.Schedule.Weight + 1)).Take(limit)]);
				continue;
			}

			if (includeEarly)
			{
				queues.Add([.. words.Where(word => word.Id > afterWordId && word.Schedule.NextDueAt > now).OrderBy(word => word.Id).Take(limit)]);
				continue;
			}

			var due = words.Where(word => word.Schedule.NextDueAt <= now).OrderBy(word => word.Schedule.NextDueAt);
			var fresh = words.Where(word => word.Schedule.NextDueAt is null).Take(NewLeft(deck));
			queues.Add([.. due.Concat(fresh).Take(limit)]);
		}

		// Decks take turns, as the server merges them.
		var merged = Enumerable.Range(0, queues.Count == 0 ? 0 : queues.Max(queue => queue.Count))
			.SelectMany(i => queues.Where(queue => i < queue.Count).Select(queue => queue[i]));
		if (includeEarly)
			merged = merged.OrderBy(word => word.Id);
		return [.. merged.Take(limit).Select(backend.ToDto)];
	}

	public async Task<TrainingStatus> GetStatusAsync(DictionaryScope scope)
	{
		await backend.CallAsync();
		var now = backend.Now();
		var decks = InScope(scope).ToList();
		var scheduled = decks.Where(deck => FakeBackend.HasSchedule(deck.AlgorithmCode)).ToList();
		var words = backend.Words.Where(word => scheduled.Any(deck => deck.Id == word.DeckId)).ToList();
		var ids = backend.Words.Where(word => decks.Any(deck => deck.Id == word.DeckId)).Select(word => word.Id).ToHashSet();
		return new TrainingStatus(
			words.Where(word => word.Schedule.NextDueAt > now).Min(word => word.Schedule.NextDueAt),
			words.Count(word => word.Schedule.NextDueAt <= now),
			scheduled.Sum(deck => Math.Min(NewLeft(deck), words.Count(word => word.DeckId == deck.Id && word.Schedule.NextDueAt is null))),
			backend.Reviews.Count(review => ids.Contains(review.WordId) && review.At.ToLocalTime().Date == now.ToLocalTime().Date));
	}

	public async Task<Result> ApplyReviewAsync(ReviewWordRequest request)
	{
		await backend.CallAsync();
		if (backend.Word(request.WordId) is not { } word || word.DeckId != request.DictionaryId)
			return Result.Failure(Strings.MissingWord, ResultErrorKind.NotFound, ErrorCodes.Word.NotFound);

		var deck = backend.Deck(word.DeckId)!;
		if (!FakeBackend.Grades(deck.AlgorithmCode).Contains(request.Grade))
			return Result.Failure(Strings.UnsupportedDeckGrade, ResultErrorKind.Validation, ErrorCodes.Training.InvalidGrade);

		if (backend.Reviews.FirstOrDefault(review => review.Id == request.ReviewId) is { } applied)
			return applied.WordId == word.Id && applied.Grade == request.Grade
				? Result.Success()
				: Result.Failure(Strings.StaleWord, ResultErrorKind.Conflict, ErrorCodes.Training.ReviewConflict);

		var now = backend.Now();
		var before = word.Schedule;
		backend.Reviews.Add(new FakeReview(request.ReviewId, word.Id, request.Grade, now, before, request.AnswerShown, request.GradeSource));
		word.Schedule = Next(before, request.Grade, now);
		return Result.Success();
	}

	public async Task<Result> UndoReviewAsync(Guid reviewId)
	{
		await backend.CallAsync();
		var review = backend.Reviews.FirstOrDefault(item => item.Id == reviewId);
		if (review is null)
			return Result.Failure(Strings.UndoUnavailable, ResultErrorKind.NotFound, ErrorCodes.Training.ReviewNotFound);
		if (backend.Reviews.Last(item => item.WordId == review.WordId) != review || backend.Word(review.WordId) is not { } word)
			return Result.Failure(Strings.UndoUnavailable, ResultErrorKind.Conflict, ErrorCodes.Training.UndoUnavailable);

		word.Schedule = review.Before;
		backend.Reviews.Remove(review);
		return Result.Success();
	}

	public async Task<IReadOnlyList<ReviewGrade>> GetSupportedGradesAsync(int dictionaryId)
	{
		await backend.CallAsync();
		return FakeBackend.Grades(backend.Deck(dictionaryId)?.AlgorithmCode ?? AlgorithmCodes.Default);
	}

	private static Schedule Next(Schedule schedule, ReviewGrade grade, DateTime now)
	{
		var weight = Math.Clamp(schedule.Weight + grade switch { ReviewGrade.Good => -1, ReviewGrade.Easy => -2, _ => 1 }, 0, 10);
		if (grade == ReviewGrade.Again)
			return new Schedule(now.AddDays(1), 0, weight);

		// An early success leaves the schedule alone.
		if (schedule.NextDueAt > now)
			return schedule with { Weight = weight };

		var days = (grade switch { ReviewGrade.Hard => 1, ReviewGrade.Good => 3, _ => 7 }) * (schedule.Repetitions + 1);
		return new Schedule(now.AddDays(days), schedule.Repetitions + 1, weight);
	}

	private int NewLeft(FakeDeck deck)
	{
		var today = backend.Now().ToLocalTime().Date;
		var introduced = backend.Reviews.Count(review => review.Before.NextDueAt is null
			&& review.At.ToLocalTime().Date == today && backend.Word(review.WordId)?.DeckId == deck.Id);
		return Math.Max(0, deck.NewWordsPerDay - introduced);
	}

	private IEnumerable<FakeDeck> InScope(DictionaryScope scope) =>
		backend.Decks.Where(deck => scope.IsAll || deck.Id == scope.DictionaryId);
}

public sealed class FakeAlgorithmCatalog(FakeBackend backend) : IAlgorithmCatalog
{
	public async Task<IReadOnlyList<AlgorithmInfo>> GetAllAsync()
	{
		await backend.CallAsync();
		return
		[
			new(AlgorithmCodes.WeightBased, Strings.TrainingAlgorithmWeight, "", AlgorithmCost.Free, FakeBackend.Grades(AlgorithmCodes.WeightBased)),
			new(AlgorithmCodes.Fsrs, Strings.TrainingAlgorithmFsrs, "", AlgorithmCost.Free, FakeBackend.Grades(AlgorithmCodes.Fsrs), HasSchedule: true),
			new(AlgorithmCodes.Leitner, Strings.TrainingAlgorithmLeitner, "", AlgorithmCost.Free, FakeBackend.Grades(AlgorithmCodes.Leitner), HasSchedule: true),
		];
	}
}

public sealed class FakeRemindersClient(FakeBackend backend) : IRemindersClient
{
	public async Task<ReminderSettings> GetSettingsAsync()
	{
		await backend.CallAsync();
		return backend.Reminders;
	}

	public async Task<Result> SaveSettingsAsync(ReminderSettings settings)
	{
		await backend.CallAsync();
		if (settings.Enabled && settings.Days.Count == 0)
			return Result.Failure(Strings.ReminderDaysRequired, ResultErrorKind.Validation, ErrorCodes.Reminders.InvalidSettings);

		backend.Reminders = settings;
		return Result.Success();
	}

	public async Task<IReadOnlyList<DueForecast>> GetForecastAsync(IReadOnlyList<DateTime> momentsUtc)
	{
		await backend.CallAsync();
		return [.. momentsUtc.Select(at => new DueForecast(at, backend.DueForecast))];
	}
}
