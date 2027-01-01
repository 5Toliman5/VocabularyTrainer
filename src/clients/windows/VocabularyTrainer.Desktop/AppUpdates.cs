using Velopack;
using Velopack.Sources;
using VocabularyTrainer.Presentation;

namespace VocabularyTrainer.Desktop;

/// <summary>New versions of an installed copy. A build that was not installed by the setup never asks.</summary>
internal sealed class AppUpdates
{
	private readonly UpdateManager _manager;
	private readonly IErrorLog _log;
	private VelopackAsset? _ready;

	private AppUpdates(UpdateManager manager, IErrorLog log)
	{
		_manager = manager;
		_log = log;
	}

	/// <param name="source">A GitHub repository, or an address or folder that holds the release files.</param>
	public static AppUpdates? From(string? source, IErrorLog log)
	{
		if (string.IsNullOrWhiteSpace(source))
			return null;

		var manager = source.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)
			? new UpdateManager(new GithubSource(source, null, false))
			: new UpdateManager(source);
		return manager.IsInstalled ? new AppUpdates(manager, log) : null;
	}

	/// <summary>True when a newer version is downloaded and waits for the application to close.</summary>
	public async Task<bool> DownloadAsync()
	{
		try
		{
			var update = await _manager.CheckForUpdatesAsync();
			if (update is null)
				return false;

			await _manager.DownloadUpdatesAsync(update);
			_ready = update.TargetFullRelease;
			return true;
		}
		catch (Exception ex)
		{
			// No network or no release yet: the application works on, and the next start asks again.
			_log.Write(ex);
			return false;
		}
	}

	/// <summary>Installs what was downloaded once this process has ended.</summary>
	public void ApplyOnExit()
	{
		if (_ready is not null)
			_manager.WaitExitThenApplyUpdates(_ready, silent: true, restart: false);
	}
}
