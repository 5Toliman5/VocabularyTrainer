using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Client.Local.Clients
{
	internal sealed class LocalAlgorithmCatalog(LocalSession session) : IAlgorithmCatalog
	{
		public Task<IReadOnlyList<AlgorithmInfo>> GetAllAsync() =>
			session.RunAsync<IApiAlgorithmService, IReadOnlyList<AlgorithmInfo>>((service, _) =>
				Task.FromResult<IReadOnlyList<AlgorithmInfo>>(service.GetAll().Select(ClientMapping.ToAlgorithm).ToList()));
	}
}
