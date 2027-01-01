using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Api.Contract.Translations;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Domain.Services;
using Microsoft.AspNetCore.RateLimiting;
using VocabularyTrainer.Api.Infrastructure.Auth;

namespace VocabularyTrainer.Api.Controllers;

[Route("api/v1/translation-suggestions")]
[Route("api/translation-suggestions")]
public sealed class TranslationSuggestionsController(ITranslationSuggestions suggestions, IConfiguration configuration) : BaseApiController
{
	/// <summary>Switches the lookup off for every client; on when the setting is absent.</summary>
	public const string EnabledSetting = "TranslationSuggestions:Enabled";

	[HttpPost]
	[EnableRateLimiting(AuthServiceCollectionExtensions.TranslationRateLimitPolicy)]
	[ProducesResponseType(typeof(IReadOnlyList<TranslationSuggestionResponse>), 200)]
	public async Task<IActionResult> Find([FromBody] TranslationLookupRequest request, CancellationToken cancellationToken)
	{
		if (request is null || string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 200
			|| string.IsNullOrWhiteSpace(request.SourceLanguage) || string.IsNullOrWhiteSpace(request.TargetLanguage)
			|| request.SourceLanguage.Length > 10 || request.TargetLanguage.Length > 10)
			return BadRequest();

		if (!configuration.GetValue(EnabledSetting, true))
			return StatusCode(StatusCodes.Status503ServiceUnavailable);

		try
		{
			var found = await suggestions.FindAsync(request.Text, request.SourceLanguage, request.TargetLanguage, cancellationToken);
			if (!request.IncludeApproximate)
				found = found.Where(item => !item.IsApproximate).ToArray();

			return Ok(found.Select(item => new TranslationSuggestionResponse(item.Text, item.Meaning, item.SourceUrl, item.IsApproximate)));
		}
		catch (HttpRequestException)
		{
			return StatusCode(StatusCodes.Status503ServiceUnavailable);
		}
		catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return StatusCode(StatusCodes.Status503ServiceUnavailable);
		}
	}
}


