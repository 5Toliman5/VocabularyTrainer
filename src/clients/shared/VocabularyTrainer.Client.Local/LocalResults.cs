using Common;
using Common.Wrappers;

namespace VocabularyTrainer.Client.Local
{
	// The API gives a failure without a code of its own the code of its HTTP status; clients may rely on it.
	internal static class LocalResults
	{
		public static Result Coded(this Result result) =>
			result.Successful || result.ErrorCode is not null
				? result
				: Result.Failure(result.ErrorMessage, result.ErrorKind, DefaultCode(result.ErrorKind));

		public static Result<T> Coded<T>(this Result<T> result) =>
			result.Successful || result.ErrorCode is not null
				? result
				: Result<T>.Failure(result.ErrorMessage, result.ErrorKind, DefaultCode(result.ErrorKind));

		private static string DefaultCode(ResultErrorKind kind) => kind switch
		{
			ResultErrorKind.Validation => "request.invalid",
			ResultErrorKind.NotFound => "resource.not_found",
			ResultErrorKind.Conflict => "resource.conflict",
			ResultErrorKind.Unauthorized => ErrorCodes.Auth.Unauthorized,
			ResultErrorKind.TooManyRequests => "request.rate_limited",
			_ => "server.error",
		};
	}
}
