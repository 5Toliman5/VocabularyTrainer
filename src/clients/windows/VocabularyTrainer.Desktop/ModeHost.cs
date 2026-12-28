using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop;

/// <summary>Holds the application over one source of words and starts it anew over another.</summary>
internal sealed class ModeHost(UiSettings settings, Animator animator, bool canUseServer, Func<bool, IDataSource, ServiceProvider> build)
	: Panel, IDataSource
{
	private ServiceProvider? _services;
	private AppRoot? _root;

	public AppRoot Root => _root ?? throw new InvalidOperationException("The application has not started.");

	public bool CanUseServer => canUseServer;

	/// <summary>The last start, so that it can be waited for.</summary>
	public Task Starting { get; private set; } = Task.CompletedTask;

	public Task StartAsync()
	{
		// Set here, outside an async method, so that it stays with the calling thread.
		ShellViewModel.ApplyLanguage(settings);
		return Starting = ShowAsync(settings.LocalMode || !canUseServer, null);
	}

	// Asked from inside the screens that are about to be torn down, so it waits until they have returned.
	public void Open(bool local, string? note = null)
	{
		var started = new TaskCompletionSource();
		Starting = started.Task;
		Dispatcher.UIThread.Post(async () =>
		{
			try
			{
				await ShowAsync(local || !canUseServer, note);
			}
			finally
			{
				started.SetResult();
			}
		});
	}

	public void Close()
	{
		_root?.Close();
		_services?.Dispose();
		_root = null;
		_services = null;
	}

	private async Task ShowAsync(bool local, string? note)
	{
		// The old database is let go of before the new one is opened.
		Close();
		settings.LocalMode = local;
		_services = build(local, this);
		_root = new AppRoot(_services, animator);
		Children.Clear();
		Children.Add(_root);
		var root = _root;
		await root.StartAsync();
		if (note is not null && root == _root)
			root.Session.GetRequiredService<IDialogs>().ShowInfo(note);
	}
}
