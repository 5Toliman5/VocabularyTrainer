using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Common;
using VocabularyTrainer.Api.Contract.Algorithms;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.Api.Contract.Dictionaries;
using VocabularyTrainer.Api.Contract.Users;
using VocabularyTrainer.Api.Contract.Words;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	public class ApiEndpointTests(ApiFixture fixture) : IClassFixture<ApiFixture>
	{
		private ApiHost Host => fixture.Host;

		[Theory]
		[InlineData("api/v1/words")]
		[InlineData("api/v1/dictionaries")]
		[InlineData("api/v1/algorithms")]
		[InlineData("api/v1/me")]
		[InlineData("api/v1/training/status?scope=all")]
		public async Task ProtectedEndpoints_WithoutAToken_Return401(string url)
		{
			using var client = Host.CreateClient();

			using var response = await client.GetAsync(url);

			Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
		}

		[Fact]
		public async Task Algorithms_AreSeededAndListedOnBothRoutes()
		{
			using var client = await Host.CreateSignedInClientAsync();

			var current = await client.GetFromJsonAsync<List<AlgorithmInfoResponse>>("api/v1/algorithms");
			var legacy = await client.GetFromJsonAsync<List<AlgorithmInfoResponse>>("api/algorithms");

			Assert.Equal(["Fsrs", "Leitner", "WeightBased"], current.Select(a => a.Code).Order());
			Assert.Equal(current.Count, legacy.Count);
		}

		[Fact]
		public async Task Listening_IsAskedForByTargetAndStartsAfterReading()
		{
			using var client = await Host.CreateSignedInClientAsync();
			var deck = await client.PostAsJsonAsync("api/v1/dictionaries", new { name = "Ear", languageCode = "en", algorithmCode = "Fsrs" });
			var deckId = (await deck.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
			var added = await client.PostAsJsonAsync("api/v1/words", new { value = "book", translations = new[] { new { text = "книга" } }, dictionaryId = deckId });
			added.EnsureSuccessStatusCode();

			async Task<List<JsonElement>> Heard() =>
				await client.GetFromJsonAsync<List<JsonElement>>($"api/v1/training/candidates?dictionaryId={deckId}&target=1");

			Assert.Empty(await Heard());
			var wordId = (await client.GetFromJsonAsync<List<JsonElement>>($"api/v1/training/candidates?dictionaryId={deckId}"))[0].GetProperty("id").GetInt32();

			// An old client names no target and practises the written word.
			(await client.PostAsJsonAsync($"api/v1/training/review/{wordId}", new { dictionaryId = deckId, grade = 2 })).EnsureSuccessStatusCode();
			Assert.Single(await Heard());
			(await client.PostAsJsonAsync($"api/v1/training/review/{wordId}", new { dictionaryId = deckId, grade = 2, target = 1 })).EnsureSuccessStatusCode();

			Assert.Empty(await Heard());
			var status = await client.GetFromJsonAsync<JsonElement>($"api/v1/training/status?dictionaryId={deckId}&target=1");
			Assert.Equal(1, status.GetProperty("reviewedToday").GetInt32());
		}

		[Fact]
		public async Task Register_Login_Refresh_Logout()
		{
			using var client = Host.CreateClient();
			var email = DatabaseFixture.NewEmail();
			await Host.RegisterAsync(client, email);

			var login = await LoginAsync(client, email, ApiHost.Password);
			var tokens = await login.Content.ReadFromJsonAsync<AuthTokensResponse>();
			using var refresh = await client.PostAsJsonAsync("api/v1/auth/refresh", new RefreshTokenRequest(tokens.RefreshToken));
			var rotated = await refresh.Content.ReadFromJsonAsync<AuthTokensResponse>();
			using var logout = await client.PostAsJsonAsync("api/v1/auth/logout", new RefreshTokenRequest(rotated.RefreshToken));
			using var afterLogout = await client.PostAsJsonAsync("api/v1/auth/refresh", new RefreshTokenRequest(rotated.RefreshToken));

			Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
			Assert.NotEqual(tokens.RefreshToken, rotated.RefreshToken);
			Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
			Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
		}

		[Fact]
		public async Task Login_WithAWrongPassword_Returns401()
		{
			using var client = Host.CreateClient();
			var email = DatabaseFixture.NewEmail();
			await Host.RegisterAsync(client, email);

			using var response = await LoginAsync(client, email, "wrong password");

			Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
		}

		[Fact]
		public async Task PasswordReset_SignsOutExistingSessions()
		{
			using var client = await Host.CreateSignedInClientAsync();
			var me = await client.GetFromJsonAsync<List<UserIdentityResponse>>("api/v1/me/identities");
			var email = Assert.Single(me).ProviderKey;

			using var code = await client.PostAsJsonAsync("api/v1/auth/codes",
				new SendCodeRequest("email", email, VerificationPurpose.ResetPassword));
			using var reset = await client.PostAsJsonAsync("api/v1/auth/password/reset",
				new ResetPasswordRequest("email", email, Host.Emails.LastCode(email), "Another-passw0rd"));
			using var oldSession = await client.GetAsync("api/v1/me");
			using var login = await LoginAsync(client, email, "Another-passw0rd");

			Assert.Equal(HttpStatusCode.Accepted, code.StatusCode);
			Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
			Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);
			Assert.Equal(HttpStatusCode.OK, login.StatusCode);
		}

		[Fact]
		public async Task Profile_CanBeRenamedAndSessionsRevoked()
		{
			using var client = await Host.CreateSignedInClientAsync();

			using var rename = await client.PutAsJsonAsync("api/v1/me", new UpdateProfileRequest("Renamed"));
			var me = await client.GetFromJsonAsync<UserResponse>("api/v1/me");
			using var revoke = await client.PostAsync("api/v1/me/sessions/revoke", null);
			using var after = await client.GetAsync("api/v1/me");

			Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
			Assert.Equal("Renamed", me.DisplayName);
			Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
			Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
		}

		[Fact]
		public async Task Dictionaries_CrudAndErrorCodes()
		{
			using var client = await Host.CreateSignedInClientAsync();

			var created = await AddDictionaryAsync(client, "First");
			using var duplicate = await client.PostAsJsonAsync("api/v1/dictionaries", new AddDictionaryRequest("First", "en"));
			using var unknownAlgorithm = await client.PostAsJsonAsync("api/v1/dictionaries",
				new AddDictionaryRequest("Second", "en", "Nope"));
			using var update = await client.PutAsJsonAsync($"api/v1/dictionaries/{created.Id}",
				new UpdateDictionaryRequest("Renamed", "de", "Fsrs", 0x112233));
			var stored = await client.GetFromJsonAsync<DictionaryResponse>($"api/v1/dictionaries/{created.Id}");

			Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
			Assert.Equal(ErrorCodes.Dictionary.AlreadyExists, await CodeOfAsync(duplicate));
			Assert.Equal(ErrorCodes.Dictionary.UnknownAlgorithm, await CodeOfAsync(unknownAlgorithm));
			Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
			Assert.Equal(("Renamed", "de", "Fsrs", 0x112233), (stored.Name, stored.LanguageCode, stored.AlgorithmCode, stored.ColorRgb));

			using var missing = await client.GetAsync("api/v1/dictionaries/999999");
			Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
			Assert.Equal(ErrorCodes.Dictionary.NotFound, await CodeOfAsync(missing));

			var all = await client.GetFromJsonAsync<List<DictionaryResponse>>("api/v1/dictionaries");

			foreach (var other in all.Where(d => d.Id != created.Id))
			{
				(await client.DeleteAsync($"api/v1/dictionaries/{other.Id}")).EnsureSuccessStatusCode();
			}

			using var last = await client.DeleteAsync($"api/v1/dictionaries/{created.Id}");
			Assert.Equal(HttpStatusCode.NoContent, last.StatusCode);
		}

		[Fact]
		public async Task Words_CrudAndTraining()
		{
			using var client = await Host.CreateSignedInClientAsync();
			var dictionary = await AddDictionaryAsync(client, "Training", "Fsrs");

			using var add = await client.PostAsJsonAsync("api/v1/words",
				new AddWordRequest(dictionary.Id, "house", [new("дом")]));
			var id = (await add.Content.ReadFromJsonAsync<AddWordResponse>()).Id;
			var word = await client.GetFromJsonAsync<WordResponse>($"api/v1/words/{id}");
			var update = new UpdateWordRequest("home", [new("дом")], word.DateModified);
			using var updated = await client.PutAsJsonAsync($"api/v1/words/{id}", update);
			using var stale = await client.PutAsJsonAsync($"api/v1/words/{id}", update);
			var page = await client.GetFromJsonAsync<WordPageResponse>($"api/v1/words/paged?dictionaryId={dictionary.Id}&search=hom");

			Assert.Equal(HttpStatusCode.Created, add.StatusCode);
			Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
			Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
			Assert.Equal("home", Assert.Single(page.Items).Value);

			var candidates = await client.GetFromJsonAsync<List<WordResponse>>($"api/v1/training/candidates?scope={dictionary.Id}");
			var review = new ReviewWordRequest(dictionary.Id, ReviewGrade.Good, Guid.NewGuid());
			using var first = await client.PostAsJsonAsync($"api/v1/training/review/{id}", review);
			using var replay = await client.PostAsJsonAsync($"api/v1/training/review/{id}", review);
			var status = await client.GetFromJsonAsync<TrainingStatusResponse>($"api/v1/training/status?scope={dictionary.Id}");
			var after = await client.GetFromJsonAsync<List<WordResponse>>($"api/v1/training/candidates?scope={dictionary.Id}");
			var grades = await client.GetFromJsonAsync<List<ReviewGrade>>($"api/v1/training/supported-grades?dictionaryId={dictionary.Id}");

			Assert.Equal(id, Assert.Single(candidates).Id);
			Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
			Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);
			Assert.True(status.NextDueAt > DateTime.UtcNow);
			Assert.Empty(after);
			Assert.NotEmpty(grades);

			using var delete = await client.DeleteAsync($"api/v1/words/{id}");
			using var gone = await client.GetAsync($"api/v1/words/{id}");
			Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
			Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
		}

		[Theory]
		[InlineData("api/v1/training/candidates?scope=all&limit=0")]
		[InlineData("api/v1/training/candidates?scope=abc")]
		[InlineData("api/v1/words/paged?pageSize=1000")]
		public async Task InvalidQueries_Return400(string url)
		{
			using var client = await Host.CreateSignedInClientAsync();

			using var response = await client.GetAsync(url);

			Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		}

		[Fact]
		public async Task Errors_AreLocalizedByAcceptLanguage()
		{
			using var client = await Host.CreateSignedInClientAsync();

			var english = await MissingDictionaryBodyAsync(client, "en");
			var russian = await MissingDictionaryBodyAsync(client, "ru");

			Assert.NotEqual(english, russian);
			Assert.Matches("[а-яА-Я]", russian);
			// A regional Spanish falls back to the neutral one.
			Assert.Contains("mazo", await MissingDictionaryBodyAsync(client, "es-ES"));
		}

		[Fact]
		public async Task AuthEndpoints_AreRateLimited()
		{
			await using var host = new ApiHost(fixture.ConnectionString, authRequestsPerMinute: 2);
			using var client = host.CreateClient();
			var statuses = new List<HttpStatusCode>();

			for (var attempt = 0; attempt < 3; attempt++)
			{
				using var response = await LoginAsync(client, DatabaseFixture.NewEmail(), "whatever");
				statuses.Add(response.StatusCode);
			}

			Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
			Assert.DoesNotContain(HttpStatusCode.TooManyRequests, statuses.Take(2));
		}

		private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
			client.PostAsJsonAsync("api/v1/auth/login", new LoginRequest(email, password, new ClientInfoDto("Test", null)));

		private static async Task<DictionaryResponse> AddDictionaryAsync(HttpClient client, string name, string algorithm = "WeightBased")
		{
			using var response = await client.PostAsJsonAsync("api/v1/dictionaries", new AddDictionaryRequest(name, "en", algorithm));
			Assert.Equal(HttpStatusCode.Created, response.StatusCode);

			return await response.Content.ReadFromJsonAsync<DictionaryResponse>();
		}

		private static async Task<string> CodeOfAsync(HttpResponseMessage response)
		{
			var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
			return problem.GetProperty("code").GetString();
		}

		private static async Task<string> MissingDictionaryBodyAsync(HttpClient client, string language)
		{
			client.DefaultRequestHeaders.AcceptLanguage.Clear();
			client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue(language));

			using var response = await client.DeleteAsync("api/v1/dictionaries/999999");
			var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

			return problem.EnumerateObject()
				.Where(property => property.Name is "title" or "detail")
				.Aggregate(string.Empty, (text, property) => text + property.Value.GetString());
		}
	}
}
