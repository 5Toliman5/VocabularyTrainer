using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Desktop.Presentation;

namespace VocabularyTrainer.Desktop.Session;

/// <summary>The refresh token, encrypted with the DPAPI key of the Windows user.</summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiTokenStore(string filePath) : ITokenStore
{
	private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("VocabularyTrainer.Desktop.RefreshToken");

	/// <summary>One file per server, so that a token is never sent to another one.</summary>
	public static string PathFor(Uri server)
	{
		var hash = SHA256.HashData(Encoding.UTF8.GetBytes(server.AbsoluteUri.ToLowerInvariant()));
		return Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"VocabularyTrainer.Desktop",
			$"session-{Convert.ToHexStringLower(hash)[..12]}.dat"
		);
	}

	// Held across load, rotation and save: two instances must not spend the same refresh token.
	public async ValueTask<IDisposable?> AcquireAsync(CancellationToken cancellationToken)
	{
		var started = Environment.TickCount64;
		while (true)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
				return File.Open(filePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
			}
			catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
			{
				if (Environment.TickCount64 - started > 20000)
					throw new TimeoutException("Another instance is still updating the saved session.", ex);

				await Task.Delay(100, cancellationToken);
			}
			catch (Exception ex) when (IsStorageError(ex))
			{
				ErrorLog.Write(ex);
				return null;
			}
		}
	}

	public string? Load()
	{
		if (!File.Exists(filePath))
			return null;

		try
		{
			var bytes = ProtectedData.Unprotect(File.ReadAllBytes(filePath), Entropy, DataProtectionScope.CurrentUser);
			return Encoding.UTF8.GetString(bytes);
		}
		catch (Exception ex) when (IsStorageError(ex))
		{
			ErrorLog.Write(ex);
			return null;
		}
	}

	public void Save(string refreshToken)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
			var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(refreshToken), Entropy, DataProtectionScope.CurrentUser);

			// Write, then rename: another instance never reads half a file.
			var temporary = filePath + ".tmp";
			File.WriteAllBytes(temporary, bytes);
			File.Move(temporary, filePath, overwrite: true);
		}
		catch (Exception ex) when (IsStorageError(ex))
		{
			// Signing in again after a restart is better than keeping the spent token.
			ErrorLog.Write(ex);
			Clear();
		}
	}

	public void Clear()
	{
		try
		{
			File.Delete(filePath);
		}
		catch (Exception ex) when (IsStorageError(ex))
		{
			ErrorLog.Write(ex);
		}
	}

	private static bool IsStorageError(Exception exception) =>
		exception is IOException or UnauthorizedAccessException or CryptographicException;
}
