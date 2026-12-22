using Common.Wrappers;
using System.Net.Http.Json;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using CWordResponse = VocabularyTrainer.Api.Contract.Words.WordResponse;
using CReviewWordRequest = VocabularyTrainer.Api.Contract.Words.ReviewWordRequest;
using CReviewGrade = VocabularyTrainer.Api.Contract.Words.ReviewGrade;

namespace VocabularyTrainer.ApiClient.Clients
{
	internal class HttpTrainingClient(HttpClient httpClient) : ITrainingClient
	{
		public async Task<List<WordDto>> GetCandidatesAsync(DictionaryScope scope, int limit)
		{
			var url = $"api/v1/training/candidates?scope={scope}&limit={limit}";
			var response = await httpClient.GetFromJsonAsync<List<CWordResponse>>(url) ?? [];
			return response.Select(ClientMapping.ToWord).ToList();
		}

		public async Task<Result> ApplyReviewAsync(ReviewWordRequest request)
		{
			var contractGrade = (CReviewGrade)request.Grade;
			var contractReq = new CReviewWordRequest(request.DictionaryId, contractGrade, request.ReviewId);

			using var response = await httpClient.PostAsJsonAsync($"api/v1/training/review/{request.WordId}", contractReq);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<IReadOnlyList<ReviewGrade>> GetSupportedGradesAsync(int dictionaryId)
		{
			var url = $"api/v1/training/supported-grades?dictionaryId={dictionaryId}";
			var response = await httpClient.GetFromJsonAsync<List<CReviewGrade>>(url) ?? [];
			return response.Select(g => (ReviewGrade)g).ToList();
		}
	}
}
