namespace VocabularyTrainer.Client.Core.Services;

public interface IClientFailures
{
	bool IsTemporary(Exception exception);
	bool IsRequestFailure(Exception exception);
}
