using System.Net;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.ApiClient;

public sealed class HttpClientFailures : IClientFailures
{
	public bool IsTemporary(Exception exception) =>
		ApiFailures.IsUnreachable(exception) || exception is TimeoutException or HttpRequestException
		{
			StatusCode: HttpStatusCode.TooManyRequests or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout,
		};

	public bool IsRequestFailure(Exception exception) => ApiFailures.IsHttpFailure(exception);
}
