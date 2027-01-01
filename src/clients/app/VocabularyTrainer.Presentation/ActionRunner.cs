using VocabularyTrainer.Client.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

/// <summary>One user action at a time, with one way of reporting failures.</summary>
public sealed partial class ActionRunner(IDialogs dialogs, INavigation navigation, IErrorLog log, IClientFailures failures) : ObservableObject
{
	[ObservableProperty]
	private bool _isBusy;

	public void Log(Exception exception) => log.Write(exception);

	public bool IsTemporary(Exception exception) => failures.IsTemporary(exception);

	public bool IsRequestFailure(Exception exception) => failures.IsRequestFailure(exception);

	/// <summary>False when another action was running and this one was ignored.</summary>
	public async Task<bool> RunAsync(Func<Task> action)
	{
		if (IsBusy)
			return false;

		IsBusy = true;
		try
		{
			await ReportAsync(action);
		}
		finally
		{
			IsBusy = false;
		}

		return true;
	}

	/// <summary>For what happens beside the user's actions and must not hold them up.</summary>
	public async Task ReportAsync(Func<Task> action)
	{
		try
		{
			await action();
		}
		catch (LocalDataException ex)
		{
			log.Write(ex);
			dialogs.ShowError(LocalDataMessages.Of(ex));
		}
		catch (SessionExpiredException)
		{
			navigation.SignedOut(Strings.SessionExpired);
		}
		catch (Exception ex) when (failures.IsTemporary(ex))
		{
			dialogs.ShowError(Strings.ServerUnavailable);
		}
		catch (Exception ex)
		{
			log.Write(ex);
			dialogs.ShowError(string.Format(Strings.UnexpectedError, ex.Message));
		}
	}
}
