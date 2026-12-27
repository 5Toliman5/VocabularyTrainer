namespace VocabularyTrainer.Application.Abstractions
{
	public interface IPronunciationWorkService
	{
		Task<bool> ProcessNextAsync(CancellationToken cancellationToken);
	}
}
