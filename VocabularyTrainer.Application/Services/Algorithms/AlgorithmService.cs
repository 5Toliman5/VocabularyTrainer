using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	public class AlgorithmService(ITrainingAlgorithmRegistry registry) : IApiAlgorithmService
	{
		public IReadOnlyList<AlgorithmInfo> GetAll() => registry.AllInfos;
	}
}
