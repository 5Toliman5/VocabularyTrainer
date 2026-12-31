using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	// The client needs a real socket, so the API is served by Kestrel here.
	public class ApiClientEndToEndTests(ApiFixture fixture) : IClassFixture<ApiFixture>
	{
		[Fact]
		public async Task ClientAndServer_AgreeOnTheWholeUserJourney()
		{
			await using var host = new ApiHost(fixture.ConnectionString, authRequestsPerMinute: 10_000);
			host.UseKestrel(0);
			host.StartServer();
			var address = host.ClientOptions.BaseAddress.ToString();

			var store = new MemoryStore();
			await using var services = BuildClient(address, store);
			await using var scope = services.CreateAsyncScope();
			var provider = scope.ServiceProvider;
			var account = provider.GetRequiredService<IAccountClient>();
			var settings = provider.GetRequiredService<IAccountSettingsClient>();
			var dictionaries = provider.GetRequiredService<IDictionariesClient>();
			var words = provider.GetRequiredService<IWordsClient>();
			var training = provider.GetRequiredService<ITrainingClient>();
			var algorithms = provider.GetRequiredService<IAlgorithmCatalog>();

			var email = DatabaseFixture.NewEmail();
			Assert.True((await account.SendRegistrationCodeAsync(email)).Successful);
			var registered = await account.RegisterAsync(email, host.Emails.LastCode(email), ApiHost.Password, "Tester");
			Assert.True(registered.Successful, registered.ErrorMessage);
			Assert.NotNull(store.Load());

			Assert.Equal(3, (await algorithms.GetAllAsync()).Count);
			var added = await dictionaries.AddAsync(new AddDictionaryRequest("English", "en", "Fsrs", 0x445566));
			Assert.True(added.Successful, added.ErrorMessage);
			var dictionaryId = added.Value.Id;
			Assert.True((await dictionaries.UpdateAsync(new UpdateDictionaryRequest(dictionaryId, "Words", "en", "Fsrs"))).Successful);
			Assert.Equal("Words", (await dictionaries.GetByIdAsync(dictionaryId)).Name);
			Assert.Contains(await dictionaries.GetAllAsync(), d => d.Id == dictionaryId);

			var wordId = (await words.AddAsync(new AddWordRequest("house", [new WordTranslationDto("дом")], dictionaryId))).Value;
			var word = await words.GetByIdAsync(wordId);
			Assert.True((await words.UpdateAsync(new UpdateWordRequest(wordId, "home", word.Translations, word.DateModified))).Successful);
			Assert.Equal("home", Assert.Single(await words.GetAllAsync(dictionaryId)).Value);

			var page = await words.GetPagedAsync(new GetWordsPagedRequest
			{
				DictionaryId = dictionaryId, Search = "ho", Language = "en",
				DateFrom = DateTime.Now.AddDays(-1), DateTo = DateTime.Now.AddDays(1),
			});
			Assert.Equal(1, page.TotalCount);

			var scopeOfWords = DictionaryScope.Single(dictionaryId);
			Assert.Equal(wordId, Assert.Single(await training.GetCandidatesAsync(scopeOfWords, 10)).Id);
			Assert.NotEmpty(await training.GetSupportedGradesAsync(dictionaryId));
			var review = new ReviewWordRequest(wordId, dictionaryId, ReviewGrade.Good, Guid.NewGuid());
			Assert.True((await training.ApplyReviewAsync(review)).Successful);
			var status = await training.GetStatusAsync(scopeOfWords);
			Assert.Equal(1, status.ReviewedToday);
			Assert.True((await training.UndoReviewAsync(review.ReviewId)).Successful);
			Assert.Equal(0, (await training.GetStatusAsync(scopeOfWords)).ReviewedToday);
			Assert.True((await words.DeleteAsync(wordId)).Successful);
			Assert.Null(await words.GetByIdAsync(wordId));
			Assert.True((await dictionaries.DeleteAsync(dictionaryId)).Successful || (await dictionaries.GetAllAsync()).Count == 1);

			Assert.True((await settings.UpdateDisplayNameAsync("Renamed")).Successful);
			Assert.Equal("Renamed", account.CurrentUser.DisplayName);
			var secondEmail = DatabaseFixture.NewEmail();
			Assert.True((await settings.SendLinkEmailCodeAsync(secondEmail)).Successful);
			Assert.True((await settings.LinkEmailAsync(secondEmail, host.Emails.LastCode(secondEmail))).Successful);
			var linked = (await settings.GetIdentitiesAsync()).Single(identity => identity.ProviderKey == secondEmail);
			Assert.True((await settings.UnlinkIdentityAsync(linked.Id)).Successful);
			Assert.True((await settings.ChangePasswordAsync(ApiHost.Password, "Changed-passw0rd")).Successful);

			await using var restarted = BuildClient(address, store);
			await using var restartedScope = restarted.CreateAsyncScope();
			Assert.True(await restartedScope.ServiceProvider.GetRequiredService<IAccountClient>().TryRestoreSessionAsync());

			await restartedScope.ServiceProvider.GetRequiredService<IAccountClient>().LogoutAsync();
			Assert.Null(store.Load());
			Assert.True((await account.LoginAsync(email, "Changed-passw0rd")).Successful);
			await settings.SignOutEverywhereAsync();
			Assert.Null(account.CurrentUser);
		}

		private static ServiceProvider BuildClient(string address, ITokenStore store) =>
			new ServiceCollection()
				.AddSingleton(store)
				.AddApiClient(address, "Test")
				.BuildServiceProvider();

		private sealed class MemoryStore : ITokenStore
		{
			private string _token;

			public string Load() => _token;

			public void Save(string refreshToken) => _token = refreshToken;

			public void Clear() => _token = null;
		}
	}
}
