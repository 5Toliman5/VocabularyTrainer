using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop.Session;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>
/// The path of specs/desktop-api-session.md against a running API, skipped unless VT_LIVE_API, VT_LIVE_LOGIN and
/// VT_LIVE_PASSWORD are set. It makes a deck of its own and deletes it; the saved session of the application is not used.
/// </summary>
public sealed class LiveApiTests
{
	[Theory]
	[InlineData(AlgorithmCodes.WeightBased)]
	[InlineData(AlgorithmCodes.Fsrs)]
	[InlineData(AlgorithmCodes.Leitner)]
	public async Task CardsAndProgress_SurviveARestart(string algorithm)
	{
		var address = Environment.GetEnvironmentVariable("VT_LIVE_API");
		var login = Environment.GetEnvironmentVariable("VT_LIVE_LOGIN");
		var password = Environment.GetEnvironmentVariable("VT_LIVE_PASSWORD");
		Assert.SkipWhen(address is null || login is null || password is null, "No live API is configured.");

		var server = ClientConfig.ApiAddress(["--api", address!], "")!;
		var saved = new MemoryTokenStore();
		var name = $"vt-smoke-{Guid.NewGuid():N}"[..24];
		int? deck = null;

		ServiceProvider Start() => AppServices.BuildForServer(server, new UiSettings(null), services => services.AddScoped<ITokenStore>(_ => saved));

		using var first = Start();
		using var session = first.CreateScope();
		var account = session.ServiceProvider.GetRequiredService<IAccountClient>();
		var signedIn = await account.LoginAsync(login!, password!);
		Assert.True(signedIn.Successful, signedIn.ErrorMessage);

		try
		{
			var decks = session.ServiceProvider.GetRequiredService<IDictionariesClient>();
			var words = session.ServiceProvider.GetRequiredService<IWordsClient>();
			var created = await decks.AddAsync(new AddDictionaryRequest(name, "en", algorithm));
			Assert.True(created.Successful, created.ErrorMessage);
			deck = created.Value.Id;

			var added = await words.AddAsync(new AddWordRequest("smoke", [new WordTranslationDto("проверка")], deck.Value));
			Assert.True(added.Successful, added.ErrorMessage);

			var found = await words.GetPagedAsync(new GetWordsPagedRequest { Search = "smok", DictionaryId = deck, DateFrom = DateTime.Today, DateTo = DateTime.Today.AddDays(1).AddTicks(-1) });
			Assert.Equal(added.Value, Assert.Single(found.Items).Id);

			var word = (await words.GetByIdAsync(added.Value))!;
			var edited = await words.UpdateAsync(new UpdateWordRequest(word.Id, "smoke test", word.Translations, word.DateModified));
			Assert.True(edited.Successful, edited.ErrorMessage);
			var stale = await words.UpdateAsync(new UpdateWordRequest(word.Id, "stale", word.Translations, word.DateModified));
			Assert.False(stale.Successful);

			var trainer = session.ServiceProvider.GetRequiredService<IWordTrainerService>();
			trainer.SetScope(DictionaryScope.Single(deck.Value));
			Assert.Equal(added.Value, (await trainer.GetNewWordAsync())!.Id);
			Assert.True((await trainer.ReviewCurrentWordAsync(ReviewGrade.Good)).Successful);
			Assert.True((await trainer.UndoReviewAsync()).Successful);
			Assert.Equal(0, (await trainer.GetStatusAsync()).ReviewedToday);
			Assert.True((await trainer.ReviewCurrentWordAsync(ReviewGrade.Good)).Successful);

			using var second = Start();
			using var restarted = second.CreateScope();
			Assert.True(await restarted.ServiceProvider.GetRequiredService<IAccountClient>().TryRestoreSessionAsync());
			var kept = await restarted.ServiceProvider.GetRequiredService<IWordsClient>().GetByIdAsync(added.Value);
			Assert.Equal("smoke test", kept!.Value);
			var training = restarted.ServiceProvider.GetRequiredService<ITrainingClient>();
			Assert.Equal(1, (await training.GetStatusAsync(DictionaryScope.Single(deck.Value))).ReviewedToday);
		}
		finally
		{
			// The restart rotated the token, so cleaning up signs in afresh.
			using var cleaner = Start();
			using var scope = cleaner.CreateScope();
			var again = scope.ServiceProvider.GetRequiredService<IAccountClient>();
			if (deck is { } id && (await again.LoginAsync(login!, password!)).Successful)
				Assert.True((await scope.ServiceProvider.GetRequiredService<IDictionariesClient>().DeleteAsync(id)).Successful);
			await again.LogoutAsync();
		}
	}

	/// <summary>Changes the reminder settings of the account and puts them back.</summary>
	[Fact]
	public async Task Reminders_AreSavedAndForecast()
	{
		var address = Environment.GetEnvironmentVariable("VT_LIVE_API");
		var login = Environment.GetEnvironmentVariable("VT_LIVE_LOGIN");
		var password = Environment.GetEnvironmentVariable("VT_LIVE_PASSWORD");
		Assert.SkipWhen(address is null || login is null || password is null, "No live API is configured.");

		var server = ClientConfig.ApiAddress(["--api", address!], "")!;
		using var services = AppServices.BuildForServer(server, new UiSettings(null), registrations => registrations.AddScoped<ITokenStore>(_ => new MemoryTokenStore()));
		using var session = services.CreateScope();
		var account = session.ServiceProvider.GetRequiredService<IAccountClient>();
		var signedIn = await account.LoginAsync(login!, password!);
		Assert.True(signedIn.Successful, signedIn.ErrorMessage);
		var reminders = session.ServiceProvider.GetRequiredService<IRemindersClient>();
		var before = await reminders.GetSettingsAsync();

		try
		{
			var saved = await reminders.SaveSettingsAsync(new ReminderSettings(true, new TimeOnly(8, 30), [DayOfWeek.Monday]));
			Assert.True(saved.Successful, saved.ErrorMessage);
			var read = await reminders.GetSettingsAsync();
			Assert.Equal((true, new TimeOnly(8, 30), DayOfWeek.Monday), (read.Enabled, read.Time, Assert.Single(read.Days)));

			var forecast = await reminders.GetForecastAsync([DateTime.UtcNow, DateTime.UtcNow.AddDays(30)]);
			Assert.Equal(2, forecast.Count);
			Assert.True(forecast[0].Due <= forecast[1].Due);
		}
		finally
		{
			Assert.True((await reminders.SaveSettingsAsync(before)).Successful);
			await account.LogoutAsync();
		}
	}
}
