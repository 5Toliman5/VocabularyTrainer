using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.Api.Contract.Dictionaries;
using VocabularyTrainer.Api.Contract.Users;
using VocabularyTrainer.Api.Contract.Words;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>
/// Answers on a local port the way the API does, as far as the session tests need: it exercises the real
/// clients and their transport, and says nothing about the real server or about what SQL Server keeps.
/// </summary>
public sealed class StubApi : IDisposable
{
	private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter<VocabularyTrainer.Api.Contract.Auth.VerificationPurpose>() } };

	private readonly HttpListener _listener = new();
	private readonly Dictionary<string, int> _refreshTokens = [];
	private readonly Dictionary<string, int> _accessTokens = [];
	private int _issued;

	public StubApi()
	{
		using (var probe = new TcpListener(IPAddress.Loopback, 0))
		{
			probe.Start();
			Address = new Uri($"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/");
		}

		_listener.Prefixes.Add(Address.AbsoluteUri);
		_listener.Start();
		_ = ListenAsync();
	}

	public Uri Address { get; }

	/// <summary>One word per account; the account is the number before "@" in the login.</summary>
	public Dictionary<int, WordResponse> Words { get; } = [];

	public string Algorithm { get; set; } = "WeightBased";

	/// <summary>Every request is answered 503.</summary>
	public bool Unavailable { get; set; }

	/// <summary>The next review is cut off before an answer arrives.</summary>
	public bool DropNextReview { get; set; }

	public ConcurrentQueue<(string Method, string Path, string Body)> Requests { get; } = new();

	public IReadOnlyCollection<string> RefreshTokens
	{
		get
		{
			lock (_refreshTokens)
				return [.. _refreshTokens.Keys];
		}
	}

	/// <summary>As after "sign out everywhere" on another device.</summary>
	public void RevokeSessions()
	{
		lock (_refreshTokens)
		{
			_refreshTokens.Clear();
			_accessTokens.Clear();
		}
	}

	public void Dispose() => _listener.Close();

	private async Task ListenAsync()
	{
		while (_listener.IsListening)
		{
			HttpListenerContext context;
			try
			{
				context = await _listener.GetContextAsync().ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
			{
				return;
			}

			using var reader = new StreamReader(context.Request.InputStream);
			var body = await reader.ReadToEndAsync().ConfigureAwait(false);
			var path = context.Request.Url!.PathAndQuery;
			var method = context.Request.HttpMethod;
			Requests.Enqueue((method, path, body));

			if (DropNextReview && method == "POST" && path.StartsWith("/api/v1/training/review/", StringComparison.Ordinal))
			{
				DropNextReview = false;
				context.Response.Abort();
				continue;
			}

			var (status, answer) = Answer(method, context.Request.Url.AbsolutePath, body, context.Request.Headers["Authorization"]);
			context.Response.StatusCode = status;
			if (answer is not null)
			{
				context.Response.ContentType = "application/json";
				await context.Response.OutputStream.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(answer, answer.GetType(), Json)).ConfigureAwait(false);
			}

			context.Response.Close();
		}
	}

	private (int Status, object? Body) Answer(string method, string path, string body, string? authorization)
	{
		if (Unavailable)
			return (503, null);

		lock (_refreshTokens)
		{
			switch (path)
			{
				case "/api/v1/auth/login":
					var login = JsonSerializer.Deserialize<LoginRequest>(body, Json)!;
					return (200, Issue(int.Parse(login.Login.Split('@')[0])));
				case "/api/v1/auth/refresh":
					var refresh = JsonSerializer.Deserialize<RefreshTokenRequest>(body, Json)!;
					return _refreshTokens.Remove(refresh.RefreshToken, out var owner) ? (200, Issue(owner)) : (401, null);
				case "/api/v1/auth/logout":
					_refreshTokens.Remove(JsonSerializer.Deserialize<RefreshTokenRequest>(body, Json)!.RefreshToken);
					return (204, null);
			}

			return authorization is not null && _accessTokens.TryGetValue(authorization.Replace("Bearer ", ""), out var account)
				? Signed(method, path, body, account)
				: (401, null);
		}
	}

	private AuthTokensResponse Issue(int account)
	{
		var number = ++_issued;
		_accessTokens[$"access-{number}"] = account;
		_refreshTokens[$"refresh-{number}"] = account;
		return new AuthTokensResponse($"access-{number}", DateTime.UtcNow.AddMinutes(15), $"refresh-{number}", DateTime.UtcNow.AddDays(60),
			new UserResponse(account, $"User {account}"));
	}

	private (int, object?) Signed(string method, string path, string body, int account)
	{
		var deck = account * 10;
		var word = Words.GetValueOrDefault(account);
		var grades = Algorithm == "Fsrs"
			? new[] { ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy }
			: [ReviewGrade.Again, ReviewGrade.Good];

		if (path == "/api/v1/dictionaries")
			return (200, new[] { new DictionaryResponse(deck, $"Deck {account}", "en", Algorithm, word is null ? 0 : 1, HasSchedule: Algorithm == "Fsrs") });
		if (path == "/api/v1/training/candidates")
			return (200, word is null ? [] : new[] { word with { AlgorithmCode = Algorithm, SupportedGrades = grades, RepeatGrades = Algorithm == "Fsrs" ? [ReviewGrade.Again] : [] } });
		if (path == "/api/v1/training/status")
			return (200, new TrainingStatusResponse(null));
		if (path.StartsWith("/api/v1/training/review/", StringComparison.Ordinal))
			return (204, null);
		if (path == "/api/v1/words/paged")
		{
			WordPageItem[] items = word is null ? [] : [new(word.Id, deck, word.DictionaryName, word.Value, word.Translations[0].Text, "en", word.DateAdded, word.DateModified)];
			return (200, new WordPageResponse(items, items.Length, 1, 50, 1, false, false));
		}

		if (word is not null && path == $"/api/v1/words/{word.Id}")
		{
			if (method == "GET")
				return (200, word);

			var update = JsonSerializer.Deserialize<UpdateWordRequest>(body, Json)!;
			if (update.ExpectedDateModified != word.DateModified)
				return (409, new { detail = "stale", code = "word.stale" });

			Words[account] = word with { Value = update.Value, Translations = update.Translations };
			return (204, null);
		}

		return (404, null);
	}

	/// <summary>A word as the server sends it: UTC moments without a marker.</summary>
	public void AddWord(int account, string value)
	{
		var moment = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Unspecified);
		Words[account] = new WordResponse(account * 100, account * 10, $"Deck {account}", value, "en", [new WordTranslationDto("перевод")], moment, moment);
	}
}
