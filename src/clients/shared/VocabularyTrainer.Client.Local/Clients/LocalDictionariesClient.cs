using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using Server = VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Client.Local.Clients
{
	internal sealed class LocalDictionariesClient(LocalSession session) : IDictionariesClient
	{
		public Task<List<DictionaryDto>> GetAllAsync() =>
			session.RunAsync<IApiDictionaryService, List<DictionaryDto>>(async (service, userId) =>
				(await service.GetAllAsync(userId)).Select(ClientMapping.ToDictionary).ToList());

		public Task<DictionaryDto?> GetByIdAsync(int dictionaryId) =>
			session.RunAsync<IApiDictionaryService, DictionaryDto?>(async (service, userId) =>
				await service.GetByIdAsync(dictionaryId, userId) is { } found ? ClientMapping.ToDictionary(found) : null);

		public Task<Result<DictionaryDto>> AddAsync(AddDictionaryRequest request) =>
			session.RunAsync<IApiDictionaryService, Result<DictionaryDto>>(async (service, userId) =>
			{
				var result = await service.AddAsync(new Server.AddDictionaryRequest(
					userId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode));

				return result.Successful
					? Result<DictionaryDto>.Success(ClientMapping.ToDictionary(result.Value))
					: Result<DictionaryDto>.Failure(result).Coded();
			});

		public Task<Result> UpdateAsync(UpdateDictionaryRequest request) =>
			session.RunAsync<IApiDictionaryService, Result>(async (service, userId) =>
				(await service.UpdateAsync(new Server.UpdateDictionaryRequest(
					request.DictionaryId, userId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode))).Coded());

		public Task<Result> DeleteAsync(int dictionaryId) =>
			session.RunAsync<IApiDictionaryService, Result>(async (service, userId) =>
				(await service.DeleteAsync(dictionaryId, userId)).Coded());
	}
}
