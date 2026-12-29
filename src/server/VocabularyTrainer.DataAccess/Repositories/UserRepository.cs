using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	internal sealed class UserRepository(IVocabularyTrainerDbContext dbContext, ISqlDialect dialect) : IUserRepository
	{
		public async Task<UserModel?> GetByIdAsync(int userId)
		{
			try
			{
				return await dbContext.Users
					.AsNoTracking()
					.Where(u => u.Id == userId)
					.Select(u => new UserModel(u.Id, u.DisplayName))
					.SingleOrDefaultAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve user from the database.", ex);
			}
		}

		public async Task<UserCredentials?> GetCredentialsByIdAsync(int userId)
		{
			try
			{
				return await dbContext.Users
					.AsNoTracking()
					.Where(u => u.Id == userId)
					.Select(u => new UserCredentials(u.Id, u.DisplayName, u.PasswordHash, u.IsBlocked))
					.SingleOrDefaultAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve user from the database.", ex);
			}
		}

		public async Task<UserCredentials?> GetCredentialsByIdentityAsync(string provider, string providerKey)
		{
			try
			{
				return await dbContext.UserIdentities
					.AsNoTracking()
					.Where(i => i.Provider == provider && i.ProviderKey == providerKey)
					.Select(i => new UserCredentials(i.User.Id, i.User.DisplayName, i.User.PasswordHash, i.User.IsBlocked))
					.SingleOrDefaultAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to retrieve user from the database.", ex);
			}
		}

		public async Task<int> CreateWithIdentityAsync(string displayName, string? passwordHash, string provider, string providerKey)
		{
			var now = DateTime.UtcNow;

			var identity = new UserIdentity
			{
				Provider = provider,
				ProviderKey = providerKey,
				CreatedAt = now,
				LastLoginAt = now,
			};

			var user = new User
			{
				DisplayName = displayName,
				PasswordHash = passwordHash,
				CreatedAt = now,
				Identities = [identity],
			};

			try
			{
				dbContext.Users.Add(user);
				await dbContext.SaveChangesAsync();
				return user.Id;
			}
			catch (DbUpdateException ex) when (dialect.IsUniqueViolation(ex))
			{
				throw new DuplicateKeyException("This sign-in identity is already registered.", ex);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to create user in the database.", ex);
			}
		}

		public async Task UpdatePasswordHashAsync(int userId, string passwordHash)
		{
			try
			{
				await dbContext.Users
					.Where(u => u.Id == userId)
					.ExecuteUpdateAsync(setters => setters.SetProperty(u => u.PasswordHash, passwordHash));
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to update user password in the database.", ex);
			}
		}

		public async Task ReplacePasswordAsync(int userId, string passwordHash, int? keepSessionId)
		{
			try
			{
				await using var transaction = await dbContext.Database.BeginTransactionAsync();

				await UpdatePasswordHashAsync(userId, passwordHash);

				var sessions = dbContext.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null);

				if (keepSessionId.HasValue) sessions = sessions.Where(t => t.Id != keepSessionId.Value);

				await sessions.ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, DateTime.UtcNow));
				await transaction.CommitAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to update password and sessions.", ex);
			}
		}

		public async Task<int> UpdateDisplayNameAsync(int userId, string displayName)
		{
			try
			{
				return await dbContext.Users
					.Where(u => u.Id == userId)
					.ExecuteUpdateAsync(setters => setters.SetProperty(u => u.DisplayName, displayName));
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to update user name in the database.", ex);
			}
		}

		public async Task DeleteAsync(int userId)
		{
			try
			{
				await using var transaction = await dbContext.Database.BeginTransactionAsync();

				var targets = dbContext.UserIdentities.Where(i => i.UserId == userId);
				await dbContext.VerificationCodes
					.Where(c => targets.Any(i => i.Provider == c.Channel && i.ProviderKey == c.Target))
					.ExecuteDeleteAsync();

				// These do not cascade from the user. What hangs on a word goes with the word.
				await dbContext.TrainingReviews.Where(r => r.UserId == userId).ExecuteDeleteAsync();
				await dbContext.Words.Where(w => w.UserId == userId).ExecuteDeleteAsync();
				await dbContext.Dictionaries.Where(d => d.UserId == userId).ExecuteDeleteAsync();

				// Identities and sessions cascade.
				await dbContext.Users.Where(u => u.Id == userId).ExecuteDeleteAsync();
				await transaction.CommitAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to delete the account.", ex);
			}
		}
	}
}
