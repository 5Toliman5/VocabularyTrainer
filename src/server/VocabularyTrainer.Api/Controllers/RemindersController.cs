using Microsoft.AspNetCore.Mvc;
using VocabularyTrainer.Api.Contract.Reminders;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Domain.Models;
using TargetKind = VocabularyTrainer.Api.Contract.Words.TargetKind;
using DomainTargetKind = VocabularyTrainer.Domain.Models.TargetKind;

namespace VocabularyTrainer.Api.Controllers
{
	[Route("api/v1")]
	[Route("api")]
	public class RemindersController(IApiReminderService service) : BaseApiController
	{
		[HttpGet("me/reminders")]
		[ProducesResponseType(200, Type = typeof(ReminderSettingsContract))]
		public async Task<IActionResult> Get()
		{
			var settings = await service.GetSettingsAsync(CurrentUserId);

			return Ok(new ReminderSettingsContract(settings.Enabled, settings.Time, settings.Days));
		}

		[HttpPut("me/reminders")]
		[ProducesResponseType(204)]
		public async Task<IActionResult> Save([FromBody] ReminderSettingsContract request)
		{
			var result = await service.SaveSettingsAsync(CurrentUserId, new ReminderSettings(request.Enabled, request.Time, request.Days));

			if (!result.Successful) return ResolveFailure(result);

			return NoContent();
		}

		/// <summary>How many learned cards will be waiting at each moment. Without a target, the written word.</summary>
		[HttpGet("training/due-forecast")]
		[ProducesResponseType(200, Type = typeof(IEnumerable<DueForecastResponse>))]
		public async Task<IActionResult> Forecast([FromQuery] DateTimeOffset[] at, [FromQuery] TargetKind[] target)
		{
			var result = await service.ForecastAsync(
				CurrentUserId,
				at.Select(moment => moment.UtcDateTime).ToList(),
				target.Select(kind => (DomainTargetKind)kind).ToList());

			if (!result.Successful) return ResolveFailure(result);

			return Ok(result.Value.Select(forecast => new DueForecastResponse(forecast.At, forecast.Due)));
		}
	}
}
