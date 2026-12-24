using Common;
using UpdateWordRequest = VocabularyTrainer.Api.Contract.Words.UpdateWordRequest;
using DomainUpdateWordRequest = VocabularyTrainer.Domain.Models.UpdateWordRequest;
using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Api.Infrastructure;
using AddWordResponse = VocabularyTrainer.Api.Contract.Words.AddWordResponse;
using AddWordRequest = VocabularyTrainer.Api.Contract.Words.AddWordRequest;
using WordResponse = VocabularyTrainer.Api.Contract.Words.WordResponse;
using WordPageResponse = VocabularyTrainer.Api.Contract.Words.WordPageResponse;
using GetWordsPagedReq = VocabularyTrainer.Api.Contract.Words.GetWordsPagedRequest;
using DomainAddWordRequest = VocabularyTrainer.Domain.Models.AddWordRequest;
using VocabularyTrainer.Application.Abstractions;

namespace VocabularyTrainer.Api.Controllers
{
	[Route("api/v1/words")]
	[Route("api/words")]
	public class WordsController(IApiWordService service) : BaseApiController
	{
		[HttpGet]
		public async Task<IEnumerable<WordResponse>> GetAll([FromQuery] int? dictionaryId = null)
		{
			var words = await service.GetAllAsync(CurrentUserId, dictionaryId);
			return words.Select(ApiMappings.ToResponse);
		}

		[HttpGet("paged")]
		public async Task<WordPageResponse> GetPaged([FromQuery] GetWordsPagedReq request)
		{
			var domainRequest = request.ToDomain(CurrentUserId);
			var result = await service.GetPagedAsync(domainRequest);
			var items = result.Items.Select(ApiMappings.ToPageItem).ToList();

			return new WordPageResponse(
				items,
				result.TotalCount,
				result.Page,
				result.PageSize,
				result.TotalPages,
				result.HasPreviousPage,
				result.HasNextPage
			);
		}

		[HttpGet("{wordId:int}")]
		[ProducesResponseType(200, Type = typeof(WordResponse))]
		public async Task<IActionResult> GetById(int wordId)
		{
			var match = await service.GetByIdAsync(wordId, CurrentUserId);
			return match is null
				? Missing(ErrorCodes.Word.NotFound)
				: Ok(match.ToResponse());
		}

		[HttpPost]
		[ProducesResponseType(201, Type = typeof(AddWordResponse))]
		public async Task<IActionResult> Add([FromBody] AddWordRequest request)
		{
			var domainRequest = new DomainAddWordRequest(
				request.Value,
				request.Translations?.Select(ApiMappings.ToDomain).ToList(),
				CurrentUserId,
				request.DictionaryId
			);

			var result = await service.AddAsync(domainRequest);

			if (!result.Successful) return ResolveFailure(result);

			return CreatedAtAction(nameof(GetById), new { wordId = result.Value }, new AddWordResponse(result.Value));
		}

		/// <summary>Replace the word and its entries in place. Pass dateModified from the last read as expectedDateModified. A concurrent edit returns 409.</summary>
		[HttpPut("{wordId:int}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Update(int wordId, [FromBody] UpdateWordRequest request)
		{
			var update = new DomainUpdateWordRequest(
				wordId,
				CurrentUserId,
				request.Value,
				request.Translations?.Select(ApiMappings.ToDomain).ToList(),
				request.ExpectedDateModified
			);

			var result = await service.UpdateAsync(update);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}

		[HttpDelete("{wordId:int}")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Delete(int wordId)
		{
			var result = await service.DeleteAsync(wordId, CurrentUserId);

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}
	}
}
