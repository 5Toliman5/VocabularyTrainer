namespace VocabularyTrainer.Api.Contract.Users
{
	// One of the two confirms the deletion: the password, or the code sent to the account's email.
	public record DeleteAccountRequest
	(
		string? Password,
		string? Code
	);
}
