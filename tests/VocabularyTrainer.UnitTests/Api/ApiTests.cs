using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Api;
using VocabularyTrainer.Api.Infrastructure;
using VocabularyTrainer.Api.Infrastructure.Auth;
using VocabularyTrainer.Api.Middleware;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Services;
using Wire = VocabularyTrainer.Api.Contract.Words;

namespace VocabularyTrainer.UnitTests.ApiTests;

public class ApiMappingsTests
{
	private static readonly DateTime Moment = new(2026, 1, 1);

	[Fact]
	public void Word_ToResponseAndPageItem()
	{
		var word = new WordDto
		{
			Id = 1,
			DictionaryId = 2,
			DictionaryName = "Deck",
			Value = "Haus",
			LanguageCode = "de",
			Translations = [new("hint", TranslationKind.Mnemonic), new("дом")],
			DateAdded = Moment,
			DateModified = Moment.AddDays(1),
			AlgorithmCode = "Fsrs",
			SupportedGrades = [ReviewGrade.Easy],
		};

		var response = word.ToResponse();
		var item = ApiMappings.ToPageItem(word);

		Assert.Equal((1, 2, "Deck", "Haus", "de", "Fsrs"), (response.Id, response.DictionaryId, response.DictionaryName, response.Value, response.LanguageCode, response.AlgorithmCode));
		Assert.Equal(Wire.TranslationKind.Mnemonic, response.Translations[0].Kind);
		Assert.Equal([Wire.ReviewGrade.Easy], response.SupportedGrades!);
		Assert.Equal(("дом", Moment, Moment.AddDays(1)), (item.PrimaryTranslation, item.DateAdded, item.DateModified));
		Assert.Null(new WordDto().ToResponse().SupportedGrades);
	}

	[Fact]
	public void PagedRequest_ToDomainTakesTheUserFromTheCaller()
	{
		var query = new Wire.GetWordsPagedRequest
		{
			Page = 2, PageSize = 30, DictionaryId = 4, Language = "de", Search = "x",
			DateFrom = Moment, DateTo = Moment.AddDays(1), SortBy = Wire.WordSortBy.Language, SortDesc = false,
		};

		Assert.Equal(
			new GetWordsPagedRequest
			{
				UserId = 9, Page = 2, PageSize = 30, DictionaryId = 4, Language = "de", Search = "x",
				DateFrom = Moment, DateTo = Moment.AddDays(1), SortBy = WordSortBy.Language, SortDesc = false,
			},
			query.ToDomain(9));
	}

	[Fact]
	public void SmallMappings()
	{
		var tokens = new AuthTokens("a", Moment, "r", Moment.AddDays(1), new UserModel(1, "Ann"));
		var identity = new UserIdentityDto(1, "email", "a@b.com", Moment, Moment);
		var deck = new DictionaryDto(1, "Deck", "de", "Fsrs", 3, 5);
		var algorithm = new AlgorithmInfo("c", "n", "d", AlgorithmCost.Premium, [ReviewGrade.Hard]);

		Assert.Equal("Ann", tokens.ToResponse().User.DisplayName);
		Assert.Equal("a@b.com", identity.ToResponse().ProviderKey);
		Assert.Equal((3, 5), (deck.ToResponse().WordCount, deck.ToResponse().ColorRgb!.Value));
		Assert.Equal(Wire.ReviewGrade.Hard, algorithm.ToResponse().SupportedGrades[0]);
		Assert.Null(((VocabularyTrainer.Api.Contract.Auth.ClientInfoDto?)null).ToDomain());
		Assert.Equal(new ClientInfo("t", "d"), new VocabularyTrainer.Api.Contract.Auth.ClientInfoDto("t", "d").ToDomain());
		Assert.Null(((Wire.WordTranslationDto?)null).ToDomain());
		Assert.Equal(new WordTranslationDto("t", TranslationKind.Explanation), new Wire.WordTranslationDto("t", Wire.TranslationKind.Explanation).ToDomain());
	}

	[Theory]
	[InlineData(400, "request.invalid")]
	[InlineData(401, "auth.unauthorized")]
	[InlineData(403, "auth.forbidden")]
	[InlineData(404, "resource.not_found")]
	[InlineData(405, "request.method_not_allowed")]
	[InlineData(409, "resource.conflict")]
	[InlineData(415, "request.unsupported_media_type")]
	[InlineData(429, "request.rate_limited")]
	[InlineData(500, "server.error")]
	public void DefaultErrorCodes(int status, string code)
	{
		Assert.Equal(code, ApiErrors.DefaultCode(status));
	}
}

public class JwtTests
{
	private static readonly string Key = new('k', 32);

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("too-short")]
	public void SigningKey_MustBeLongEnough(string? key)
	{
		Assert.Throws<InvalidOperationException>(() => new JwtOptions { SigningKey = key! }.CreateSigningKey());
	}

	[Fact]
	public void AccessToken_CarriesUserAndSession()
	{
		var service = new JwtTokenService(Options.Create(new JwtOptions { SigningKey = Key, Issuer = "iss", Audience = "aud" }));

		var first = service.CreateAccessToken(new UserModel(5, "Ann"), 8);
		var second = service.CreateAccessToken(new UserModel(5, "Ann"), 8);
		var token = new JsonWebToken(first.Value);

		Assert.NotEqual(first.Value, second.Value);
		Assert.Equal(("5", "iss"), (token.Subject, token.Issuer));
		Assert.Equal("8", token.GetClaim("sid").Value);
		Assert.Equal("Ann", token.GetClaim(JwtRegisteredClaimNames.Name).Value);
		Assert.Equal("aud", Assert.Single(token.Audiences));
		Assert.InRange(first.ExpiresAt - DateTime.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
	}
}

public class MiddlewareAndHostedServiceTests
{
	private static DefaultHttpContext Context()
	{
		var context = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider() };
		context.Response.Body = new MemoryStream();
		return context;
	}

	[Fact]
	public async Task ExceptionHandler_HidesDetails()
	{
		var context = Context();
		var middleware = new GlobalExceptionHandlerMiddleware(
			_ => throw new InvalidOperationException("secret detail"), NullLogger<GlobalExceptionHandlerMiddleware>.Instance);

		await middleware.InvokeAsync(context);

		var body = Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
		Assert.Equal(500, context.Response.StatusCode);
		Assert.DoesNotContain("secret detail", body);
	}

	[Fact]
	public async Task ExceptionHandler_RethrowsOnceTheResponseStarted()
	{
		var response = Substitute.For<HttpResponse>();
		response.HasStarted.Returns(true);
		var context = Substitute.For<HttpContext>();
		context.Response.Returns(response);
		var middleware = new GlobalExceptionHandlerMiddleware(
			_ => throw new InvalidOperationException("late"), NullLogger<GlobalExceptionHandlerMiddleware>.Instance);

		await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Cleanup_PurgesAtStartupAndSurvivesFailures(bool fails)
	{
		var maintenance = Substitute.For<IAuthMaintenanceService>();
		var called = new TaskCompletionSource();
		if (fails) maintenance.PurgeExpiredAsync().Returns<AuthPurgeResult>(_ => { called.TrySetResult(); throw new IOException(); });
		else maintenance.PurgeExpiredAsync().Returns(_ => { called.TrySetResult(); return new AuthPurgeResult(1, 2); });
		using var provider = new ServiceCollection().AddScoped(_ => maintenance).BuildServiceProvider();
		var service = new AuthCleanupHostedService(
			provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<AuthCleanupHostedService>.Instance);

		await service.StartAsync(default);
		await called.Task.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.False(service.ExecuteTask!.IsFaulted);
		await service.StopAsync(default);
	}
}
