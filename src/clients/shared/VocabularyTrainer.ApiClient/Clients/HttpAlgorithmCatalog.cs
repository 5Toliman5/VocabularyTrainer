using System.Net.Http.Json;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using CAlgorithmInfoResponse = VocabularyTrainer.Api.Contract.Algorithms.AlgorithmInfoResponse;

namespace VocabularyTrainer.ApiClient.Clients
{
	internal class HttpAlgorithmCatalog(HttpClient httpClient) : IAlgorithmCatalog
	{
		public async Task<IReadOnlyList<AlgorithmInfo>> GetAllAsync()
		{
			var response = await httpClient.GetFromJsonAsync<List<CAlgorithmInfoResponse>>("api/v1/algorithms") ?? [];
			return response.Select(ClientMapping.ToAlgorithm).ToList();
		}
	}
}
