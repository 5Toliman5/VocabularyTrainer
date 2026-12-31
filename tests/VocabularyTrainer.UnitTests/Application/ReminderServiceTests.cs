using Common;
using NSubstitute;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.Application;

public class ReminderServiceTests
{
	private static readonly DateTime Now = new(2026, 3, 4, 19, 0, 0, DateTimeKind.Utc);

	private readonly IDictionaryRepository _dictionaries = Substitute.For<IDictionaryRepository>();
	private readonly ITrainingAlgorithmRegistry _registry = Substitute.For<ITrainingAlgorithmRegistry>();
	private readonly IScheduledTrainingAlgorithm _scheduled = Substitute.For<IScheduledTrainingAlgorithm>();

	private ReminderService Service => new(Substitute.For<IReminderSettingsRepository>(), _dictionaries, _registry);

	[Theory]
	[InlineData(0)]
	[InlineData(ValidationLimits.MaxForecastMoments + 1)]
	public async Task Forecast_RefusesNoOrTooManyMoments(int count)
	{
		var result = await Service.ForecastAsync(1, Enumerable.Repeat(Now, count).ToList(), []);

		Assert.Equal(ErrorCodes.Reminders.InvalidForecast, result.ErrorCode);
	}

	[Fact]
	public async Task Forecast_RefusesAnUnknownTarget()
	{
		var result = await Service.ForecastAsync(1, [Now], [(TargetKind)99]);

		Assert.Equal(ErrorCodes.Reminders.InvalidForecast, result.ErrorCode);
	}

	[Fact]
	public async Task Forecast_AddsUpTheAskedTargetsUpToEachMoment()
	{
		_dictionaries.GetAllAsync(1).Returns([new DictionaryDto(5, "Deck", "de", "Scheduled")]);
		_registry.IsKnown("Scheduled").Returns(true);
		_registry.GetByCode("Scheduled").Returns(_scheduled);
		_scheduled.GetDueDatesAsync(1, 5, Now.AddDays(1), TargetKind.Recognition).Returns([Now.AddHours(-1), Now.AddHours(2)]);
		_scheduled.GetDueDatesAsync(1, 5, Now.AddDays(1), TargetKind.Listening).Returns([Now]);

		var result = await Service.ForecastAsync(1, [Now, Now.AddDays(1)], [TargetKind.Recognition, TargetKind.Listening, TargetKind.Listening]);

		Assert.Equal([2, 3], result.Value.Select(item => item.Due));
	}
}
