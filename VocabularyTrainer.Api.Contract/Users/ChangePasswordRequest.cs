namespace VocabularyTrainer.Api.Contract.Users
{
	// Legacy clients may still send this token. The validated access token identifies the session.
	// CurrentPassword may be empty only for accounts that have no password yet.
	public record ChangePasswordRequest
	(
		string? CurrentPassword,
		string NewPassword,
		string? CurrentRefreshToken
	);
}
