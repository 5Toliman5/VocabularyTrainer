using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class VerificationCodeRepositoryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		private static readonly TimeSpan NoCooldown = TimeSpan.Zero;

		private readonly string _target = DatabaseFixture.NewEmail();

		[Fact]
		public async Task Reserve_StoresTheCodeForItsPurposeOnly()
		{
			var code = NewCode();

			var id = await ReserveAsync(code);
			var stored = await LatestAsync(VerificationPurpose.Register);

			Assert.Equal(id, stored.Id);
			Assert.Equal(code.CodeHash, stored.CodeHash);
			Assert.Equal(0, stored.AttemptCount);
			Assert.Null(stored.ConsumedAt);
			Assert.Null(await LatestAsync(VerificationPurpose.ResetPassword));
		}

		[Fact]
		public async Task Reserve_WithinTheCooldown_IsRefused()
		{
			await ReserveAsync(NewCode());

			Assert.Null(await ReserveAsync(NewCode(), cooldown: TimeSpan.FromMinutes(1)));
		}

		[Fact]
		public async Task Reserve_OverTheHourlyLimit_IsRefused()
		{
			Assert.NotNull(await ReserveAsync(NewCode(), hourlyLimit: 2));
			Assert.NotNull(await ReserveAsync(NewCode(), hourlyLimit: 2));
			Assert.Null(await ReserveAsync(NewCode(), hourlyLimit: 2));
		}

		[Fact]
		public async Task Reserve_RunConcurrently_HonoursTheHourlyLimit()
		{
			var results = await Task.WhenAll(
				ReserveAsync(NewCode(), hourlyLimit: 1),
				ReserveAsync(NewCode(), hourlyLimit: 1));

			Assert.Single(results, id => id.HasValue);
		}

		[Fact]
		public async Task Consume_SucceedsOnlyOnce()
		{
			var id = (await ReserveAsync(NewCode())).Value;

			Assert.True(await ConsumeAsync(id));
			Assert.False(await ConsumeAsync(id));
		}

		[Fact]
		public async Task Attempts_StopAtTheMaximumAndBlockConsumption()
		{
			var id = (await ReserveAsync(NewCode())).Value;

			for (var attempt = 0; attempt < 4; attempt++)
			{
				await db.Run<IVerificationCodeRepository>(codes => codes.IncrementAttemptsAsync(id, 3));
			}

			Assert.Equal(3, (await LatestAsync(VerificationPurpose.Register)).AttemptCount);
			Assert.False(await ConsumeAsync(id, maxAttempts: 3));
		}

		[Fact]
		public async Task Consume_AnExpiredCode_Fails()
		{
			var id = (await ReserveAsync(NewCode(TimeSpan.FromMinutes(-1)))).Value;

			Assert.False(await ConsumeAsync(id));
		}

		[Fact]
		public async Task Delete_RemovesTheCode()
		{
			var id = (await ReserveAsync(NewCode())).Value;

			await db.Run<IVerificationCodeRepository>(codes => codes.DeleteAsync(id));

			Assert.Null(await LatestAsync(VerificationPurpose.Register));
		}

		[Fact]
		public async Task DeleteExpired_RemovesOnlyCodesOlderThanTheThreshold()
		{
			await ReserveAsync(NewCode(TimeSpan.FromDays(-400)));

			var removed = await db.Run<IVerificationCodeRepository, int>(codes =>
				codes.DeleteExpiredBeforeAsync(DateTime.UtcNow.AddDays(-365)));

			Assert.Equal(1, removed);
			Assert.Null(await LatestAsync(VerificationPurpose.Register));
		}

		private NewVerificationCode NewCode(TimeSpan? lifetime = null) =>
			new(IdentityProviders.Email, _target, VerificationPurpose.Register, DatabaseFixture.NewHash(),
				DateTime.UtcNow, DateTime.UtcNow + (lifetime ?? TimeSpan.FromMinutes(10)));

		private Task<int?> ReserveAsync(NewVerificationCode code, TimeSpan? cooldown = null, int hourlyLimit = 100) =>
			db.Run<IVerificationCodeRepository, int?>(codes => codes.TryReserveAsync(code, cooldown ?? NoCooldown, hourlyLimit));

		private Task<VerificationCodeInfo> LatestAsync(VerificationPurpose purpose) =>
			db.Run<IVerificationCodeRepository, VerificationCodeInfo>(codes =>
				codes.GetLatestAsync(IdentityProviders.Email, _target, purpose));

		private Task<bool> ConsumeAsync(int id, int maxAttempts = 5) =>
			db.Run<IVerificationCodeRepository, bool>(codes => codes.ConsumeAsync(id, maxAttempts));
	}
}
