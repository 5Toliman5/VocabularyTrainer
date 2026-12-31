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

	public AccountView(AccountViewModel model, ShellViewModel shell, RemindersViewModel reminders)
	{
		_model = model;
		Watch(model);

		var profile = PageCards.Card(Strings.PersonNameLabel,
			Widgets.Muted(string.Format(Strings.DisplayNameHint, ValidationLimits.DisplayNameLength), wrap: true),
			Widgets.Tip(Widgets.Input(model, nameof(AccountViewModel.DisplayName), null, ValidationLimits.DisplayNameLength), string.Format(Strings.DisplayNameHint, ValidationLimits.DisplayNameLength)),
			PageCards.Right(Widgets.Tip(Widgets.Button(Strings.Save, () => _ = model.SaveNameAsync(), ButtonKind.Primary), Strings.SaveNameHint)));

		var password = PageCards.Card(Strings.ChangePassword,
			Widgets.Muted(Strings.PasswordDescription, wrap: true),
			Widgets.Field(Strings.CurrentPassword, Widgets.Tip(Widgets.Password(model, nameof(AccountViewModel.CurrentPassword)), Strings.CurrentPasswordHint)),
			Widgets.Field(Strings.NewPassword, Widgets.Tip(Widgets.Password(model, nameof(AccountViewModel.NewPassword)), Strings.PasswordRuleHint)),
			Widgets.Field(Strings.ConfirmPassword, Widgets.Tip(Widgets.Password(model, nameof(AccountViewModel.NewPasswordAgain)), Strings.RepeatNewPasswordHint)),
			PageCards.Right(Widgets.Tip(Widgets.Button(Strings.ChangePassword, () => _ = model.ChangePasswordAsync(), ButtonKind.Primary), Strings.ChangePasswordHint)));

		var methods = PageCards.Card(Strings.SignInMethods,
			Widgets.Tip(_identities, Strings.IdentitiesHint),
			Widgets.Field(Strings.NewEmail, Widgets.Tip(Widgets.Input(model, nameof(AccountViewModel.LinkEmail), Strings.EmailLabel), Strings.AddEmailHint)),
			PageCards.Right(Widgets.Tip(Widgets.Button(Strings.SendCode, () => _ = model.SendLinkCodeAsync()), Strings.SendCodeHint)),
			Widgets.Field(Strings.CodeLabel, Widgets.Tip(Widgets.Input(model, nameof(AccountViewModel.LinkCode), null, 12), Strings.CodeFromEmailHint)),
			PageCards.Right(Widgets.Tip(Widgets.Button(Strings.AddEmail, () => _ = model.LinkEmailAsync(), ButtonKind.Primary), Strings.LinkEmailHint)));

		var preferences = PageCards.Preferences(shell.Settings);

		var local = Widgets.Tip(Widgets.Button(Strings.UseWithoutAccount, model.WorkLocally), Strings.UseWithoutAccountHint);
		local.IsVisible = model.CanWorkLocally;

		var session = PageCards.Card(Strings.Session,
			Widgets.Wrap(10,
				Widgets.Tip(Widgets.Button(Strings.SignOut, () => _ = model.SignOutAsync()), Strings.SignOutHint),
				Widgets.Tip(Widgets.Button(Strings.SignOutEverywhere, () => _ = model.SignOutEverywhereAsync(), ButtonKind.Danger), Strings.SignOutEverywhereHint)),
			local);

		var deletion = PageCards.Card(Strings.DeleteAccount,
			Widgets.Muted(Strings.DeleteAccountDescription, wrap: true),
			Widgets.Field(Strings.CurrentPassword, Widgets.Password(model, nameof(AccountViewModel.DeletionPassword))),
			PageCards.Right(Widgets.Button(Strings.EmailDeletionCode, () => _ = model.SendDeletionCodeAsync())),
			Widgets.Field(Strings.CodeLabel, Widgets.Input(model, nameof(AccountViewModel.DeletionCode), null, 12)),
			PageCards.Right(Widgets.Button(Strings.DeleteAccount, () => _ = model.DeleteAccountAsync(), ButtonKind.Danger)));

		var columns = Widgets.Columns("*,*,*", 16,
			Widgets.Column(16, profile, preferences),
			Widgets.Column(16, password, session, new RemindersCard(reminders)),
			Widgets.Column(16, methods, deletion));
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
}
