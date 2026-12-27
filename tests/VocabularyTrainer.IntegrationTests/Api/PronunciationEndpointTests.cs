using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Common.Wrappers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using VocabularyTrainer.Api.Contract.Dictionaries;
using VocabularyTrainer.Api.Contract.Words;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Services;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	public class PronunciationEndpointTests(ApiFixture fixture) : IClassFixture<ApiFixture>
	{
		[Fact]
		public async Task TwoUsersGetOneGeneratedAssetThroughBothRoutes()
		{
			var catalog = Substitute.For<IPronunciationCatalog>();
			catalog.Describe(Arg.Any<string>(), "en-US", "af_heart").Returns(CreateDescriptor);
			var provider = Substitute.For<IPronunciationProvider>();
			var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var completed = new TaskCompletionSource<Result<byte[]>>(TaskCreationOptions.RunContinuationsAsynchronously);
			provider.SynthesizeAsync(Arg.Any<int>(), Arg.Any<string>(), "en-US", "af_heart", Arg.Any<CancellationToken>())
				.Returns(call => WaitForAudio(call, started, completed));
			await using var app = fixture.Host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<IPronunciationCatalog>();
				services.RemoveAll<IPronunciationProvider>();
				services.AddSingleton(catalog);
				services.AddSingleton(provider);
			}));
			using var first = app.CreateClient();
			using var second = app.CreateClient();
			await SignInAsync(first);
			await SignInAsync(second);
			var firstWord = await AddWordAsync(first, "en");
			var secondWord = await AddWordAsync(second);
			await started.Task.WaitAsync(TimeSpan.FromSeconds(15));

			using var pending = await first.GetAsync($"api/v1/words/{firstWord}/pronunciation");
			Assert.Equal(HttpStatusCode.Accepted, pending.StatusCode);
			Assert.Equal(TimeSpan.FromSeconds(2), pending.Headers.RetryAfter!.Delta);
			using var foreign = await second.GetAsync($"api/v1/words/{firstWord}/pronunciation");
			Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

			var expected = new byte[44];
			"RIFF"u8.CopyTo(expected);
			"WAVE"u8.CopyTo(expected.AsSpan(8));
			completed.SetResult(Result<byte[]>.Success(expected));
			using var ready = await WaitForReadyAsync(first, $"api/v1/words/{firstWord}/pronunciation");
			using var legacy = await WaitForReadyAsync(second, $"api/words/{secondWord}/pronunciation");
			Assert.Equal("audio/wav", ready.Content.Headers.ContentType!.MediaType);
			Assert.Equal(expected, await ready.Content.ReadAsByteArrayAsync());
			Assert.Equal(expected, await legacy.Content.ReadAsByteArrayAsync());

			var deadline = DateTime.UtcNow.AddSeconds(15);
			while (DateTime.UtcNow < deadline)
			{
				var count = await SqlServerFixture.ScalarAsync<int>(fixture.ConnectionString,
					$"SELECT COUNT(*) FROM dbo.PronunciationRequests WHERE WordId IN ({firstWord},{secondWord}) AND Status=2");
				if (count == 2) break;
				await Task.Delay(100);
			}

			var done = await SqlServerFixture.ScalarAsync<int>(fixture.ConnectionString,
				$"SELECT COUNT(*) FROM dbo.PronunciationRequests WHERE WordId IN ({firstWord},{secondWord}) AND Status=2");
			Assert.Equal(2, done);
			await provider.Received(1).SynthesizeAsync(Arg.Any<int>(), "book", "en-US", "af_heart", Arg.Any<CancellationToken>());
		}

		private async Task SignInAsync(HttpClient client)
		{
			var tokens = await fixture.Host.RegisterAsync(client, DatabaseFixture.NewEmail());
			client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
		}

		internal static async Task<int> AddWordAsync(HttpClient client, string language = "en-US")
		{
			using var dictionaryResponse = await client.PostAsJsonAsync("api/v1/dictionaries", new AddDictionaryRequest("English", language));
			dictionaryResponse.EnsureSuccessStatusCode();
			var dictionary = await dictionaryResponse.Content.ReadFromJsonAsync<DictionaryResponse>();
			using var wordResponse = await client.PostAsJsonAsync("api/v1/words", new AddWordRequest(dictionary!.Id, "book", [new("книга")]));
			wordResponse.EnsureSuccessStatusCode();
			return (await wordResponse.Content.ReadFromJsonAsync<AddWordResponse>())!.Id;
		}

		private static async Task<HttpResponseMessage> WaitForReadyAsync(HttpClient client, string path)
		{
			var deadline = DateTime.UtcNow.AddSeconds(15);
			while (DateTime.UtcNow < deadline)
			{
				var response = await client.GetAsync(path);
				if (response.StatusCode == HttpStatusCode.OK) return response;
				response.Dispose();
				await Task.Delay(100);
			}

			throw new TimeoutException("Pronunciation did not become ready.");
		}

		private static Result<PronunciationAssetDescriptor> CreateDescriptor(NSubstitute.Core.CallInfo call)
		{
			var text = (string)call[0];
			var identity = PronunciationIdentity.Create(text, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			return Result<PronunciationAssetDescriptor>.Success(new(identity, "en-US", "kokoro", "af_heart", "1", "wav-24k"));
		}

		private static async Task<Result<byte[]>> WaitForAudio(NSubstitute.Core.CallInfo call, TaskCompletionSource started, TaskCompletionSource<Result<byte[]>> completed)
		{
			started.TrySetResult();
			return await completed.Task.WaitAsync((CancellationToken)call[4]);
		}
	}

	// A class of its own, so a database of its own: every started host runs a pronunciation worker,
	// and this one, with no engine, would take the requests of the test above from the shared queue.
	public class PronunciationUnavailableTests(ApiFixture fixture) : IClassFixture<ApiFixture>
	{
		[Fact]
		public async Task MissingEngineConfigurationReturnsDistinctProblem()
		{
			using var client = await fixture.Host.CreateSignedInClientAsync();
			var wordId = await PronunciationEndpointTests.AddWordAsync(client);
			using var response = await client.GetAsync($"api/v1/words/{wordId}/pronunciation");
			Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
			Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
			var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
			Assert.Equal("pronunciation.unavailable", problem.GetProperty("code").GetString());
		}
	}
}
