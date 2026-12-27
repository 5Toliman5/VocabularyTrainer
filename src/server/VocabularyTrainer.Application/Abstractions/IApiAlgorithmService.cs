using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Abstractions
{
	public interface IApiAlgorithmService
	{
		IReadOnlyList<AlgorithmInfo> GetAll();
	}
}
