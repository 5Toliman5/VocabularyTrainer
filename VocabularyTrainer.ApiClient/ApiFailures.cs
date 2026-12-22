using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Common.Wrappers;

namespace VocabularyTrainer.ApiClient
{
	public static class ApiFailures
	{
		// No response at all: connection failure (HttpRequestException without a status) or HttpClient's own timeout,
		// which surfaces as TaskCanceledException. Error responses (404, 500, ...) are not "unreachable".
		public static bool IsUnreachable(Exception exception) =>
			exception is TaskCanceledException or HttpRequestException { StatusCode: null };

		// Any failed HTTP call, with or without a response.
		public static bool IsHttpFailure(Exception exception) => exception is HttpRequestException or TaskCanceledException;

		// Null for 2xx; a Result for expected API failures; throws for anything unexpected.
		internal static async Task<Result?> ToFailureAsync(HttpResponseMessage response)
		{
			if (response.IsSuccessStatusCode) return null;

			ResultErrorKind? kind = response.StatusCode switch
			{
				HttpStatusCode.BadRequest => ResultErrorKind.Validation,
				HttpStatusCode.Unauthorized => ResultErrorKind.Unauthorized,
				HttpStatusCode.NotFound => ResultErrorKind.NotFound,
				HttpStatusCode.Conflict => ResultErrorKind.Conflict,
				HttpStatusCode.TooManyRequests => ResultErrorKind.TooManyRequests,
				_ => null,
			};

			if (kind is null)
			{
				response.EnsureSuccessStatusCode();
			}

			var problem = await ReadProblemAsync(response);

			return Result.Failure(problem?.Detail ?? DefaultMessage(kind!.Value), kind!.Value, problem?.Code);
		}

		private sealed record ApiProblem(string? Detail, string? Code);

		private static async Task<ApiProblem?> ReadProblemAsync(HttpResponseMessage response)
		{
			try
			{
				return await response.Content.ReadFromJsonAsync<ApiProblem>();
			}
			catch (JsonException)
			{
				return null;
			}
		}

		private static string DefaultMessage(ResultErrorKind kind)
		{
			return kind switch
			{
				ResultErrorKind.TooManyRequests => "Too many attempts. Please wait a minute and try again.",
				ResultErrorKind.Unauthorized => "Invalid login or password.",
				_ => "Please check the entered data.",
			};
		}
	}
}
