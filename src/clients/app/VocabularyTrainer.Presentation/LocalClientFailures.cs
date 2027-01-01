using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Presentation;

internal sealed class LocalClientFailures : IClientFailures
{
	public bool IsTemporary(Exception exception) => exception is TimeoutException or TaskCanceledException;

	public bool IsRequestFailure(Exception exception) => exception is TaskCanceledException;
}
