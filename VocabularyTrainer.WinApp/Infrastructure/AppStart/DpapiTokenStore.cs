using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using VocabularyTrainer.ApiClient.Auth;

namespace VocabularyTrainer.WinApp.Infrastructure.AppStart
{
	// The refresh token is encrypted with the Windows user's DPAPI key, so other accounts on the PC cannot read it.
	internal sealed class DpapiTokenStore : ITokenStore
	{
		private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("VocabularyTrainer.RefreshToken");

		private readonly ILogger<DpapiTokenStore> _logger;
		private readonly string _filePath;

		private static readonly string DefaultPath = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"VocabularyTrainer",
			"session.dat"
		);

		public DpapiTokenStore(ILogger<DpapiTokenStore> logger) : this(logger, DefaultPath)
		{
		}

		internal DpapiTokenStore(ILogger<DpapiTokenStore> logger, string filePath)
		{
			_logger = logger;
			_filePath = filePath;
		}

		public async ValueTask<IDisposable?> AcquireAsync(CancellationToken cancellationToken)
		{
			var started = Environment.TickCount64;

			while (true)
			{
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

					return File.Open(_filePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
				}
				catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
				{
					if (Environment.TickCount64 - started > 20000)
					{
						throw new TimeoutException("Another instance is still updating the saved session.", ex);
					}

					await Task.Delay(100, cancellationToken);
				}
				catch (Exception ex) when (IsStorageError(ex))
				{
					_logger.LogWarning(ex, "Local session storage unavailable");
					return null;
				}
			}
		}

		public string? Load()
		{
			if (!File.Exists(_filePath)) return null;

			try
			{
				var protectedBytes = File.ReadAllBytes(_filePath);
				var bytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
				return Encoding.UTF8.GetString(bytes);
			}
			catch (Exception ex) when (IsStorageError(ex))
			{
				_logger.LogWarning(ex, "Stored session could not be read");
				return null;
			}
		}

		public void Save(string refreshToken)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

				var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(refreshToken), Entropy, DataProtectionScope.CurrentUser);

				// Write-then-rename so another instance reading concurrently never sees a half-written file.
				var tempPath = _filePath + ".tmp";
				File.WriteAllBytes(tempPath, bytes);
				File.Move(tempPath, _filePath, overwrite: true);
			}
			catch (Exception ex) when (IsStorageError(ex))
			{
				_logger.LogWarning(ex, "Session could not be saved. Sign-in will be required after restart.");
				Clear();
			}
		}

		public void Clear()
		{
			try
			{
				File.Delete(_filePath);
			}
			catch (Exception ex) when (IsStorageError(ex))
			{
				_logger.LogWarning(ex, "Stored session could not be deleted");
			}
		}

		private static bool IsStorageError(Exception exception) =>
			exception is IOException or UnauthorizedAccessException or CryptographicException;
	}
}
