using Common.Wrappers;
using System.Net;
using System.Net.Http.Json;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using CDictionaryResponse = VocabularyTrainer.Api.Contract.Dictionaries.DictionaryResponse;
using CAddDictionaryRequest = VocabularyTrainer.Api.Contract.Dictionaries.AddDictionaryRequest;
using CUpdateDictionaryRequest = VocabularyTrainer.Api.Contract.Dictionaries.UpdateDictionaryRequest;

namespace VocabularyTrainer.ApiClient.Clients
{
	internal class HttpDictionariesClient(HttpClient httpClient) : IDictionariesClient
	{
		public async Task<List<DictionaryDto>> GetAllAsync()
		{
			var response = await httpClient.GetFromJsonAsync<List<CDictionaryResponse>>("api/v1/dictionaries");
			return response.Select(ClientMapping.ToDictionary).ToList();
		}

		public async Task<DictionaryDto?> GetByIdAsync(int dictionaryId)
		{
			using var response = await httpClient.GetAsync($"api/v1/dictionaries/{dictionaryId}");

			if (response.StatusCode == HttpStatusCode.NotFound)
			{
				return null;
			}

			response.EnsureSuccessStatusCode();

			var dto = await response.Content.ReadFromJsonAsync<CDictionaryResponse>();

			return dto is null
				? null
				: ClientMapping.ToDictionary(dto);
		}

		public async Task<Result<DictionaryDto>> AddAsync(AddDictionaryRequest request)
		{
			var body = new CAddDictionaryRequest(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);

			using var response = await httpClient.PostAsJsonAsync("api/v1/dictionaries", body);
			var failure = await ApiFailures.ToFailureAsync(response);

			if (failure is not null) return Result<DictionaryDto>.Failure(failure);

			var created = await response.Content.ReadFromJsonAsync<CDictionaryResponse>();

			return Result<DictionaryDto>.Success(ClientMapping.ToDictionary(created!));
		}

		public async Task<Result> UpdateAsync(UpdateDictionaryRequest request)
		{
			var body = new CUpdateDictionaryRequest(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);
			using var response = await httpClient.PutAsJsonAsync($"api/v1/dictionaries/{request.DictionaryId}", body);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> DeleteAsync(int dictionaryId)
		{
			using var response = await httpClient.DeleteAsync($"api/v1/dictionaries/{dictionaryId}");

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}
	}
}
