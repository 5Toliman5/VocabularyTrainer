using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Desktop.Settings;

namespace VocabularyTrainer.Desktop.Presentation;

/// <summary>Which page is open in the signed-in session and how it looks.</summary>
public sealed partial class ShellViewModel(IAccountClient account, UiSettings settings) : ObservableObject, INavigation
{
	[ObservableProperty]
	private AppPage _page = AppPage.Training;

	public UiSettings Settings => settings;
	public string UserName => account.CurrentUser?.DisplayName ?? "";

	/// <summary>The theme or the language changed: the screens are built anew.</summary>
	public event Action? LookChanged;

	/// <summary>Only the cards look different: rebuilding every screen for that would flicker.</summary>
	public event Action? CardsChanged;

	public event Action<string?>? SignOutRequested;

	public void GoTo(AppPage page) => Page = page;

	public void SignedOut(string? reason = null) => SignOutRequested?.Invoke(reason);

	public void SetTheme(TableTheme theme)
	{
		if (settings.Theme == theme)
			return;

		settings.Theme = theme;
		LookChanged?.Invoke();
	}

	public void SetFace(CardFace face)
	{
		if (settings.Face == face)
			return;

		settings.Face = face;
		CardsChanged?.Invoke();
	}

	/// <summary>The back belongs to a deck; it can be chosen with its other settings and beside the faces.</summary>
	public void SetBack(int deck, CardBack back)
	{
		if (settings.DeckBack(deck) == back)
			return;

		settings.SetDeckBack(deck, back);
		CardsChanged?.Invoke();
	}

	public void SetLanguage(AppLanguage language)
	{
		if (CurrentLanguage(settings) == language)
			return;

		settings.Language = language;
		ApplyLanguage(settings);
		LookChanged?.Invoke();
	}

	/// <summary>Until the user picks one, the Windows display language decides.</summary>
	public static AppLanguage CurrentLanguage(UiSettings settings) => settings.Language
		?? CultureInfo.InstalledUICulture.TwoLetterISOLanguageName switch
		{
			"ru" => AppLanguage.Russian,
			"de" => AppLanguage.German,
			"es" => AppLanguage.Spanish,
			_ => AppLanguage.English,
		};

	public static void ApplyLanguage(UiSettings settings)
	{
		var culture = CultureInfo.GetCultureInfo(CurrentLanguage(settings) switch
		{
			AppLanguage.Russian => "ru-RU",
			AppLanguage.German => "de-DE",
			AppLanguage.Spanish => "es-ES",
			_ => "en-US",
		});
		CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
		CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
	}
}
