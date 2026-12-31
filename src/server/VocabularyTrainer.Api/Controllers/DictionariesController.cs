using Common;
using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Api.Contract.Dictionaries;
using VocabularyTrainer.Api.Infrastructure;
using DomainAddDictRequest = VocabularyTrainer.Domain.Models.AddDictionaryRequest;
using DomainUpdateDictRequest = VocabularyTrainer.Domain.Models.UpdateDictionaryRequest;

namespace VocabularyTrainer.Api.Controllers
{
	[Route("api/v1/dictionaries")]
	[Route("api/dictionaries")]
	public class DictionariesController(IApiDictionaryService service) : BaseApiController
	{
		[HttpGet]
		public async Task<IEnumerable<DictionaryResponse>> GetAll()
		{
			var dictionaries = await service.GetAllAsync(CurrentUserId);
			return dictionaries.Select(ApiMappings.ToResponse);
		}

		[HttpGet("{dictionaryId:int}")]
		[ProducesResponseType(200, Type = typeof(DictionaryResponse))]
		public async Task<IActionResult> GetById(int dictionaryId)
		{
			var dictionary = await service.GetByIdAsync(dictionaryId, CurrentUserId);

			return dictionary is null
				? Missing(ErrorCodes.Dictionary.NotFound)
				: Ok(dictionary.ToResponse());
		}

		[HttpPost]
		[ProducesResponseType(201, Type = typeof(DictionaryResponse))]
		public async Task<IActionResult> Add([FromBody] AddDictionaryRequest request)
		{
			var domainRequest = new DomainAddDictRequest(CurrentUserId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);
			var result = await service.AddAsync(domainRequest);

			if (!result.Successful) return ResolveFailure(result);

			var response = result.Value.ToResponse();
			return CreatedAtAction(nameof(GetById), new { dictionaryId = response.Id }, response);
		}

		[HttpPut("{dictionaryId:int}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Update(int dictionaryId, [FromBody] UpdateDictionaryRequest request)
		{
			var domainRequest = new DomainUpdateDictRequest(
				dictionaryId, CurrentUserId, request.Name, request.LanguageCode, request.AlgorithmCode, request.ColorRgb, request.NewWordsPerDay, request.CardBack, request.TranslationLanguageCode);

			var result = await service.UpdateAsync(domainRequest);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}

		[HttpDelete("{dictionaryId:int}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Delete(int dictionaryId)
		{
			var result = await service.DeleteAsync(dictionaryId, CurrentUserId);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}
	}
}
