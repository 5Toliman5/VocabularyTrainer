using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	public class AlgorithmsSeeder(ITrainingAlgorithmRegistry registry, IAlgorithmRepository algorithms)
	{
		public async Task SeedAsync()
		{
			foreach (var algorithm in registry.All)
			{
				await algorithms.EnsureExistsAsync(algorithm.Info.Code);
			}
		}
	}
}
