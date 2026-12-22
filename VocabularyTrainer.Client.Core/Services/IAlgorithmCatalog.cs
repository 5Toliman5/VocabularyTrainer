using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public interface IAlgorithmCatalog
	{
		Task<IReadOnlyList<AlgorithmInfo>> GetAllAsync();
	}
}
