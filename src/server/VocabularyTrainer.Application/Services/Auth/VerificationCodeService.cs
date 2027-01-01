using VocabularyTrainer.Application.Resources;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Common;
using Common.Wrappers;
using Microsoft.Extensions.Options;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Auth
{
	public class VerificationCodeService : IVerificationCodeService
	{

		private readonly IVerificationCodeRepository _repository;
		private readonly IReadOnlyDictionary<string, IVerificationCodeSender> _senders;
		private readonly AuthOptions _options;

		public VerificationCodeService(
			IVerificationCodeRepository repository,
			IEnumerable<IVerificationCodeSender> senders,
			IOptions<AuthOptions> options)
		{
			_repository = repository;
			_senders = senders.ToDictionary(s => s.Channel, StringComparer.Ordinal);
			_options = options.Value;
		}

		public bool IsChannelSupported(string channel) => channel is not null && _senders.ContainsKey(channel);

		public async Task<Result> SendAsync(string channel, string target, VerificationPurpose purpose, int? userId = null)
		{
			if (channel is null || !_senders.TryGetValue(channel, out var sender))
			{
				return Result.Failure(string.Format(Messages.UnsupportedChannel, channel), ResultErrorKind.Validation);
			}

			var now = DateTime.UtcNow;
			var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

			var record = new NewVerificationCode(
				channel,
				target,
				purpose,
				HashCode(channel, target, purpose, code, userId),
				now,
				now + _options.VerificationCodeLifetime
			);

			var codeId = await _repository.TryReserveAsync(
				record,
				_options.VerificationCodeResendCooldown,
				_options.VerificationCodesPerHour
			);

			if (codeId is null)
			{
				return Result.Failure(
					Messages.TooManyCodes,
					ResultErrorKind.TooManyRequests,
					ErrorCodes.Auth.CodeRateLimited
				);
			}

			try
			{
				await sender.SendAsync(target, code, purpose, _options.VerificationCodeLifetime);
			}
			catch
			{
				// An undelivered code must not trigger the resend cooldown or count toward the hourly cap.
				await _repository.DeleteAsync(codeId.Value);
				throw;
			}

			return Result.Success();
		}

		public async Task<Result> VerifyAsync(string channel, string target, VerificationPurpose purpose, string code, int? userId = null)
		{
			if (string.IsNullOrWhiteSpace(code))
			{
				return Result.Failure(Messages.CodeRequired, ResultErrorKind.Validation);
			}

			var latest = await _repository.GetLatestAsync(channel, target, purpose);

			if (latest is null || latest.ConsumedAt is not null || latest.ExpiresAt <= DateTime.UtcNow)
			{
				return Result.Failure(Messages.InvalidCode, ResultErrorKind.Validation);
			}

			if (latest.AttemptCount >= _options.VerificationCodeMaxAttempts)
			{
				return Result.Failure(Messages.TooManyAttempts, ResultErrorKind.TooManyRequests);
			}

			var actualHash = HashCode(channel, target, purpose, code.Trim(), userId);

			if (!CryptographicOperations.FixedTimeEquals(actualHash, latest.CodeHash))
			{
				await _repository.IncrementAttemptsAsync(latest.Id, _options.VerificationCodeMaxAttempts);
				return Result.Failure(Messages.InvalidCode, ResultErrorKind.Validation);
			}

			if (!await _repository.ConsumeAsync(latest.Id, _options.VerificationCodeMaxAttempts))
			{
				return Result.Failure(Messages.InvalidCode, ResultErrorKind.Validation);
			}

			return Result.Success();
		}

		// Binding the hash to channel/target/purpose stops a code issued for one flow from being replayed in another.
		private static byte[] HashCode(string channel, string target, VerificationPurpose purpose, string code, int? userId)
		{
			// Codes of a signed-in account are bound to it as well.
			var input = purpose is VerificationPurpose.LinkIdentity or VerificationPurpose.DeleteAccount
				? FormattableString.Invariant($"{channel}:{target}:{purpose}:{userId!.Value}:{code}")
				: $"{channel}:{target}:{purpose}:{code}";

			return SHA256.HashData(Encoding.UTF8.GetBytes(input));
		}
	}
}
