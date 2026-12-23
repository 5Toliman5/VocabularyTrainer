using Microsoft.Extensions.DependencyInjection;
using Serilog;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinApp.Infrastructure.AppStart;
using VocabularyTrainer.WinApp.Presenter.Login;
using VocabularyTrainer.WinApp.Presenter.Main;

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

			ApplicationConfiguration.Initialize();
			Application.SetColorMode(View.UiTheme.Theme == View.AppTheme.Daylight ? SystemColorMode.Classic : SystemColorMode.Dark);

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
					$"Failed to start the application.\n\nDetails: {ex.Message}",
					"Startup Error",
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
					Infrastructure.Constants.RetryRestore,
					Infrastructure.Constants.InfoCaption,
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
			var message = "An unexpected error occurred. Please try reloading the application.";
			if (ex is not null)
				message += $"\n\nDetails: {ex.Message}";

			MessageBox.Show(message, "Application Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}
}
