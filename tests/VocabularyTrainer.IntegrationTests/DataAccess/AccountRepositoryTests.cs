using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class AccountRepositoryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task CreateWithIdentity_StoresTheUserAndTheIdentity()
		{
			var email = DatabaseFixture.NewEmail();

			var userId = await db.CreateUserAsync(email);

			var user = await db.Run<IUserRepository, Domain.Models.UserModel>(users => users.GetByIdAsync(userId));
			var credentials = await db.Run<IUserRepository, UserCredentials>(users =>
				users.GetCredentialsByIdentityAsync(IdentityProviders.Email, email));
			var identities = await db.Run<IUserIdentityRepository, List<UserIdentityDto>>(repository => repository.GetByUserAsync(userId));

			Assert.Equal("Tester", user.DisplayName);
			Assert.Equal(userId, credentials.UserId);
			Assert.Equal("hash", credentials.PasswordHash);
			Assert.False(credentials.IsBlocked);
			Assert.Equal(email, Assert.Single(identities).ProviderKey);
		}

		[Fact]
		public async Task CreateWithIdentity_ForATakenIdentity_ThrowsDuplicateKey()
		{
			var email = DatabaseFixture.NewEmail();
			await db.CreateUserAsync(email);

			await Assert.ThrowsAsync<DuplicateKeyException>(() => db.CreateUserAsync(email));
		}

		[Fact]
		public async Task UnknownUser_ReadsAsNull()
		{
			Assert.Null(await db.Run<IUserRepository, Domain.Models.UserModel>(users => users.GetByIdAsync(int.MaxValue)));
			Assert.Null(await db.Run<IUserRepository, UserCredentials>(users => users.GetCredentialsByIdAsync(int.MaxValue)));
		}

		[Fact]
		public async Task UpdateDisplayNameAndPasswordHash_ArePersisted()
		{
			var userId = await db.CreateUserAsync();

			var rows = await db.Run<IUserRepository, int>(users => users.UpdateDisplayNameAsync(userId, "Renamed"));
			await db.Run<IUserRepository>(users => users.UpdatePasswordHashAsync(userId, "new-hash"));

			var credentials = await db.Run<IUserRepository, UserCredentials>(users => users.GetCredentialsByIdAsync(userId));

			Assert.Equal(1, rows);
			Assert.Equal("Renamed", credentials.DisplayName);
			Assert.Equal("new-hash", credentials.PasswordHash);
		}

		[Fact]
		public async Task ReplacePassword_RevokesEverySessionExceptTheKeptOne()
		{
			var userId = await db.CreateUserAsync();
			var kept = await AddSessionAsync(userId);
			var other = await AddSessionAsync(userId);

			await db.Run<IUserRepository>(users => users.ReplacePasswordAsync(userId, "replaced", kept));

			Assert.True(await IsActiveAsync(userId, kept));
			Assert.False(await IsActiveAsync(userId, other));
		}

		[Fact]
		public async Task AddIdentity_ThatBelongsToAnotherAccount_ThrowsDuplicateKey()
		{
			var email = DatabaseFixture.NewEmail();
			await db.CreateUserAsync(email);
			var secondUser = await db.CreateUserAsync();

			await Assert.ThrowsAsync<DuplicateKeyException>(() =>
				db.Run<IUserIdentityRepository, int>(identities => identities.AddAsync(secondUser, IdentityProviders.Email, email)));
		}

		[Fact]
		public async Task DeleteUnlessLast_KeepsTheOnlyIdentity()
		{
			var email = DatabaseFixture.NewEmail();
			var userId = await db.CreateUserAsync(email);
			var secondEmail = DatabaseFixture.NewEmail();
			var secondId = await db.Run<IUserIdentityRepository, int>(identities =>
				identities.AddAsync(userId, IdentityProviders.Email, secondEmail));

			Assert.Equal(1, await DeleteIdentityAsync(secondId, userId));

			var remaining = await db.Run<IUserIdentityRepository, List<UserIdentityDto>>(identities => identities.GetByUserAsync(userId));

			Assert.Equal(0, await DeleteIdentityAsync(Assert.Single(remaining).Id, userId));
			Assert.True(await db.Run<IUserIdentityRepository, bool>(identities => identities.ExistsAsync(IdentityProviders.Email, email)));
			Assert.False(await db.Run<IUserIdentityRepository, bool>(identities => identities.ExistsAsync(IdentityProviders.Email, secondEmail)));
		}

		[Fact]
		public async Task DeleteUnlessLast_RunConcurrently_LeavesOneIdentity()
		{
			var userId = await db.CreateUserAsync();
			await db.Run<IUserIdentityRepository, int>(identities =>
				identities.AddAsync(userId, IdentityProviders.Email, DatabaseFixture.NewEmail()));
			var all = await db.Run<IUserIdentityRepository, List<UserIdentityDto>>(identities => identities.GetByUserAsync(userId));

			var deleted = await Task.WhenAll(all.Select(identity => DeleteIdentityAsync(identity.Id, userId)));

			Assert.Equal(1, deleted.Sum());
		}

		[Fact]
		public async Task TouchLastLogin_UpdatesTheTimestamp()
		{
			var email = DatabaseFixture.NewEmail();
			var userId = await db.CreateUserAsync(email);
			var before = (await db.Run<IUserIdentityRepository, List<UserIdentityDto>>(r => r.GetByUserAsync(userId))).Single();

			await Task.Delay(20);
			await db.Run<IUserIdentityRepository>(identities => identities.TouchLastLoginAsync(IdentityProviders.Email, email));

			var after = (await db.Run<IUserIdentityRepository, List<UserIdentityDto>>(r => r.GetByUserAsync(userId))).Single();

			Assert.True(after.LastLoginAt > before.LastLoginAt);
		}

		[Fact]
		public async Task RefreshToken_CanBeFoundByHashAndRevoked()
		{
			var userId = await db.CreateUserAsync();
			var hash = DatabaseFixture.NewHash();
			var id = await AddSessionAsync(userId, hash);

			var stored = await FindAsync(hash);

			Assert.Equal(id, stored.Id);
			Assert.Equal(userId, stored.UserId);
			Assert.Null(stored.RevokedAt);

			await db.Run<IRefreshTokenRepository>(tokens => tokens.RevokeAsync(id));

			Assert.NotNull((await FindAsync(hash)).RevokedAt);
			Assert.False(await IsActiveAsync(userId, id));
		}

		[Fact]
		public async Task IsActive_IsFalseForExpiredForeignAndBlockedSessions()
		{
			var userId = await db.CreateUserAsync();
			var stranger = await db.CreateUserAsync();
			var expired = await AddSessionAsync(userId, lifetime: TimeSpan.FromMinutes(-1));
			var live = await AddSessionAsync(userId);

			Assert.False(await IsActiveAsync(userId, expired));
			Assert.False(await IsActiveAsync(stranger, live));
			Assert.True(await IsActiveAsync(userId, live));

			await SqlServerFixture.ExecuteAsync(db.ConnectionString, $"UPDATE dbo.Users SET IsBlocked = 1 WHERE ID = {userId}");

			Assert.False(await IsActiveAsync(userId, live));
		}

		[Fact]
		public async Task Rotate_RevokesTheOldTokenAndLinksTheReplacement()
		{
			var userId = await db.CreateUserAsync();
			var hash = DatabaseFixture.NewHash();
			var oldId = await AddSessionAsync(userId, hash);

			var newId = await RotateAsync(oldId, userId);

			var old = await FindAsync(hash);
			Assert.NotNull(old.RevokedAt);
			Assert.Equal(newId, old.ReplacedById);
			Assert.True(await IsActiveAsync(userId, newId.Value));
			Assert.Null(await RotateAsync(oldId, userId));
		}

		[Fact]
		public async Task Rotate_RunConcurrently_SucceedsOnce()
		{
			var userId = await db.CreateUserAsync();
			var oldId = await AddSessionAsync(userId);

			var results = await Task.WhenAll(RotateAsync(oldId, userId), RotateAsync(oldId, userId));

			Assert.Single(results, id => id.HasValue);
		}

		[Fact]
		public async Task RevokeAllForUser_DoesNotTouchOtherUsers()
		{
			var userId = await db.CreateUserAsync();
			var stranger = await db.CreateUserAsync();
			var mine = await AddSessionAsync(userId);
			var theirs = await AddSessionAsync(stranger);

			await db.Run<IRefreshTokenRepository>(tokens => tokens.RevokeAllForUserAsync(userId));

			Assert.False(await IsActiveAsync(userId, mine));
			Assert.True(await IsActiveAsync(stranger, theirs));
		}

		[Fact]
		public async Task DeleteExpiredTokens_RemovesOnlyThoseOlderThanTheThreshold()
		{
			var userId = await db.CreateUserAsync();
			var oldHash = DatabaseFixture.NewHash();
			var liveHash = DatabaseFixture.NewHash();
			await AddSessionAsync(userId, oldHash, TimeSpan.FromDays(-400));
			await AddSessionAsync(userId, liveHash);

			var removed = await db.Run<IRefreshTokenRepository, int>(tokens =>
				tokens.DeleteExpiredBeforeAsync(DateTime.UtcNow.AddDays(-365)));

			Assert.Equal(1, removed);
			Assert.Null(await FindAsync(oldHash));
			Assert.NotNull(await FindAsync(liveHash));
		}

		private Task<int> AddSessionAsync(int userId, byte[] hash = null, TimeSpan? lifetime = null)
		{
			var token = NewToken(userId, hash, lifetime);

			return db.Run<IRefreshTokenRepository, int>(tokens => tokens.AddAsync(token));
		}

		private static NewRefreshToken NewToken(int userId, byte[] hash = null, TimeSpan? lifetime = null) =>
			new(userId, hash ?? DatabaseFixture.NewHash(), "Test", "device",
				DateTime.UtcNow, DateTime.UtcNow + (lifetime ?? TimeSpan.FromDays(1)));

		private Task<int?> RotateAsync(int oldId, int userId) =>
			db.Run<IRefreshTokenRepository, int?>(tokens => tokens.RotateAsync(oldId, NewToken(userId)));

		private Task<bool> IsActiveAsync(int userId, int sessionId) =>
			db.Run<IRefreshTokenRepository, bool>(tokens => tokens.IsActiveAsync(userId, sessionId));

		private Task<RefreshTokenInfo> FindAsync(byte[] hash) =>
			db.Run<IRefreshTokenRepository, RefreshTokenInfo>(tokens => tokens.GetByHashAsync(hash));

		private Task<int> DeleteIdentityAsync(int identityId, int userId) =>
			db.Run<IUserIdentityRepository, int>(identities => identities.DeleteUnlessLastAsync(identityId, userId));
	}
}
