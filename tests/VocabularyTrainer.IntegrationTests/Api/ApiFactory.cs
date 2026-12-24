using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.Api.Infrastructure.Auth;
using EmailMessage = VocabularyTrainer.Domain.Models.Auth.EmailMessage;
using VocabularyTrainer.Domain.Services;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	// The real application on an in-memory server and a containerised database; only e-mail delivery is replaced.
	public sealed class ApiHost(string connectionString, int authRequestsPerMinute) : WebApplicationFactory<JwtOptions>
	{
		public const string Password = "Passw0rd!long";

		public CapturingEmailSender Emails { get; } = new();

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:Default", connectionString);
			builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789");
			builder.UseSetting("Auth:VerificationCodeResendCooldown", "00:00:00");
			builder.UseSetting("Auth:AuthRequestsPerMinutePerIp", authRequestsPerMinute.ToString());

			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<IEmailSender>();
				services.AddSingleton<IEmailSender>(Emails);
			});
		}

		public async Task<string> SendRegistrationCodeAsync(HttpClient client, string email)
		{
			var request = new SendCodeRequest("email", email, VerificationPurpose.Register);
			using var response = await client.PostAsJsonAsync("api/v1/auth/codes", request);
			response.EnsureSuccessStatusCode();

			return Emails.LastCode(email);
		}

		public async Task<AuthTokensResponse> RegisterAsync(HttpClient client, string email)
		{
			var code = await SendRegistrationCodeAsync(client, email);
			var request = new RegisterRequest("email", email, code, Password, "Tester", new ClientInfoDto("Test", "device"));

			using var response = await client.PostAsJsonAsync("api/v1/auth/register", request);
			response.EnsureSuccessStatusCode();

			return await response.Content.ReadFromJsonAsync<AuthTokensResponse>();
		}

		public async Task<HttpClient> CreateSignedInClientAsync()
		{
			var client = CreateClient();
			var tokens = await RegisterAsync(client, DatabaseFixture.NewEmail());
			client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

			return client;
		}
	}

	public sealed class CapturingEmailSender : IEmailSender
	{
		private readonly ConcurrentDictionary<string, string> _codes = new(StringComparer.OrdinalIgnoreCase);

		public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
		{
			_codes[message.To] = Regex.Match(message.TextBody, @"\b\d{6}\b").Value;
			return Task.CompletedTask;
		}

		public string LastCode(string email) => _codes[email];
	}

	public sealed class ApiFixture(SqlServerFixture server) : IAsyncLifetime
	{
		public string ConnectionString { get; private set; }

		public ApiHost Host { get; private set; }

		public async ValueTask InitializeAsync()
		{
			ConnectionString = await server.CreateDatabaseAsync();
			Host = new ApiHost(ConnectionString, authRequestsPerMinute: 10_000);
		}

		public async ValueTask DisposeAsync()
		{
			if (Host is not null) await Host.DisposeAsync();
		}
	}
}
