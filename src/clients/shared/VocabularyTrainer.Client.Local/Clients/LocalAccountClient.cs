using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.Client.Local.Clients
{
	// There is nothing to sign in to: the user is there as soon as the database is.
	internal sealed class LocalAccountClient(LocalSession session) : IAccountClient
	{
		public UserModel? CurrentUser => session.User;

		public bool RestoreUnavailable => false;

		public async Task<bool> TryRestoreSessionAsync()
		{
			await session.ReadyAsync();

			return true;
		}

		public Task<Result> LoginAsync(string login, string password) => throw NoAccounts();

		public Task<Result> LoginExternalAsync(string provider, string credential, string? displayNameHint = null) => throw NoAccounts();

		public Task<Result> SendRegistrationCodeAsync(string email) => throw NoAccounts();

		public Task<Result> RegisterAsync(string email, string code, string password, string displayName) => throw NoAccounts();

		public Task<Result> SendPasswordResetCodeAsync(string email) => throw NoAccounts();

		public Task<Result> ResetPasswordAsync(string email, string code, string newPassword) => throw NoAccounts();

		public Task LogoutAsync() => Task.CompletedTask;

		private static NotSupportedException NoAccounts() => new("The local mode has no accounts.");
	}
}
