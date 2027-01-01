using Common.Wrappers;
using System.Net;
using System.Net.Http.Json;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using CDeckResponse = VocabularyTrainer.Api.Contract.Decks.DeckResponse;
using CAddDeckRequest = VocabularyTrainer.Api.Contract.Decks.AddDeckRequest;
using CUpdateDeckRequest = VocabularyTrainer.Api.Contract.Decks.UpdateDeckRequest;

namespace VocabularyTrainer.ApiClient.Clients
{
	internal class HttpDecksClient(HttpClient httpClient) : IDecksClient
	{
		public async Task<List<DeckDto>> GetAllAsync()
		{
			var response = await httpClient.GetFromJsonAsync<List<CDeckResponse>>("api/v1/decks");
			return response.Select(ClientMapping.ToDeck).ToList();
		}

		public async Task<DeckDto?> GetByIdAsync(int deckId)
		{
			using var response = await httpClient.GetAsync($"api/v1/decks/{deckId}");

			if (response.StatusCode == HttpStatusCode.NotFound)
			{
				return null;
			}

			response.EnsureSuccessStatusCode();

			var dto = await response.Content.ReadFromJsonAsync<CDeckResponse>();

			return dto is null
				? null
				: ClientMapping.ToDeck(dto);
		}

		public async Task<Result<DeckDto>> AddAsync(AddDeckRequest request)
		{
			var body = new CAddDeckRequest(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);

			using var response = await httpClient.PostAsJsonAsync("api/v1/decks", body);
			var failure = await ApiFailures.ToFailureAsync(response);

			if (failure is not null) return Result<DeckDto>.Failure(failure);

			var created = await response.Content.ReadFromJsonAsync<CDeckResponse>();

			return Result<DeckDto>.Success(ClientMapping.ToDeck(created!));
		}

		public async Task<Result> UpdateAsync(UpdateDeckRequest request)
		{
			var body = new CUpdateDeckRequest(request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);
			using var response = await httpClient.PutAsJsonAsync($"api/v1/decks/{request.DeckId}", body);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> DeleteAsync(int deckId)
		{
			using var response = await httpClient.DeleteAsync($"api/v1/decks/{deckId}");

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}
	}
}
