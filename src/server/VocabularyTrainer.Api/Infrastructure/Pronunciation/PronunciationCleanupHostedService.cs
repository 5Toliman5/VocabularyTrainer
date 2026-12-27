using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.Api.Infrastructure.Pronunciation
{
	public sealed class PronunciationCleanupHostedService(IServiceScopeFactory scopeFactory, ILogger<PronunciationCleanupHostedService> logger) : BackgroundService
	{
		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			using var timer = new PeriodicTimer(TimeSpan.FromHours(1));

			while (await timer.WaitForNextTickAsync(stoppingToken))
			{
				try
				{
					await using var scope = scopeFactory.CreateAsyncScope();
					await scope.ServiceProvider.GetRequiredService<IPronunciationAssetRepository>().PurgeExpiredAsync(100, stoppingToken);
				}
				catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch (Exception)
				{
					logger.LogWarning("Pronunciation cache cleanup failed; it will retry.");
				}
			}
		}
	}
}
