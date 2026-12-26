using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Common;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;

namespace VocabularyTrainer.Desktop.Views;

internal sealed class AccountView : ScreenView
{
	private readonly AccountViewModel _model;
	private readonly StackPanel _identities = new() { Spacing = 8 };

	public AccountView(AccountViewModel model, ShellViewModel shell)
	{
		_model = model;
		Watch(model);

		var profile = Card(Strings.PersonNameLabel,
			Ui.Muted(string.Format(Strings.DisplayNameHint, ValidationLimits.DisplayNameLength), wrap: true),
			Ui.Tip(Ui.Input(model, nameof(AccountViewModel.DisplayName), null, ValidationLimits.DisplayNameLength), string.Format(Strings.DisplayNameHint, ValidationLimits.DisplayNameLength)),
			Right(Ui.Tip(Ui.Button(Strings.Save, () => _ = model.SaveNameAsync(), ButtonKind.Primary), Strings.SaveNameHint)));

		var password = Card(Strings.ChangePassword,
			Ui.Muted(Strings.PasswordDescription, wrap: true),
			Ui.Field(Strings.CurrentPassword, Ui.Tip(Ui.Password(model, nameof(AccountViewModel.CurrentPassword)), Strings.CurrentPasswordHint)),
			Ui.Field(Strings.NewPassword, Ui.Tip(Ui.Password(model, nameof(AccountViewModel.NewPassword)), Strings.PasswordRuleHint)),
			Ui.Field(Strings.ConfirmPassword, Ui.Tip(Ui.Password(model, nameof(AccountViewModel.NewPasswordAgain)), Strings.RepeatNewPasswordHint)),
			Right(Ui.Tip(Ui.Button(Strings.ChangePassword, () => _ = model.ChangePasswordAsync(), ButtonKind.Primary), Strings.ChangePasswordHint)));

		var methods = Card(Strings.SignInMethods,
			Ui.Tip(_identities, Strings.IdentitiesHint),
			Ui.Field(Strings.NewEmail, Ui.Tip(Ui.Input(model, nameof(AccountViewModel.LinkEmail), Strings.EmailLabel), Strings.AddEmailHint)),
			Right(Ui.Tip(Ui.Button(Strings.SendCode, () => _ = model.SendLinkCodeAsync()), Strings.SendCodeHint)),
			Ui.Field(Strings.CodeLabel, Ui.Tip(Ui.Input(model, nameof(AccountViewModel.LinkCode), null, 12), Strings.CodeFromEmailHint)),
			Right(Ui.Tip(Ui.Button(Strings.AddEmail, () => _ = model.LinkEmailAsync(), ButtonKind.Primary), Strings.LinkEmailHint)));

		var language = new ComboBox
		{
			ItemsSource = Enum.GetValues<AppLanguage>(),
			ItemTemplate = new FuncDataTemplate<AppLanguage>((value, _) => Ui.Text(value switch
			{
				AppLanguage.Russian => "Русский",
				AppLanguage.German => "Deutsch",
				_ => "English",
			})),
			SelectedItem = ShellViewModel.CurrentLanguage(shell.Settings),
			HorizontalAlignment = HorizontalAlignment.Stretch,
			MinHeight = 38,
		};
		language.SelectionChanged += (_, _) =>
		{
			// Posted: changing the language rebuilds this very screen.
			if (language.SelectedItem is AppLanguage chosen)
				Avalonia.Threading.Dispatcher.UIThread.Post(() => shell.SetLanguage(chosen));
		};

		var confirm = Tick(Strings.ConfirmWordDeletion, !shell.Settings.SkipDeleteConfirmation, value => shell.Settings.SkipDeleteConfirmation = !value);
		var sounds = Tick(Strings.Sounds, shell.Settings.Sounds, value => shell.Settings.Sounds = value);

		var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
		var preferences = Card(Strings.Preferences,
			Ui.Field(Strings.LanguageHeading, language),
			confirm,
			sounds,
			Ui.Muted(string.Format(Strings.AppVersion, version)));

		var session = Card(Strings.Session,
			Ui.Wrap(10,
				Ui.Tip(Ui.Button(Strings.SignOut, () => _ = model.SignOutAsync()), Strings.SignOutHint),
				Ui.Tip(Ui.Button(Strings.SignOutEverywhere, () => _ = model.SignOutEverywhereAsync(), ButtonKind.Danger), Strings.SignOutEverywhereHint)));

		var columns = Ui.Columns("*,*,*", 16,
			Ui.Column(16, profile, preferences),
			Ui.Column(16, password, session),
			Ui.Column(16, methods));
		var page = Ui.Column(16, Ui.Heading(Strings.Account), columns);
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
			var text = Ui.Column(0, Ui.Text(identity.ProviderKey), Ui.Muted(name, 12));
			var remove = Ui.Button(Strings.RemoveMethod, () => _ = _model.UnlinkAsync(identity), ButtonKind.Quiet);
			remove.IsEnabled = _model.Identities.Count > 1;
			Ui.Tip(remove, Strings.RemoveSelectedHint);
			_identities.Children.Add(Ui.Columns("*,Auto", 8, text, remove));
		}
	}

	private static Control Card(string title, params Control[] content) =>
		Ui.Panel(Ui.Column(12, [Ui.Heading(title, 20), .. content]), 18);

	private static Button Right(Button button)
	{
		button.HorizontalAlignment = HorizontalAlignment.Right;
		return button;
	}

	private static CheckBox Tick(string text, bool value, Action<bool> changed)
	{
		var box = new CheckBox { Content = Ui.Text(text, wrap: true), IsChecked = value };
		box.IsCheckedChanged += (_, _) => changed(box.IsChecked == true);
		return box;
	}
}
