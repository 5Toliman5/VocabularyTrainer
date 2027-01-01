using System.Net;
using System.Text;
using System.Text.Json;

namespace VocabularyTrainer.UnitTests.Support;

public sealed record SentRequest(HttpMethod Method, string PathAndQuery, string? Body, string? Authorization, string? Language);

// Answers queued responses in order and remembers what was asked.
public sealed class FakeHttp : HttpMessageHandler
{
	private readonly Queue<Func<HttpResponseMessage>> _responses = new();

	public List<SentRequest> Requests { get; } = [];

	public FakeHttp Reply(HttpStatusCode status = HttpStatusCode.OK, object? json = null)
	{
		var body = json is null
			? null
			: JsonSerializer.Serialize(json, JsonSerializerOptions.Web);

		return ReplyRaw(status, body);
	}

	public FakeHttp ReplyRaw(HttpStatusCode status, string? body)
	{
		_responses.Enqueue(() =>
		{
			var response = new HttpResponseMessage(status);
			if (body is not null) response.Content = new StringContent(body, Encoding.UTF8, "application/json");
			return response;
		});

		return this;
	}

	public FakeHttp Throw(Exception exception)
	{
		_responses.Enqueue(() => throw exception);
		return this;
	}

	public HttpClient Client() => new(this) { BaseAddress = new Uri("http://api.test/") };

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var body = request.Content is null
			? null
			: await request.Content.ReadAsStringAsync(cancellationToken);

		Requests.Add(new SentRequest(
			request.Method,
			request.RequestUri!.PathAndQuery,
			body,
			request.Headers.Authorization?.ToString(),
			request.Headers.AcceptLanguage.Count > 0 ? request.Headers.AcceptLanguage.ToString() : null));

		if (_responses.Count == 0) throw new InvalidOperationException($"Unexpected request: {request.Method} {request.RequestUri}");

		return _responses.Dequeue()();
	}
}
