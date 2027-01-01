using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.DataAccess;

namespace VocabularyTrainer.UnitTests.Api
{
	public class InternetReadinessTests
	{
		[Fact]
		public async Task Health_IsUnhealthy_WhenTheDatabaseDoesNotAnswer()
		{
			var options = new DbContextOptionsBuilder<VocabularyTrainerDbContext>()
				.UseSqlServer("Server=tcp:127.0.0.1,1;Database=none;User ID=none;Password=none;Connect Timeout=1")
				.Options;
			await using var database = new VocabularyTrainerDbContext(options);

			var result = await new DatabaseHealthCheck(database).CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

			Assert.Equal(HealthStatus.Unhealthy, result.Status);
		}
	}
}
