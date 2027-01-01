using VocabularyTrainer.Application.Resources;
using VocabularyTrainer.Application.Abstractions;
using Common.Wrappers;
using VocabularyTrainer.Application.Services.Auth;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services
{
	public class UserService(
		IUserRepository userRepository,
		IUserIdentityRepository identityRepository,
		IVerificationCodeService verificationCodeService) : IApiUserService
	{
		public async Task<Result<UserModel>> GetByIdAsync(int userId)
		{
			var user = await userRepository.GetByIdAsync(userId);

			return user is not null
				? Result<UserModel>.Success(user)
				: Result<UserModel>.Failure(string.Format(Messages.UserNotFound, userId), ResultErrorKind.NotFound);
		}

		public async Task<Result<UserModel>> UpdateDisplayNameAsync(int userId, string displayName)
		{
			var validation = AuthValidation.ValidateDisplayName(displayName);

			if (!validation.Successful)
			{
				return Result<UserModel>.Failure(validation);
			}

			var trimmed = displayName.Trim();
			var updated = await userRepository.UpdateDisplayNameAsync(userId, trimmed);

			return updated > 0
				? Result<UserModel>.Success(new UserModel(userId, trimmed))
				: Result<UserModel>.Failure(string.Format(Messages.UserNotFound, userId), ResultErrorKind.NotFound);
		}

		public Task<List<UserIdentityDto>> GetIdentitiesAsync(int userId) => identityRepository.GetByUserAsync(userId);

		public async Task<Result> SendLinkCodeAsync(int userId, string channel, string target)
		{
			if (!verificationCodeService.IsChannelSupported(channel))
			{
				return Result.Failure(string.Format(Messages.UnsupportedChannel, channel), ResultErrorKind.Validation);
			}

			if (!LoginNormalizer.TryNormalize(channel, target, out var normalized))
			{
				return AuthValidation.InvalidTarget(channel);
			}

			if (await identityRepository.ExistsAsync(channel, normalized))
			{
				return Result.Failure(string.Format(Messages.AlreadyLinked, channel), ResultErrorKind.Conflict);
			}

			return await verificationCodeService.SendAsync(channel, normalized, VerificationPurpose.LinkIdentity, userId);
		}

		public async Task<Result<UserIdentityDto>> LinkIdentityAsync(LinkIdentityRequest request)
		{
			if (!LoginNormalizer.TryNormalize(request.Channel, request.Target, out var normalized))
			{
				return Result<UserIdentityDto>.Failure(AuthValidation.InvalidTarget(request.Channel));
			}

			var codeCheck = await verificationCodeService.VerifyAsync(
				request.Channel,
				normalized,
				VerificationPurpose.LinkIdentity,
				request.Code,
				request.UserId
			);

			if (!codeCheck.Successful)
			{
				return Result<UserIdentityDto>.Failure(codeCheck);
			}

			int identityId;

			try
			{
				identityId = await identityRepository.AddAsync(request.UserId, request.Channel, normalized);
			}
			catch (DuplicateKeyException)
			{
				return Result<UserIdentityDto>.Failure(string.Format(Messages.AlreadyLinked, request.Channel), ResultErrorKind.Conflict);
			}

			var identity = new UserIdentityDto(identityId, request.Channel, normalized, DateTime.UtcNow, null);
			return Result<UserIdentityDto>.Success(identity);
		}

		public async Task<Result> UnlinkIdentityAsync(int userId, int identityId)
		{
			var identities = await identityRepository.GetByUserAsync(userId);

			if (identities.All(i => i.Id != identityId))
			{
				return Result.Failure(Messages.IdentityNotFound, ResultErrorKind.NotFound);
			}

			var deleted = await identityRepository.DeleteUnlessLastAsync(identityId, userId);

			return deleted > 0
				? Result.Success()
				: Result.Failure(Messages.LastIdentity, ResultErrorKind.Validation);
		}
	}
}
