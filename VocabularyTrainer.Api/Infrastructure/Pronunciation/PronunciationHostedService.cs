using VocabularyTrainer.Application.Abstractions;

namespace VocabularyTrainer.Api.Infrastructure.Pronunciation
{
	public sealed class PronunciationHostedService(IServiceScopeFactory scopeFactory, ILogger<PronunciationHostedService> logger) : BackgroundService
	{
		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while (!stoppingToken.IsCancellationRequested)
			{
				var processed = false;

				try
				{
					await using var scope = scopeFactory.CreateAsyncScope();
					processed = await scope.ServiceProvider.GetRequiredService<IPronunciationWorkService>().ProcessNextAsync(stoppingToken);
				}
				catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch (Exception)
				{
					logger.LogWarning("Pronunciation background processing failed; it will retry.");
				}

				if (!processed) await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
			}
		}
	}
}
