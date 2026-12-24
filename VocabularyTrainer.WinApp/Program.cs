using Microsoft.Extensions.DependencyInjection;
using Serilog;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinApp.AppStart;
using VocabularyTrainer.WinApp.Features.Login;
using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Preferences;
using VocabularyTrainer.WinApp.Shared;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp
{
	internal static class Program
	{
		[STAThread]
		static void Main()
		{
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
			Application.ThreadException += Application_ThreadException;
			AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

			// Before anything reads a text: several classes capture them in static fields.
			LanguagePreference.Apply();

			ApplicationConfiguration.Initialize();
			Application.SetColorMode(UiTheme.Theme == AppTheme.Daylight ? SystemColorMode.Classic : SystemColorMode.Dark);

			try
			{
				var services = DependencyResolver.ConstructServices();
				using var root = services.BuildServiceProvider(validateScopes: true);
				using var session = root.CreateScope();
				var serviceProvider = session.ServiceProvider;

				if (!SignIn(serviceProvider)) return;

				var mainForm = serviceProvider.GetRequiredService<MainForm>();
				_ = serviceProvider.GetRequiredService<MainFormPresenter>();

				Application.Run(mainForm);
			}
			catch (Exception ex)
			{
				Log.Fatal(ex, "Fatal error during application startup");
				Log.CloseAndFlush();
				MessageBox.Show(
					string.Format(Constants.StartupError, ex.Message),
					Constants.StartupErrorCaption,
					MessageBoxButtons.OK,
					MessageBoxIcon.Error);
			}
			finally
			{
				Log.CloseAndFlush();
			}
		}

		// Silent sign-in with the stored refresh token first; the login dialog only when that is not possible.
		private static bool SignIn(IServiceProvider serviceProvider)
		{
			var accountClient = serviceProvider.GetRequiredService<IAccountClient>();

			// Task.Run: no UI SynchronizationContext to deadlock on before the message loop starts.
			while (true)
			{
				var restored = Task.Run(accountClient.TryRestoreSessionAsync).GetAwaiter().GetResult();

				if (restored) return true;
				if (!accountClient.RestoreUnavailable) break;

				var choice = MessageBox.Show(
					Constants.RetryRestore,
					Constants.InfoCaption,
					MessageBoxButtons.RetryCancel,
					MessageBoxIcon.Warning
				);

				if (choice == DialogResult.Cancel) break;
			}

			return serviceProvider.GetRequiredService<LoginFormPresenter>().ShowModal(null);
		}

		private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
		{
			Log.Error(e.Exception, "Unhandled UI thread exception");
			ShowGlobalExceptionMessage(e.Exception);
		}

		private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
		{
			var ex = e.ExceptionObject as Exception;
			Log.Fatal(ex, "Unhandled AppDomain exception (terminating: {IsTerminating})", e.IsTerminating);
			Log.CloseAndFlush();
			ShowGlobalExceptionMessage(ex);
		}

		private static void ShowGlobalExceptionMessage(Exception? ex)
		{
			var message = Constants.GlobalError;
			if (ex is not null)
				message += $"\n\n{string.Format(Constants.ErrorDetails, ex.Message)}";

			MessageBox.Show(message, Constants.ApplicationErrorCaption, MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}
}
