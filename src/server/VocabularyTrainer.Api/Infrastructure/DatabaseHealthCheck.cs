using Microsoft.Extensions.Diagnostics.HealthChecks;
using VocabularyTrainer.DataAccess;

namespace VocabularyTrainer.Api.Infrastructure;

/// <summary>The API is of no use without its database, so health is whether the database answers.</summary>
internal sealed class DatabaseHealthCheck(VocabularyTrainerDbContext database) : IHealthCheck
{
	public const string Path = "/health";

	public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
		await database.Database.CanConnectAsync(cancellationToken)
			? HealthCheckResult.Healthy()
			: HealthCheckResult.Unhealthy("The database does not answer.");
}
