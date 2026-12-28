using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using Server = VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Client.Local.Clients
{
	internal sealed class LocalWordsClient(LocalSession session) : IWordsClient
	{
		// The limits the API puts on a page request.
		private const int MaxPage = 10_000_000;
		private const int MaxPageSize = 200;

		public Task<List<WordDto>> GetAllAsync(int? dictionaryId = null) =>
			session.RunAsync<IApiWordService, List<WordDto>>(async (service, userId) =>
				(await service.GetAllAsync(userId, dictionaryId)).Select(ClientMapping.ToWord).ToList());

		public Task<WordDto?> GetByIdAsync(int wordId) =>
			session.RunAsync<IApiWordService, WordDto?>(async (service, userId) =>
				await service.GetByIdAsync(wordId, userId) is { } word ? ClientMapping.ToWord(word) : null);

		public Task<PagedResult<WordDto>> GetPagedAsync(GetWordsPagedRequest request)
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(request.Page, 1);
			ArgumentOutOfRangeException.ThrowIfGreaterThan(request.Page, MaxPage);
			ArgumentOutOfRangeException.ThrowIfLessThan(request.PageSize, 1);
			ArgumentOutOfRangeException.ThrowIfGreaterThan(request.PageSize, MaxPageSize);

			return session.RunAsync<IApiWordService, PagedResult<WordDto>>(async (service, userId) =>
			{
				var page = await service.GetPagedAsync(new Server.GetWordsPagedRequest
				{
					UserId = userId,
					Page = request.Page,
					PageSize = request.PageSize,
					DictionaryId = request.DictionaryId,
					Language = request.Language,
					Search = request.Search,
					DateFrom = request.DateFrom?.ToUniversalTime(),
					DateTo = request.DateTo?.ToUniversalTime(),
					SortBy = (Server.WordSortBy)request.SortBy,
					SortDesc = request.SortDesc,
				});

				var items = page.Items.Select(ClientMapping.ToListedWord).ToList();

				return new PagedResult<WordDto>(items, page.TotalCount, page.Page, page.PageSize);
			});
		}

		public Task<Result<int>> AddAsync(AddWordRequest request) =>
			session.RunAsync<IApiWordService, Result<int>>(async (service, userId) =>
				(await service.AddAsync(new Server.AddWordRequest(
					request.Value, ClientMapping.ToDomain(request.Translations), userId, request.DictionaryId))).Coded());

		public Task<Result> UpdateAsync(UpdateWordRequest request) =>
			session.RunAsync<IApiWordService, Result>(async (service, userId) =>
				(await service.UpdateAsync(new Server.UpdateWordRequest(
					request.WordId, userId, request.Value, ClientMapping.ToDomain(request.Translations), request.ExpectedDateModified))).Coded());

		public Task<Result> DeleteAsync(int wordId) =>
			session.RunAsync<IApiWordService, Result>(async (service, userId) =>
				(await service.DeleteAsync(wordId, userId)).Coded());
	}
}
