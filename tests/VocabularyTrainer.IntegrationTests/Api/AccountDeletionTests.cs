using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Data.SqlClient;
using VocabularyTrainer.Api.Contract.Auth;
using VocabularyTrainer.Api.Contract.Dictionaries;
using VocabularyTrainer.Api.Contract.Users;
using VocabularyTrainer.Api.Contract.Words;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	public class AccountDeletionTests(ApiFixture fixture) : IClassFixture<ApiFixture>
	{
		private ApiHost Host => fixture.Host;

		[Fact]
		public async Task ThePassword_DeletesTheAccountWithItsData_AndNobodyElses()
		{
			var leaving = await SignUpAsync();
			var staying = await SignUpAsync();
			var before = await RowsOfAsync(staying.UserId);

			using var response = await DeleteAsync(leaving.Client, ApiHost.Password, null);

			Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
			Assert.All(await RowsOfAsync(leaving.UserId), rows => Assert.Equal(0, rows));
			Assert.All(before, rows => Assert.NotEqual(0, rows));
			Assert.Equal(before, await RowsOfAsync(staying.UserId));

			using var after = await leaving.Client.GetAsync("api/v1/me");
			Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
		}

		[Theory]
		[InlineData(null, null)]
		[InlineData("not-the-password", null)]
		[InlineData(null, "000000")]
		public async Task WithoutAValidConfirmation_NothingIsDeleted(string password, string code)
		{
			var account = await SignUpAsync();
			var before = await RowsOfAsync(account.UserId);

			using var response = await DeleteAsync(account.Client, password, code);

			Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
			Assert.Equal(before, await RowsOfAsync(account.UserId));
		}

		[Fact]
		public async Task TheEmailedCode_DeletesTheAccount()
		{
			var account = await SignUpAsync();
			using var sent = await account.Client.PostAsync("api/v1/me/deletion-code", null);
			Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);

			using var response = await DeleteAsync(account.Client, null, Host.Emails.LastCode(account.Email));

			Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
			Assert.All(await RowsOfAsync(account.UserId), rows => Assert.Equal(0, rows));
		}

		private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, string password, string code) =>
			client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "api/v1/me")
			{
				Content = JsonContent.Create(new DeleteAccountRequest(password, code)),
			});

		private async Task<(HttpClient Client, int UserId, string Email)> SignUpAsync()
		{
			var client = Host.CreateClient();
			var email = DatabaseFixture.NewEmail();
			var tokens = await Host.RegisterAsync(client, email);
			client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

			using var created = await client.PostAsJsonAsync("api/v1/dictionaries", new AddDictionaryRequest("Deck", "en", "Leitner"));
			created.EnsureSuccessStatusCode();
			var deck = await created.Content.ReadFromJsonAsync<DictionaryResponse>();

			using var added = await client.PostAsJsonAsync("api/v1/words",
				new AddWordRequest(deck.Id, "house", [new WordTranslationDto("дом")]));
			added.EnsureSuccessStatusCode();
			var wordId = (await added.Content.ReadFromJsonAsync<AddWordResponse>()).Id;

			// Scheduling state must not stand in the way of deleting the account.
			using var reviewed = await client.PostAsJsonAsync($"api/v1/training/review/{wordId}", new { dictionaryId = deck.Id, grade = 2 });
			reviewed.EnsureSuccessStatusCode();

			using var reminders = await client.PutAsJsonAsync("api/v1/me/reminders", new { enabled = true, time = "08:00", days = new[] { 1 } });
			reminders.EnsureSuccessStatusCode();

			return (client, tokens.User.Id, email);
		}

		// Users, identities, sessions, decks and words of one account.
		private async Task<int[]> RowsOfAsync(int userId)
		{
			await using var connection = new SqlConnection(fixture.ConnectionString);
			await connection.OpenAsync(TestContext.Current.CancellationToken);
			var counts = new List<int>();

			foreach (var query in new[] { "Users WHERE ID", "UserIdentities WHERE UserId", "RefreshTokens WHERE UserId", "Dictionaries WHERE UserId", "Words WHERE UserId", "ReminderSettings WHERE UserId" })
			{
				await using var command = new SqlCommand($"SELECT COUNT(*) FROM {query} = {userId}", connection);
				counts.Add((int)await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
			}

			return [.. counts];
		}
	}
}
