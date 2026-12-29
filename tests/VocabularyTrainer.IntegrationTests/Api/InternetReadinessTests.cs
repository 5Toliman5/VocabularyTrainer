using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	public class InternetReadinessTests(ApiFixture fixture) : IClassFixture<ApiFixture>
	{
		private const string PeerHeader = "X-Test-Peer";
		private const string Proxy = "10.0.0.5";

		[Theory]
		[InlineData("Production", false)]
		[InlineData("Development", true)]
		public async Task Swagger_IsServedOnlyInDevelopment(string environment, bool served)
		{
			await using var host = new ApiHost(fixture.ConnectionString, authRequestsPerMinute: 10_000);
			await using var configured = host.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
			using var client = configured.CreateClient();

			foreach (var url in new[] { "swagger/index.html", "swagger/v1/swagger.json" })
			{
				using var response = await client.GetAsync(url);

				Assert.Equal(served, response.StatusCode == HttpStatusCode.OK);
			}
		}

		[Fact]
		public async Task Health_IsAnswered_WithoutSigningIn()
		{
			using var client = fixture.Host.CreateClient();

			using var response = await client.GetAsync("health");

			Assert.Equal(HttpStatusCode.OK, response.StatusCode);
			Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
		}

		[Theory]
		[InlineData(Proxy, false)]
		[InlineData("203.0.113.9", true)]
		public async Task RateLimit_CountsTheClient_OnlyBehindATrustedProxy(string peer, bool shared)
		{
			await using var host = new ApiHost(fixture.ConnectionString, authRequestsPerMinute: 1);
			await using var configured = host.WithWebHostBuilder(builder =>
			{
				builder.UseSetting("ReverseProxy:TrustedProxies:0", Proxy);
				builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, PeerAddressFilter>());
			});
			using var client = configured.CreateClient();
			client.DefaultRequestHeaders.Add(PeerHeader, peer);

			await LoginFromAsync(client, "198.51.100.1");
			var second = await LoginFromAsync(client, "198.51.100.2");

			Assert.Equal(shared, second == HttpStatusCode.TooManyRequests);
		}

		private static async Task<HttpStatusCode> LoginFromAsync(HttpClient client, string forwardedFor)
		{
			using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/auth/login")
			{
				Content = JsonContent.Create(new LoginRequest(DatabaseFixture.NewEmail(), "whatever", new ClientInfoDto("Test", null))),
			};
			request.Headers.Add("X-Forwarded-For", forwardedFor);

			using var response = await client.SendAsync(request);

			return response.StatusCode;
		}

		// The in-memory server has no connection, so the address the request "comes from" is set by the test.
		private sealed class PeerAddressFilter : IStartupFilter
		{
			public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
			{
				app.Use((context, following) =>
				{
					context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[PeerHeader].ToString());
					return following(context);
				});

				next(app);
			};
		}
	}
}
