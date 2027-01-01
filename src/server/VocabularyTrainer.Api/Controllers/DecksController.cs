using Common;
using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Api.Contract.Decks;
using VocabularyTrainer.Api.Infrastructure;
using DomainAddDictRequest = VocabularyTrainer.Domain.Models.AddDeckRequest;
using DomainUpdateDictRequest = VocabularyTrainer.Domain.Models.UpdateDeckRequest;

namespace VocabularyTrainer.Api.Controllers
{
	[Route("api/v1/decks")]
	[Route("api/decks")]
	public class DecksController(IApiDeckService service) : BaseApiController
	{
		[HttpGet]
		public async Task<IEnumerable<DeckResponse>> GetAll()
		{
			var decks = await service.GetAllAsync(CurrentUserId);
			return decks.Select(ApiMappings.ToResponse);
		}

		[HttpGet("{deckId:int}")]
		[ProducesResponseType(200, Type = typeof(DeckResponse))]
		public async Task<IActionResult> GetById(int deckId)
		{
			var deck = await service.GetByIdAsync(deckId, CurrentUserId);

			return deck is null
				? Missing(ErrorCodes.Deck.NotFound)
				: Ok(deck.ToResponse());
		}

		[HttpPost]
		[ProducesResponseType(201, Type = typeof(DeckResponse))]
		public async Task<IActionResult> Add([FromBody] AddDeckRequest request)
		{
			var domainRequest = new DomainAddDictRequest(CurrentUserId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);
			var result = await service.AddAsync(domainRequest);

			if (!result.Successful) return ResolveFailure(result);

			var response = result.Value.ToResponse();
			return CreatedAtAction(nameof(GetById), new { deckId = response.Id }, response);
		}

		[HttpPut("{deckId:int}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Update(int deckId, [FromBody] UpdateDeckRequest request)
		{
			var domainRequest = new DomainUpdateDictRequest(
				deckId, CurrentUserId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);

			var result = await service.UpdateAsync(domainRequest);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}

		[HttpDelete("{deckId:int}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Delete(int deckId)
		{
			var result = await service.DeleteAsync(deckId, CurrentUserId);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}
	}
}
