namespace VocabularyTrainer.Client.Core.Services
{
	public sealed class SessionExpiredException() : Exception("The session has expired. Please sign in again.")
	{
	}
}
