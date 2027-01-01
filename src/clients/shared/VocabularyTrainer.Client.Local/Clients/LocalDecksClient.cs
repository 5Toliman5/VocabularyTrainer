using Common.Wrappers;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using Server = VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Client.Local.Clients
{
	internal sealed class LocalDecksClient(LocalSession session) : IDecksClient
	{
		public Task<List<DeckDto>> GetAllAsync() =>
			session.RunAsync<IApiDeckService, List<DeckDto>>(async (service, userId) =>
				(await service.GetAllAsync(userId)).Select(ClientMapping.ToDeck).ToList());

		public Task<DeckDto?> GetByIdAsync(int deckId) =>
			session.RunAsync<IApiDeckService, DeckDto?>(async (service, userId) =>
				await service.GetByIdAsync(deckId, userId) is { } found ? ClientMapping.ToDeck(found) : null);

		public Task<Result<DeckDto>> AddAsync(AddDeckRequest request) =>
			session.RunAsync<IApiDeckService, Result<DeckDto>>(async (service, userId) =>
			{
				var result = await service.AddAsync(new Server.AddDeckRequest(
					userId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode));

				return result.Successful
					? Result<DeckDto>.Success(ClientMapping.ToDeck(result.Value))
					: Result<DeckDto>.Failure(result).Coded();
			});

		public Task<Result> UpdateAsync(UpdateDeckRequest request) =>
			session.RunAsync<IApiDeckService, Result>(async (service, userId) =>
				(await service.UpdateAsync(new Server.UpdateDeckRequest(
					request.DeckId, userId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode))).Coded());

		public Task<Result> DeleteAsync(int deckId) =>
			session.RunAsync<IApiDeckService, Result>(async (service, userId) =>
				(await service.DeleteAsync(deckId, userId)).Coded());
	}
}
