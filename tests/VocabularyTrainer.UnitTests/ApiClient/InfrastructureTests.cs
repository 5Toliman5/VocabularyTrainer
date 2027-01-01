using VocabularyTrainer.Client.Core.Services;
using System.Globalization;
using System.Net;
using global::Common.Wrappers;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.UnitTests.Support;

namespace VocabularyTrainer.UnitTests.ApiClientTests;

public class ApiFailuresTests
{
	[Fact]
	public void ClientFailureClassification_PreservesRetryAndRequestSemantics()
	{
		var failures = new HttpClientFailures();
		var missing = new HttpRequestException("missing", null, HttpStatusCode.NotFound);
		var unavailable = new HttpRequestException("unavailable", null, HttpStatusCode.ServiceUnavailable);

		Assert.True(failures.IsTemporary(new HttpRequestException("offline")));
		Assert.True(failures.IsTemporary(new TimeoutException()));
		Assert.True(failures.IsTemporary(unavailable));
		Assert.False(failures.IsTemporary(missing));
		Assert.True(failures.IsRequestFailure(missing));
		Assert.False(failures.IsRequestFailure(new TimeoutException()));
	}

	[Fact]
	public void Classification()
	{
		var noResponse = new HttpRequestException("refused");
		var serverError = new HttpRequestException("500", null, HttpStatusCode.InternalServerError);

		Assert.True(ApiFailures.IsUnreachable(noResponse));
		Assert.True(ApiFailures.IsUnreachable(new TaskCanceledException()));
		Assert.False(ApiFailures.IsUnreachable(serverError));
		Assert.False(ApiFailures.IsUnreachable(new InvalidOperationException()));
		Assert.True(ApiFailures.IsHttpFailure(serverError));
		Assert.True(ApiFailures.IsHttpFailure(new TaskCanceledException()));
		Assert.False(ApiFailures.IsHttpFailure(new TimeoutException()));
	}

	[Theory]
	[InlineData(HttpStatusCode.BadRequest, ResultErrorKind.Validation)]
	[InlineData(HttpStatusCode.Unauthorized, ResultErrorKind.Unauthorized)]
	[InlineData(HttpStatusCode.NotFound, ResultErrorKind.NotFound)]
	[InlineData(HttpStatusCode.Conflict, ResultErrorKind.Conflict)]
	[InlineData(HttpStatusCode.TooManyRequests, ResultErrorKind.TooManyRequests)]
	public async Task ExpectedStatuses_BecomeResultsWithADefaultMessage(HttpStatusCode status, ResultErrorKind kind)
	{
		using var response = new HttpResponseMessage(status) { Content = new StringContent("<html>") };

		var result = await ApiFailures.ToFailureAsync(response);

		Assert.Equal(kind, result!.ErrorKind);
		Assert.NotEmpty(result.ErrorMessage);
		Assert.Null(result.ErrorCode);
	}

	[Fact]
	public async Task SuccessIsNullAndUnexpectedStatusThrows()
	{
		using var ok = new HttpResponseMessage(HttpStatusCode.NoContent);
		using var broken = new HttpResponseMessage(HttpStatusCode.BadGateway);

		Assert.Null(await ApiFailures.ToFailureAsync(ok));
		await Assert.ThrowsAsync<HttpRequestException>(() => ApiFailures.ToFailureAsync(broken));
	}
}

public class AcceptLanguageHandlerTests
{
	[Theory]
	[InlineData("de-DE", null, "de-DE")]
	[InlineData("de-DE", "fr", "fr")]
	[InlineData("", null, null)]
	public async Task AddsTheUiLanguage(string uiCulture, string? explicitHeader, string? expected)
	{
		var original = CultureInfo.CurrentUICulture;
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(uiCulture);

		try
		{
			var http = new FakeHttp().Reply();
			using var client = new HttpClient(new AcceptLanguageHandler(http));
			var request = new HttpRequestMessage(HttpMethod.Get, "http://api.test/");
			if (explicitHeader is not null) request.Headers.AcceptLanguage.ParseAdd(explicitHeader);

			await client.SendAsync(request);

			Assert.Equal(expected, http.Requests[0].Language);
		}
		finally
		{
			CultureInfo.CurrentUICulture = original;
		}
	}
}

public class AuthHeaderHandlerTests
{
	private sealed class Tokens : IAccessTokenProvider
	{
		public string? Current { get; set; } = "first";
		public string? Refreshed { get; set; } = "second";
		public List<string> Invalidated { get; } = [];
		public List<string?> Rejected { get; } = [];

		public Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken) => Task.FromResult(Current);

		public Task<string?> RefreshAccessTokenAsync(string? rejectedToken, CancellationToken cancellationToken)
		{
			Rejected.Add(rejectedToken);
			return Task.FromResult(Refreshed);
		}

		public Task InvalidateAsync(string rejectedToken)
		{
			Invalidated.Add(rejectedToken);
			return Task.CompletedTask;
		}
	}

	private readonly Tokens _tokens = new();
	private readonly FakeHttp _http = new();

	private HttpClient Client() => new(new AuthHeaderHandler(_tokens) { InnerHandler = _http }) { BaseAddress = new Uri("http://api.test/") };

	[Fact]
	public async Task AttachesTheToken()
	{
		_http.Reply();

		await Client().GetAsync("x");

		Assert.Equal("Bearer first", _http.Requests[0].Authorization);
	}

	[Fact]
	public async Task RetriesOnceWithARefreshedTokenAndTheSameBody()
	{
		_http.Reply(HttpStatusCode.Unauthorized).Reply();
		var request = new HttpRequestMessage(HttpMethod.Post, "x") { Content = new StringContent("payload") };
		request.Headers.Add("X-Custom", "1");

		var response = await Client().SendAsync(request);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal(["first"], _tokens.Rejected);
		Assert.Equal("Bearer second", _http.Requests[1].Authorization);
		Assert.Equal(["payload", "payload"], _http.Requests.Select(r => r.Body!));
	}

	[Fact]
	public async Task ExpiresTheSessionWhenThereIsNoToken()
	{
		_tokens.Current = null;

		await Assert.ThrowsAsync<SessionExpiredException>(() => Client().GetAsync("x"));
		Assert.Empty(_http.Requests);
	}

	[Fact]
	public async Task ExpiresTheSessionWhenRefreshFails()
	{
		_tokens.Refreshed = null;
		_http.Reply(HttpStatusCode.Unauthorized);

		await Assert.ThrowsAsync<SessionExpiredException>(() => Client().GetAsync("x"));
	}

	[Fact]
	public async Task InvalidatesAFreshTokenTheServerStillRejects()
	{
		_http.Reply(HttpStatusCode.Unauthorized).Reply(HttpStatusCode.Unauthorized);

		await Assert.ThrowsAsync<SessionExpiredException>(() => Client().GetAsync("x"));
		Assert.Equal(["second"], _tokens.Invalidated);
	}
}
