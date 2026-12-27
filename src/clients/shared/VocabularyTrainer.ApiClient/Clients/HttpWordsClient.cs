using CUpdateWordRequest = VocabularyTrainer.Api.Contract.Words.UpdateWordRequest;
using System.Globalization;
using System.Net;
using Common.Wrappers;
using System.Net.Http.Json;
using System.Text;
using AddWordResponse = VocabularyTrainer.Api.Contract.Words.AddWordResponse;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using CWordResponse = VocabularyTrainer.Api.Contract.Words.WordResponse;
using WordPageResponse = VocabularyTrainer.Api.Contract.Words.WordPageResponse;
using CAddWordRequest = VocabularyTrainer.Api.Contract.Words.AddWordRequest;

namespace VocabularyTrainer.ApiClient.Clients
{
	internal class HttpWordsClient(HttpClient httpClient) : IWordsClient
	{
		public async Task<List<WordDto>> GetAllAsync(int? dictionaryId = null)
		{
			var url = "api/v1/words";

			if (dictionaryId.HasValue)
			{
				url += $"?dictionaryId={dictionaryId}";
			}

			var response = await httpClient.GetFromJsonAsync<List<CWordResponse>>(url);
			return response.Select(ClientMapping.ToWord).ToList();
		}

		public async Task<WordDto?> GetByIdAsync(int wordId)
		{
			using var response = await httpClient.GetAsync($"api/v1/words/{wordId}");

			if (response.StatusCode == HttpStatusCode.NotFound) return null;

			response.EnsureSuccessStatusCode();

			var word = await response.Content.ReadFromJsonAsync<CWordResponse>();

			return ClientMapping.ToWord(word!);
		}

		public async Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request)
		{
			var url = BuildPagedUrl(request);
			var response = await httpClient.GetFromJsonAsync<WordPageResponse>(url);

			if (response is null)
			{
				return new PagedResult<WordDto>([], 0, request.Page, request.PageSize);
			}

			var items = response.Items.Select(ClientMapping.ToWord).ToList();
			return new PagedResult<WordDto>(items, response.TotalCount, response.Page, response.PageSize);
		}

		public async Task<Result<int>> AddAsync(AddWordRequest request)
		{
			var translations = request.Translations.Select(ClientMapping.ToContract).ToList();
			var body = new CAddWordRequest(request.DictionaryId, request.Value, translations);

			using var response = await httpClient.PostAsJsonAsync("api/v1/words", body);
			var failure = await ApiFailures.ToFailureAsync(response);

			if (failure is not null) return Result<int>.Failure(failure);

			var created = await response.Content.ReadFromJsonAsync<AddWordResponse>();

			return Result<int>.Success(created!.Id);
		}

		public async Task<Result> UpdateAsync(UpdateWordRequest request)
		{
			var entries = request.Translations.Select(ClientMapping.ToContract).ToList();
			var body = new CUpdateWordRequest(request.Value, entries, request.ExpectedDateModified);

			using var response = await httpClient.PutAsJsonAsync($"api/v1/words/{request.WordId}", body);

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		public async Task<Result> DeleteAsync(int wordId)
		{
			using var response = await httpClient.DeleteAsync($"api/v1/words/{wordId}");

			return await ApiFailures.ToFailureAsync(response) ?? Result.Success();
		}

		// The server compares against UTC, and an unescaped offset's "+" would arrive as a space.
		private static string ToQueryDate(DateTime value)
		{
			var utc = value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

			return Uri.EscapeDataString(utc);
		}

		private static string BuildPagedUrl(GetWordsPagedRequest request)
		{
			var sb = new StringBuilder($"api/v1/words/paged?page={request.Page}&pageSize={request.PageSize}");

			if (request.DictionaryId.HasValue)
			{
				sb.Append($"&dictionaryId={request.DictionaryId}");
			}

			if (request.Language != null)
			{
				sb.Append($"&language={Uri.EscapeDataString(request.Language)}");
			}

			if (request.Search != null)
			{
				sb.Append($"&search={Uri.EscapeDataString(request.Search)}");
			}

			if (request.DateFrom.HasValue)
			{
				sb.Append($"&dateFrom={ToQueryDate(request.DateFrom.Value)}");
			}

			if (request.DateTo.HasValue)
			{
				sb.Append($"&dateTo={ToQueryDate(request.DateTo.Value)}");
			}

			sb.Append($"&sortBy={request.SortBy}&sortDesc={request.SortDesc}");
			return sb.ToString();
		}
	}
}
