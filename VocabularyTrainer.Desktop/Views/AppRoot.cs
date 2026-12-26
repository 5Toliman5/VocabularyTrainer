using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>The content of the window: the sign-in screen or a signed-in session, each in a scope of its own.</summary>
public sealed class AppRoot : Panel
{
	private readonly IServiceProvider _root;
	private readonly Animator _animator;
	private IServiceScope? _scope;

	public AppRoot(IServiceProvider root, Animator animator)
	{
		_root = root;
		_animator = animator;
		var settings = root.GetRequiredService<UiSettings>();
		ShellViewModel.ApplyLanguage(settings);
		Look.Apply(Application.Current!, settings.Theme);
	}

	/// <summary>The services of the current session.</summary>
	public IServiceProvider Session => _scope!.ServiceProvider;

	public CasinoTable? Table => Children.OfType<ShellView>().FirstOrDefault()?.Table;

	public async Task StartAsync()
	{
		var account = _root.GetRequiredService<IAccountClient>();
		if (await account.TryRestoreSessionAsync())
		{
			ShowSession();
			return;
		}

		ShowSignIn();
		if (account.RestoreUnavailable)
			Session.GetRequiredService<IDialogs>().ShowError(Strings.ServerUnavailable);
	}

	private void ShowSession()
	{
		var services = NewScope();
		var shell = services.GetRequiredService<ShellViewModel>();
		shell.SignOutRequested += () => Avalonia.Threading.Dispatcher.UIThread.Post(ShowSignIn);
		var view = new ShellView(services, _animator);
		var dialogs = services.GetRequiredService<DialogHost>();
		Children.Clear();
		Children.AddRange([view, dialogs]);
	}

	private void ShowSignIn()
	{
		var messages = _scope?.ServiceProvider.GetRequiredService<DialogHost>();
		messages?.Dismiss();
		var services = NewScope();
		var model = ActivatorUtilities.CreateInstance<SignInViewModel>(services, (Action)ShowSession);
		var cloth = Art.Picture(Look.Current.Table, double.NaN, double.NaN);
		cloth.Stretch = Stretch.UniformToFill;
		var dialogs = services.GetRequiredService<DialogHost>();
		Children.Clear();
		Children.AddRange([cloth, new SignInView(model), dialogs]);
	}

	private IServiceProvider NewScope()
	{
		// The old dialogs stay alive until replaced, so the reason for signing out is not lost.
		var old = _scope;
		_scope = _root.CreateScope();
		if (old is not null)
			Avalonia.Threading.Dispatcher.UIThread.Post(old.Dispose);
		return _scope.ServiceProvider;
	}
}
