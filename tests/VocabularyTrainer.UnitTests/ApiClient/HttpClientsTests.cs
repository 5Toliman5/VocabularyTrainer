using System.Net;
using System.Text.Json;
using global::Common.Wrappers;
using VocabularyTrainer.ApiClient.Clients;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.UnitTests.Support;
using Wire = VocabularyTrainer.Api.Contract.Words;

namespace VocabularyTrainer.UnitTests.ApiClientTests;

public class HttpWordsClientTests
{
	private readonly FakeHttp _http = new();
	private HttpWordsClient Client => new(_http.Client());
	private static readonly DateTime Added = new(2026, 5, 1, 10, 0, 0);

	private static object Word(int id) => new Wire.WordResponse(
		id, 2, "Deck", "Haus", "de",
		[new("дом"), new("здание", Wire.TranslationKind.Explanation)],
		Added, Added, "Fsrs", [Wire.ReviewGrade.Again, Wire.ReviewGrade.Easy]);

	[Theory]
	[InlineData(null, "/api/v1/words")]
	[InlineData(3, "/api/v1/words?dictionaryId=3")]
	public async Task GetAll_MapsTheResponse(int? deck, string url)
	{
		_http.Reply(json: new[] { Word(1) });

		var word = Assert.Single(await Client.GetAllAsync(deck));

		Assert.Equal(url, _http.Requests[0].PathAndQuery);
		Assert.Equal(("Haus", "Fsrs", "дом"), (word.Value, word.AlgorithmCode, word.PrimaryTranslation));
		Assert.Equal([ReviewGrade.Again, ReviewGrade.Easy], word.SupportedGrades!);
		Assert.Equal(TranslationKind.Explanation, word.Translations[1].Kind);
		Assert.Equal(DateTime.SpecifyKind(Added, DateTimeKind.Utc).ToLocalTime(), word.DateAdded);
		// The concurrency token must go back exactly as it came.
		Assert.Equal(Added, word.DateModified);
	}

	[Fact]
	public async Task GetById_ReturnsNullOnlyForNotFound()
	{
		_http.Reply(json: Word(1)).Reply(HttpStatusCode.NotFound).Reply(HttpStatusCode.InternalServerError);

		Assert.Equal(1, (await Client.GetByIdAsync(1))!.Id);
		Assert.Null(await Client.GetByIdAsync(2));
		await Assert.ThrowsAsync<HttpRequestException>(() => Client.GetByIdAsync(3));
	}

	[Fact]
	public async Task GetPaged_EncodesEveryFilter()
	{
		var item = new Wire.WordPageItem(1, 2, "Deck", "Haus", "дом", "de", Added, Added);
		var empty = new Wire.WordPageItem(2, 2, "Deck", "Baum", "", "de", Added, Added);
		_http.Reply(json: new Wire.WordPageResponse([item, empty], 12, 2, 5, 3, true, true));
		var from = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

		var page = await Client.GetPagedAsync(new GetWordsPagedRequest
		{
			Page = 2,
			PageSize = 5,
			DictionaryId = 2,
			Language = "de",
			Search = "a&b +",
			DateFrom = from,
			DateTo = from.AddDays(1),
			SortBy = WordSortBy.Translation,
			SortDesc = false,
		});

		var url = _http.Requests[0].PathAndQuery;
		Assert.StartsWith("/api/v1/words/paged?page=2&pageSize=5&dictionaryId=2&language=de&search=a%26b%20%2B", url);
		Assert.Contains("dateFrom=2026-01-02T03%3A04%3A05.0000000Z", url);
		Assert.Contains("dateTo=2026-01-03", url);
		Assert.EndsWith("&sortBy=Translation&sortDesc=False", url);
		Assert.Equal((12, 2, 5), (page.TotalCount, page.Page, page.PageSize));
		Assert.Equal("дом", page.Items[0].PrimaryTranslation);
		Assert.Empty(page.Items[1].Translations);
	}

	[Fact]
	public async Task GetPaged_OmitsUnsetFiltersAndToleratesNullBody()
	{
		_http.ReplyRaw(HttpStatusCode.OK, "null");

		var page = await Client.GetPagedAsync(new GetWordsPagedRequest());

		Assert.Equal("/api/v1/words/paged?page=1&pageSize=10&sortBy=DateAdded&sortDesc=True", _http.Requests[0].PathAndQuery);
		Assert.Empty(page.Items);
	}

	[Fact]
	public async Task Add_PostsContractAndReturnsId()
	{
		_http.Reply(HttpStatusCode.Created, new Wire.AddWordResponse(17));

		var result = await Client.AddAsync(new AddWordRequest("Haus", [new("дом", TranslationKind.Mnemonic)], 4));

		Assert.Equal(17, result.Value);
		var body = JsonSerializer.Deserialize<Wire.AddWordRequest>(_http.Requests[0].Body!, JsonSerializerOptions.Web)!;
		Assert.Equal((4, "Haus", Wire.TranslationKind.Mnemonic), (body.DictionaryId, body.Value, body.Translations[0].Kind));
	}

	[Fact]
	public async Task Writes_ReturnServerFailures()
	{
		var problem = new { detail = "taken", code = "word.already_exists" };
		_http.Reply(HttpStatusCode.Conflict, problem).Reply(HttpStatusCode.Conflict, problem).Reply(HttpStatusCode.NotFound, problem);

		var added = await Client.AddAsync(new AddWordRequest("a", [], 1));
		var updated = await Client.UpdateAsync(new UpdateWordRequest(5, "a", [new("b")], Added));
		var deleted = await Client.DeleteAsync(5);

		Assert.Equal(("taken", "word.already_exists"), (added.ErrorMessage, added.ErrorCode));
		Assert.Equal(ResultErrorKind.Conflict, updated.ErrorKind);
		Assert.Equal(ResultErrorKind.NotFound, deleted.ErrorKind);
		Assert.Equal([HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete], _http.Requests.Select(r => r.Method));
		Assert.Equal("/api/v1/words/5", _http.Requests[1].PathAndQuery);
	}

	[Fact]
	public async Task Writes_Succeed()
	{
		_http.Reply(HttpStatusCode.NoContent).Reply(HttpStatusCode.NoContent);

		Assert.True((await Client.UpdateAsync(new UpdateWordRequest(5, "a", [new("b")], Added))).Successful);
		Assert.True((await Client.DeleteAsync(5)).Successful);
	}
}

public class HttpDictionariesClientTests
{
	private readonly FakeHttp _http = new();
	private HttpDictionariesClient Client => new(_http.Client());
	private static readonly object Deck = new VocabularyTrainer.Api.Contract.Dictionaries.DictionaryResponse(1, "Deck", "de", "Fsrs", 3, 255);
	private static readonly DictionaryDto Expected = new(1, "Deck", "de", "Fsrs", 3, 255);

	[Fact]
	public async Task Reads()
	{
		_http.Reply(json: new[] { Deck }).Reply(json: Deck).Reply(HttpStatusCode.NotFound).ReplyRaw(HttpStatusCode.OK, "null");

		Assert.Equal(Expected, Assert.Single(await Client.GetAllAsync()));
		Assert.Equal(Expected, await Client.GetByIdAsync(1));
		Assert.Null(await Client.GetByIdAsync(2));
		Assert.Null(await Client.GetByIdAsync(3));
	}

	[Fact]
	public async Task Writes()
	{
		_http.Reply(HttpStatusCode.Created, Deck).Reply(HttpStatusCode.NoContent).Reply(HttpStatusCode.NoContent);

		var added = await Client.AddAsync(new AddDictionaryRequest("Deck", "de", "Fsrs", 255));
		var updated = await Client.UpdateAsync(new UpdateDictionaryRequest(1, "Deck", "de", "Fsrs"));
		var deleted = await Client.DeleteAsync(1);

		Assert.Equal(Expected, added.Value);
		Assert.True(updated.Successful && deleted.Successful);
		Assert.Equal("/api/v1/dictionaries/1", _http.Requests[1].PathAndQuery);
		Assert.Contains("\"colorRgb\":255", _http.Requests[0].Body);
	}

	[Fact]
	public async Task Add_ReturnsFailure()
	{
		_http.Reply(HttpStatusCode.BadRequest, new { detail = "bad", code = "c" });

		var result = await Client.AddAsync(new AddDictionaryRequest("Deck", null));

		Assert.Equal((ResultErrorKind.Validation, "bad", "c"), (result.ErrorKind, result.ErrorMessage, result.ErrorCode));
	}
}

public class HttpTrainingAndCatalogClientTests
{
	private readonly FakeHttp _http = new();
	private HttpTrainingClient Client => new(_http.Client());

	[Fact]
	public async Task GetCandidates_BuildsTheQuery()
	{
		_http.Reply(json: Array.Empty<object>()).ReplyRaw(HttpStatusCode.OK, "null");

		await Client.GetCandidatesAsync(DictionaryScope.All, 25);
		var none = await Client.GetCandidatesAsync(DictionaryScope.Single(3), 200, includeEarly: true, afterWordId: 9);

		Assert.Empty(none);
		Assert.StartsWith("/api/v1/training/candidates?scope=all&limit=25&includeEarly=false&afterWordId=0&dayStart=", _http.Requests[0].PathAndQuery);
		Assert.StartsWith("/api/v1/training/candidates?scope=3&limit=200&includeEarly=true&afterWordId=9&dayStart=", _http.Requests[1].PathAndQuery);
	}

	[Fact]
	public async Task StatusAndGrades()
	{
		var due = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		_http.Reply(json: new Wire.TrainingStatusResponse(due, 2, 3, 4))
			.Reply(json: new[] { Wire.ReviewGrade.Good })
			.ReplyRaw(HttpStatusCode.OK, "null");

		var status = await Client.GetStatusAsync(DictionaryScope.All);

		Assert.Equal((due, 2, 3, 4), (status.NextDueAt, status.DueCount, status.NewCount, status.ReviewedToday));
		Assert.Equal([ReviewGrade.Good], await Client.GetSupportedGradesAsync(2));
		Assert.Empty(await Client.GetSupportedGradesAsync(2));
		Assert.StartsWith("/api/v1/training/status?scope=all&dayStart=", _http.Requests[0].PathAndQuery);
		Assert.Equal("/api/v1/training/supported-grades?dictionaryId=2", _http.Requests[1].PathAndQuery);
	}

	[Fact]
	public async Task UndoReview()
	{
		_http.Reply(HttpStatusCode.NoContent).Reply(HttpStatusCode.Conflict, new { detail = "late", code = "training.undo_unavailable" });
		var id = Guid.NewGuid();

		var ok = await Client.UndoReviewAsync(id);
		var rejected = await Client.UndoReviewAsync(id);

		Assert.True(ok.Successful);
		Assert.Equal(ResultErrorKind.Conflict, rejected.ErrorKind);
		Assert.Equal($"/api/v1/training/review/{id}", _http.Requests[0].PathAndQuery);
	}

	[Fact]
	public async Task ApplyReview()
	{
		_http.Reply(HttpStatusCode.NoContent).Reply(HttpStatusCode.Conflict, new { detail = "again", code = "training.review_conflict" });
		var id = Guid.NewGuid();

		var ok = await Client.ApplyReviewAsync(new ReviewWordRequest(5, 2, ReviewGrade.Easy, id));
		var conflict = await Client.ApplyReviewAsync(new ReviewWordRequest(5, 2, ReviewGrade.Easy, id));

		Assert.True(ok.Successful);
		Assert.Equal(ResultErrorKind.Conflict, conflict.ErrorKind);
		Assert.Equal("/api/v1/training/review/5", _http.Requests[0].PathAndQuery);
		Assert.Contains($"\"reviewId\":\"{id}\"", _http.Requests[0].Body);
		Assert.Contains("\"grade\":3", _http.Requests[0].Body);
	}

	[Fact]
	public async Task AlgorithmCatalog()
	{
		var item = new VocabularyTrainer.Api.Contract.Algorithms.AlgorithmInfoResponse(
			"Fsrs", "FSRS", "d", VocabularyTrainer.Api.Contract.Algorithms.AlgorithmCost.Cheap, [Wire.ReviewGrade.Hard]);
		_http.Reply(json: new[] { item }).ReplyRaw(HttpStatusCode.OK, "null");
		var catalog = new HttpAlgorithmCatalog(_http.Client());

		var algorithm = Assert.Single(await catalog.GetAllAsync());

		Assert.Equal((AlgorithmCost.Cheap, ReviewGrade.Hard), (algorithm.Cost, algorithm.SupportedGrades[0]));
		Assert.Empty(await catalog.GetAllAsync());
	}
}
