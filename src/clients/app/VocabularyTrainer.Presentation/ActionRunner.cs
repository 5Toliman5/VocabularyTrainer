using VocabularyTrainer.Client.Core.Services;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public static class ServerFailures
{
	/// <summary>No answer, or an answer that says to come back later: worth another try.</summary>
	public static bool IsTemporary(Exception exception) =>
		ApiFailures.IsUnreachable(exception) || exception is TimeoutException or HttpRequestException
		{
			StatusCode: HttpStatusCode.TooManyRequests or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout,
		};
}

/// <summary>One user action at a time, with one way of reporting failures.</summary>
public sealed partial class ActionRunner(IDialogs dialogs, INavigation navigation) : ObservableObject
{
	[ObservableProperty]
	private bool _isBusy;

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
			ErrorLog.Write(ex);
			dialogs.ShowError(LocalDataMessages.Of(ex));
		}
		catch (SessionExpiredException)
		{
			navigation.SignedOut(Strings.SessionExpired);
		}
		catch (Exception ex) when (ServerFailures.IsTemporary(ex))
		{
			dialogs.ShowError(Strings.ServerUnavailable);
		}
		catch (Exception ex)
		{
			ErrorLog.Write(ex);
			dialogs.ShowError(string.Format(Strings.UnexpectedError, ex.Message));
		}
	}
}
