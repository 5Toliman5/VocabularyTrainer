using System.Net;
using System.Net.Http.Json;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Pronunciation;

namespace VocabularyTrainer.ApiClient.Pronunciation
{
	internal sealed class HttpPronunciationClient(HttpClient httpClient) : IPronunciationClient
	{
		public async Task<Result<byte[]>> GetAsync(int wordId, CancellationToken cancellationToken = default)
		{
			using var response = await httpClient.GetAsync($"api/v1/words/{wordId}/pronunciation", cancellationToken);

			if (response.StatusCode == HttpStatusCode.Accepted)
			{
				return Result<byte[]>.Failure("Pronunciation is being prepared.", ResultErrorKind.Unknown, "pronunciation.pending");
			}

			if (response.IsSuccessStatusCode)
			{
				if (response.Content.Headers.ContentType?.MediaType != "audio/wav") throw new InvalidDataException("Invalid pronunciation media type.");
				return Result<byte[]>.Success(await response.Content.ReadAsByteArrayAsync(cancellationToken));
			}

			if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout)
			{
				var problem = await response.Content.ReadFromJsonAsync<Problem>(cancellationToken);
				return Result<byte[]>.Failure(problem?.Detail ?? "Pronunciation is unavailable.", ResultErrorKind.Unknown, problem?.Code);
			}

			var failure = await ApiFailures.ToFailureAsync(response);
			return Result<byte[]>.Failure(failure!);
		}

		private sealed record Problem(string? Detail, string? Code);
	}
}
