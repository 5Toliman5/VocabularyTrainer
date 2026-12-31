using System.Text.Json;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Application.Services.Algorithms;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApiTests;

// What a client in any language may rely on without knowing the server's internals.
public class ClientFacingRulesTests
{
	public static TheoryData<IWordTrainingAlgorithm> Algorithms => new()
	{
		new FsrsAlgorithm(Substitute.For<IWordFsrsParamsRepository>()),
		new LeitnerAlgorithm(Substitute.For<IWordLeitnerParamsRepository>()),
		new WeightBasedAlgorithm(Substitute.For<IWordWeightBasedParamsRepository>()),
	};

	[Theory]
	[MemberData(nameof(Algorithms))]
	public void Algorithm_DeclaresWhetherItSchedules(IWordTrainingAlgorithm algorithm)
	{
		Assert.Equal(algorithm is IScheduledTrainingAlgorithm, algorithm.Info.HasSchedule);
		Assert.All(algorithm.Info.RepeatGrades, grade => Assert.Contains(grade, algorithm.Info.SupportedGrades));
	}

	[Fact]
	public void OnlyAForgottenScheduledCardIsRepeated()
	{
		Assert.Equal([ReviewGrade.Again], new FsrsAlgorithm(Substitute.For<IWordFsrsParamsRepository>()).Info.RepeatGrades);
		Assert.Empty(new WeightBasedAlgorithm(Substitute.For<IWordWeightBasedParamsRepository>()).Info.RepeatGrades);
	}

	[Theory]
	[InlineData(DateTimeKind.Unspecified)]
	[InlineData(DateTimeKind.Utc)]
	public void Dates_AreMarkedAsUtc(DateTimeKind kind)
	{
		var options = new JsonSerializerOptions { Converters = { new UtcDateTimeConverter() } };
		var stored = DateTime.SpecifyKind(new DateTime(2026, 3, 4, 5, 6, 7).AddTicks(1234567), kind);

		var json = JsonSerializer.Serialize<DateTime?>(stored, options);

		Assert.Equal("\"2026-03-04T05:06:07.1234567Z\"", json);
		// The word's version must come back to the tick.
		Assert.Equal(stored.Ticks, JsonSerializer.Deserialize<DateTime>(json, options).Ticks);
	}

	[Theory]
	[InlineData(null, false)]
	[InlineData("https://app.example.com", true)]
	public void Browsers_AreAllowedOnlyFromListedOrigins(string? listed, bool allowed)
	{
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(listed is null ? [] : new Dictionary<string, string?> { ["Cors:AllowedOrigins:0"] = listed })
			.Build();
		var services = new ServiceCollection();

		services.AddBrowserClients(configuration);

		using var provider = services.BuildServiceProvider();
		var options = provider.GetRequiredService<IOptions<CorsOptions>>().Value;
		var policy = options.GetPolicy(options.DefaultPolicyName)!;

		Assert.Equal(allowed, policy.IsOriginAllowed("https://app.example.com"));
		Assert.False(policy.IsOriginAllowed("https://elsewhere.example.com"));
		Assert.False(policy.SupportsCredentials);
	}
}
