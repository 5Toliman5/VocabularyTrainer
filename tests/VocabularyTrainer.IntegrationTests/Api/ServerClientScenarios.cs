using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.IntegrationTests.Support;
using VocabularyTrainer.SharedScenarios;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	// ApiClient against the API on a socket: one account per scenario.
	public sealed class ServerClientScenarios(ApiFixture fixture) : ClientScenarios, IClassFixture<ApiFixture>, IAsyncDisposable
	{
		private readonly List<IAsyncDisposable> _owned = [];

		protected override async Task<Clients> NewUserAsync()
		{
			var host = new ApiHost(fixture.ConnectionString, authRequestsPerMinute: 10_000);
			_owned.Add(host);
			host.UseKestrel(0);
			host.StartServer();

			var services = new ServiceCollection()
				.AddSingleton<ITokenStore, MemoryStore>()
				.AddApiClient(host.ClientOptions.BaseAddress.ToString(), "Test")
				.BuildServiceProvider();
			_owned.Add(services);

			var scope = services.CreateAsyncScope();
			_owned.Add(scope);
			var provider = scope.ServiceProvider;
			var account = provider.GetRequiredService<IAccountClient>();
			var email = DatabaseFixture.NewEmail();
			Assert.True((await account.SendRegistrationCodeAsync(email)).Successful);
			var registered = await account.RegisterAsync(email, host.Emails.LastCode(email), ApiHost.Password, "Tester");
			Assert.True(registered.Successful, registered.ErrorMessage);

			return new Clients(
				provider.GetRequiredService<IDictionariesClient>(),
				provider.GetRequiredService<IWordsClient>(),
				provider.GetRequiredService<ITrainingClient>(),
				provider.GetRequiredService<IAlgorithmCatalog>(),
				provider.GetRequiredService<IRemindersClient>());
		}

		public async ValueTask DisposeAsync()
		{
			for (var i = _owned.Count - 1; i >= 0; i--) await _owned[i].DisposeAsync();
		}

		private sealed class MemoryStore : ITokenStore
		{
			private string _token;

			public string Load() => _token;

			public void Save(string refreshToken) => _token = refreshToken;

			public void Clear() => _token = null;
		}
	}
}
