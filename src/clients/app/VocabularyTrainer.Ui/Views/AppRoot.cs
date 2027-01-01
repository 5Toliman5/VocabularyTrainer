using VocabularyTrainer.Client.Core.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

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

	/// <summary>The sign-in screen, when it is the one shown.</summary>
	public SignInViewModel? SignIn => Children.OfType<SignInView>().FirstOrDefault()?.Model;

	public CasinoTable? Table => Children.OfType<ShellView>().FirstOrDefault()?.Table;

	// The account lives in the scope, so one scope serves it from restoring or signing in until signing out.
	public async Task StartAsync()
	{
		var services = NewScope();
		Children.Clear();
		Children.Add(Cloth());
		var account = services.GetRequiredService<IAccountClient>();
		try
		{
			if (await account.TryRestoreSessionAsync())
			{
				ShowSession(services);
				return;
			}

			var model = ShowSignIn(services);
			if (account.RestoreUnavailable)
				model.OfferRestore(Strings.ServerUnavailable);
		}
		catch (LocalDataException ex)
		{
			services.GetRequiredService<IErrorLog>().Write(ex);
			Children.Clear();
			Children.AddRange([Cloth(), new LocalFailureView(services.GetRequiredService<DataViewModel>(), LocalDataMessages.Of(ex)), services.GetRequiredService<DialogHost>()]);
		}
		catch (Exception ex)
		{
			// Something else answers at the address, or the saved session cannot be used now.
			services.GetRequiredService<IErrorLog>().Write(ex);
			ShowSignIn(services).OfferRestore(string.Format(Strings.UnexpectedError, ex.Message));
		}
	}

	/// <summary>Ends the session for good, when the application starts anew over other data.</summary>
	public void Close()
	{
		if (_scope is null)
			return;

		_scope.ServiceProvider.GetRequiredService<DialogHost>().Dismiss();
		Children.Clear();
		_scope.Dispose();
		_scope = null;
	}

	private void ShowSession(IServiceProvider services)
	{
		var shell = services.GetRequiredService<ShellViewModel>();
		var scope = _scope;
		// Several requests may learn at once that the session is over; only the current one counts.
		shell.SignOutRequested += reason => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
		{
			if (_scope == scope)
				SignOut(reason);
		});
		var view = new ShellView(services, _animator);
		var dialogs = services.GetRequiredService<DialogHost>();
		Children.Clear();
		Children.AddRange([view, dialogs]);
		_ = SyncRemindersAsync(services);
	}

	// Beside the screens: the settings may have been changed on another device, and a failure says nothing to the user.
	private static async Task SyncRemindersAsync(IServiceProvider services)
	{
		if (services.GetService<Reminders>() is not { } reminders)
			return;

		try
		{
			await reminders.SyncAsync();
		}
		catch (Exception ex)
		{
			services.GetRequiredService<IErrorLog>().Write(ex);
		}
	}

	private void SignOut(string? reason)
	{
		_scope!.ServiceProvider.GetRequiredService<DialogHost>().Dismiss();
		_scope.ServiceProvider.GetService<IReminderPlatform>()?.Cancel();
		var model = ShowSignIn(NewScope());
		model.Error = reason ?? "";
	}

	private SignInViewModel ShowSignIn(IServiceProvider services)
	{
		var model = ActivatorUtilities.CreateInstance<SignInViewModel>(services, (Action)(() => ShowSession(services)));
		var dialogs = services.GetRequiredService<DialogHost>();
		Children.Clear();
		Children.AddRange([Cloth(), new SignInView(model), dialogs]);
		return model;
	}

	private static Image Cloth()
	{
		var cloth = Art.Picture(Look.Current.Table, double.NaN, double.NaN);
		cloth.Stretch = Stretch.UniformToFill;
		return cloth;
	}

	private IServiceProvider NewScope()
	{
		var old = _scope;
		_scope = _root.CreateScope();
		if (old is not null)
			Avalonia.Threading.Dispatcher.UIThread.Post(old.Dispose);
		return _scope.ServiceProvider;
	}
}
