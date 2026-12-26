using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using Common;
using Common.Wrappers;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop.Resources;

namespace VocabularyTrainer.Desktop.Presentation;

/// <summary>A note a demo build shows on the sign-in screen; a real client registers none.</summary>
public interface IDemoHint
{
	string Text { get; }
}

/// <summary>Questions and messages the screens put to the user. Implemented by the window.</summary>
public interface IDialogs
{
	Task<bool> ConfirmAsync(string title, string message, string action);

	/// <summary>Like <see cref="ConfirmAsync"/>, with a "do not ask again" tick.</summary>
	Task<(bool Confirmed, bool Skip)> ConfirmSkippableAsync(string title, string message, string action);

	void ShowError(string message);
	void ShowInfo(string message);
}

public enum AppPage { Training, Decks, Words, Appearance, Account }

public interface INavigation
{
	void GoTo(AppPage page);

	/// <summary>Back to the sign-in screen with everything of the last user forgotten.</summary>
	/// <param name="reason">Shown there; null when the user asked to sign out.</param>
	void SignedOut(string? reason = null);
}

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
			await action();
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
		finally
		{
			IsBusy = false;
		}

		return true;
	}
}

/// <summary>The deck list the screens share.</summary>
public sealed partial class DeckCatalog(IDictionariesClient client) : ObservableObject
{
	[ObservableProperty]
	private IReadOnlyList<DictionaryDto> _decks = [];

	public DictionaryDto? Find(int? id) => Decks.FirstOrDefault(deck => deck.Id == id);

	public async Task RefreshAsync() => Decks = await client.GetAllAsync();
}

public static class Messages
{
	/// <summary>The text shown for a failed result: known codes get the client's own wording.</summary>
	public static string Of(IResult result) => result.ErrorCode switch
	{
		ErrorCodes.Dictionary.NotFound => Strings.DeckNotFound,
		ErrorCodes.Dictionary.AlreadyExists => Strings.DuplicateDictionaryName,
		ErrorCodes.Dictionary.LastRemaining => Strings.CannotDeleteLastDictionary,
		ErrorCodes.Word.AlreadyExists => Strings.DuplicateWord,
		ErrorCodes.Word.Stale => Strings.StaleWord,
		ErrorCodes.Word.NotFound => Strings.MissingWord,
		ErrorCodes.Training.InvalidGrade => Strings.UnsupportedDeckGrade,
		ErrorCodes.Training.UndoUnavailable => Strings.UndoUnavailable,
		_ => result.ErrorMessage,
	};
}

/// <summary>Everything that differs per training algorithm: a new algorithm is one more entry here.</summary>
public sealed record AlgorithmPresentation(string Code, Func<string> Name, Func<string> HelpTitle, Func<string> HelpText, string? Schedules = null)
{
	public static IReadOnlyList<AlgorithmPresentation> All { get; } =
	[
		new(AlgorithmCodes.WeightBased, () => Strings.TrainingAlgorithmWeight, () => Strings.TrainingHelpWeightTitle, () => Strings.TrainingHelpWeight),
		new(AlgorithmCodes.Sm2, () => Strings.TrainingAlgorithmSm2, () => Strings.TrainingHelpSm2Title, () => Strings.TrainingHelpSm2, "due"),
	];

	/// <summary>Algorithms that put cards off until a date, which also makes early practice possible.</summary>
	public bool HasSchedule => Schedules is not null;

	public static AlgorithmPresentation? Find(string? code) =>
		All.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));

	public static string GradeName(ReviewGrade grade, string? code) => grade switch
	{
		ReviewGrade.Again => code == AlgorithmCodes.Sm2 ? Strings.AgainGrade : Strings.DontRememberGrade,
		ReviewGrade.Hard => Strings.HardGrade,
		ReviewGrade.Good => code == AlgorithmCodes.Sm2 ? Strings.GoodGrade : Strings.RememberGrade,
		_ => Strings.EasyGrade,
	};
}
