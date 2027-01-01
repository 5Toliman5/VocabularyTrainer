using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.ApiClient.Clients;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.ApiClient
{
	public static class DependencyInjection
	{
		// Create one scope per signed-in session. The host supplies an ITokenStore isolated to that user.
		public static IServiceCollection AddApiClient(this IServiceCollection services, string baseUrl, string clientType)
		{
			services.AddSingleton<IClientFailures, HttpClientFailures>();
			var address = new Uri(baseUrl);
			var info = new ClientInfoDto(clientType, Environment.MachineName);

			services.AddSingleton(_ => new AuthTransport(address));

			AccountClient CreateAccount(IServiceProvider provider)
			{
				var transport = provider.GetRequiredService<AuthTransport>();
				var store = provider.GetRequiredService<ITokenStore>();

				return new AccountClient(transport.Client, store, info);
			}

			HttpClient CreateClient(IServiceProvider provider)
			{
				var account = provider.GetRequiredService<AccountClient>();
				var transport = provider.GetRequiredService<AuthTransport>();

				var handler = new AuthHeaderHandler(account)
				{
					InnerHandler = new SessionTransport(transport.Invoker),
				};

				return new HttpClient(handler) { BaseAddress = address };
			}

			services.AddScoped<AccountClient>(CreateAccount);
			services.AddScoped<IAccountClient>(sp => sp.GetRequiredService<AccountClient>());
			services.AddScoped<HttpClient>(CreateClient);

			services.AddScoped<IAccountSettingsClient, AccountSettingsClient>();
			services.AddScoped<IWordsClient, HttpWordsClient>();
			services.AddScoped<IDecksClient, HttpDecksClient>();

			services.AddScoped<ITranslationSuggestionsClient, HttpTranslationSuggestionsClient>();

			services.AddScoped<ITrainingClient, HttpTrainingClient>();
			services.AddScoped<IAlgorithmCatalog, HttpAlgorithmCatalog>();
			services.AddScoped<IRemindersClient, HttpRemindersClient>();
			services.AddScoped<IWordTrainerService, WordTrainerService>();

			return services;
		}

		private sealed class SessionTransport(HttpMessageInvoker transport) : HttpMessageHandler
		{
			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
			{
				return transport.SendAsync(request, token);
			}
		}

		// Share connections, never cookies or authorization headers.
		private sealed class AuthTransport : IDisposable
		{
			public HttpClient Client { get; }
			public HttpMessageInvoker Invoker { get; }

			public AuthTransport(Uri address)
			{
				var handler = new AcceptLanguageHandler(new SocketsHttpHandler
				{
					UseCookies = false,
					PooledConnectionLifetime = TimeSpan.FromMinutes(5),
				});

				Invoker = new HttpMessageInvoker(handler);

				Client = new HttpClient(handler, disposeHandler: false)
				{
					BaseAddress = address,
					Timeout = TimeSpan.FromSeconds(15),
				};
			}

			public void Dispose()
			{
				Client.Dispose();
				Invoker.Dispose();
			}
		}
	}
}
