using Microsoft.Extensions.DependencyInjection;
using Serilog;
using VocabularyTrainer.WinForms.AppStart;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Preferences;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms
{
	// Inside the namespace: VocabularyTrainer.Application, which the local client brings, would win otherwise.
	using Application = System.Windows.Forms.Application;

	internal static class Program
	{
		[STAThread]
		static void Main(string[] args)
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
				var services = DependencyResolver.ConstructServices(DataFolder.From(args));
				using var root = services.BuildServiceProvider(validateScopes: true);
				using var session = root.CreateScope();
				var serviceProvider = session.ServiceProvider;

				if (!serviceProvider.GetRequiredService<LocalStartup>().Open()) return;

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
