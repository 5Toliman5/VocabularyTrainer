using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Common;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Ui.Views;

internal sealed class AccountView : ScreenView
{
	private readonly AccountViewModel _model;
	private readonly StackPanel _identities = new() { Spacing = 8 };

	public AccountView(AccountViewModel model, ShellViewModel shell)
	{
		_model = model;
		Watch(model);

		var profile = Card(Strings.PersonNameLabel,
			Widgets.Muted(string.Format(Strings.DisplayNameHint, ValidationLimits.DisplayNameLength), wrap: true),
			Widgets.Tip(Widgets.Input(model, nameof(AccountViewModel.DisplayName), null, ValidationLimits.DisplayNameLength), string.Format(Strings.DisplayNameHint, ValidationLimits.DisplayNameLength)),
			Right(Widgets.Tip(Widgets.Button(Strings.Save, () => _ = model.SaveNameAsync(), ButtonKind.Primary), Strings.SaveNameHint)));

		var password = Card(Strings.ChangePassword,
			Widgets.Muted(Strings.PasswordDescription, wrap: true),
			Widgets.Field(Strings.CurrentPassword, Widgets.Tip(Widgets.Password(model, nameof(AccountViewModel.CurrentPassword)), Strings.CurrentPasswordHint)),
			Widgets.Field(Strings.NewPassword, Widgets.Tip(Widgets.Password(model, nameof(AccountViewModel.NewPassword)), Strings.PasswordRuleHint)),
			Widgets.Field(Strings.ConfirmPassword, Widgets.Tip(Widgets.Password(model, nameof(AccountViewModel.NewPasswordAgain)), Strings.RepeatNewPasswordHint)),
			Right(Widgets.Tip(Widgets.Button(Strings.ChangePassword, () => _ = model.ChangePasswordAsync(), ButtonKind.Primary), Strings.ChangePasswordHint)));

		var methods = Card(Strings.SignInMethods,
			Widgets.Tip(_identities, Strings.IdentitiesHint),
			Widgets.Field(Strings.NewEmail, Widgets.Tip(Widgets.Input(model, nameof(AccountViewModel.LinkEmail), Strings.EmailLabel), Strings.AddEmailHint)),
			Right(Widgets.Tip(Widgets.Button(Strings.SendCode, () => _ = model.SendLinkCodeAsync()), Strings.SendCodeHint)),
			Widgets.Field(Strings.CodeLabel, Widgets.Tip(Widgets.Input(model, nameof(AccountViewModel.LinkCode), null, 12), Strings.CodeFromEmailHint)),
			Right(Widgets.Tip(Widgets.Button(Strings.AddEmail, () => _ = model.LinkEmailAsync(), ButtonKind.Primary), Strings.LinkEmailHint)));

		var confirm = Tick(Strings.ConfirmWordDeletion, !shell.Settings.SkipDeleteConfirmation, value => shell.Settings.SkipDeleteConfirmation = !value);
		var sounds = Tick(Strings.Sounds, shell.Settings.Sounds, value => shell.Settings.Sounds = value);
		var languageChoices = LanguageChoice.All();
		var defaultLanguage = new AutoCompleteBox
		{
			ItemsSource = languageChoices,
			Text = LanguageChoice.NameOf(shell.Settings.DefaultDeckLanguage),
			FilterMode = AutoCompleteFilterMode.Contains,
			MinimumPrefixLength = 0,
			MaxDropDownHeight = 240,
			PlaceholderText = Strings.NoLanguage,
		};
		if (shell.Settings.DefaultDeckLanguage is null)
			defaultLanguage.Text = "";
		defaultLanguage.TextChanged += (_, _) =>
		{
			var text = defaultLanguage.Text ?? "";
			var choice = languageChoices.FirstOrDefault(item => string.Equals(item.Name, text, StringComparison.CurrentCultureIgnoreCase));
			if (choice is not null || text.Length == 0)
				shell.Settings.DefaultDeckLanguage = choice?.Code;
		};
		defaultLanguage.LostFocus += (_, _) => defaultLanguage.Text = shell.Settings.DefaultDeckLanguage is { } code ? LanguageChoice.NameOf(code) : "";
		Widgets.Tip(defaultLanguage, Strings.DefaultDeckLanguageHint);

		var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
		var preferences = Card(Strings.Preferences,
			confirm,
			sounds,
			Widgets.Field(Strings.DefaultDeckLanguage, defaultLanguage),
			Widgets.Muted(Strings.DefaultDeckLanguageHint, 12, wrap: true),
			Widgets.Muted(string.Format(Strings.AppVersion, version)));

		var session = Card(Strings.Session,
			Widgets.Wrap(10,
				Widgets.Tip(Widgets.Button(Strings.SignOut, () => _ = model.SignOutAsync()), Strings.SignOutHint),
				Widgets.Tip(Widgets.Button(Strings.SignOutEverywhere, () => _ = model.SignOutEverywhereAsync(), ButtonKind.Danger), Strings.SignOutEverywhereHint)));

		var columns = Widgets.Columns("*,*,*", 16,
			Widgets.Column(16, profile, preferences),
			Widgets.Column(16, password, session),
			Widgets.Column(16, methods));
		var page = Widgets.Column(16, Widgets.Heading(Strings.Account), columns);
		page.Margin = new Thickness(28, 24);
		page.MaxWidth = 1180;
		Content = new ScrollViewer { Content = page };
	}

	protected override void Render(string? property)
	{
		if (property is not (null or nameof(AccountViewModel.Identities)))
			return;

		_identities.Children.Clear();
		foreach (var identity in _model.Identities)
		{
			var name = identity.Provider switch
			{
				IdentityProviders.Email => Strings.EmailLabel,
				IdentityProviders.Telegram => "Telegram",
				_ => identity.Provider,
			};
			var text = Widgets.Column(0, Widgets.Text(identity.ProviderKey), Widgets.Muted(name, 12));
			var remove = Widgets.Button(Strings.RemoveMethod, () => _ = _model.UnlinkAsync(identity), ButtonKind.Quiet);
			remove.IsEnabled = _model.Identities.Count > 1;
			Widgets.Tip(remove, Strings.RemoveSelectedHint);
			_identities.Children.Add(Widgets.Columns("*,Auto", 8, text, remove));
		}
	}

	private static Control Card(string title, params Control[] content) =>
		Widgets.Panel(Widgets.Column(12, [Widgets.Heading(title, 20), .. content]), 18);

	private static Button Right(Button button)
	{
		button.HorizontalAlignment = HorizontalAlignment.Right;
		return button;
	}

	private static CheckBox Tick(string text, bool value, Action<bool> changed)
	{
		var box = new CheckBox { Content = Widgets.Text(text, wrap: true), IsChecked = value };
		box.IsCheckedChanged += (_, _) => changed(box.IsChecked == true);
		return box;
	}
}
