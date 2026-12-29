using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Common;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;

namespace VocabularyTrainer.Ui.Views;

/// <summary>Sign-in, registration with a code from a letter and password reset.</summary>
internal sealed class SignInView : ScreenView
{
	private readonly SignInViewModel _model;
	private readonly ContentControl _form = new();
	private readonly TextBlock _error = Widgets.Text("", 14, Look.Current.Danger, wrap: true);
	private readonly TextBlock _info = Widgets.Text("", 14, Look.Current.Accent, wrap: true);
	private readonly StackPanel _body;
	private readonly Button _restore;
	private readonly Button _local;
	private SignInStep? _shown;

	public SignInViewModel Model => _model;

	public SignInView(SignInViewModel model)
	{
		_model = model;
		Watch(model);

		var title = Widgets.Heading("Vocabulary Trainer", 34);
		title.HorizontalAlignment = HorizontalAlignment.Center;
		_restore = Widgets.Button(Strings.Retry, () => _ = model.RestoreAsync(), ButtonKind.Primary);
		_restore.HorizontalAlignment = HorizontalAlignment.Center;
		_body = Widgets.Column(14, title, _form, _info, _error, _restore);
		_local = Widgets.Tip(Widgets.Button(Strings.UseWithoutAccount, model.WorkLocally), Strings.UseWithoutAccountHint);
		_local.HorizontalAlignment = HorizontalAlignment.Stretch;
		if (model.CanWorkLocally)
			_body.Children.Add(_local);
		if (model.DemoHint is { } hint)
			_body.Children.Add(Widgets.Muted(hint, wrap: true));

		var panel = Widgets.Panel(_body, 30);
		panel.Width = 440;
		panel.VerticalAlignment = VerticalAlignment.Center;
		panel.Margin = new Thickness(20);
		Content = new ScrollViewer { Content = panel };
		AddHandler(KeyDownEvent, (_, e) =>
		{
			if (e.Key == Key.Enter && e.Source is TextBox)
			{
				e.Handled = true;
				_ = model.SubmitAsync();
			}
		});
	}

	protected override void Render(string? property)
	{
		if (_shown != _model.Step)
			ShowStep();

		_error.Text = _model.Error;
		_error.IsVisible = _model.Error.Length > 0;
		_info.Text = _model.Info;
		_info.IsVisible = _model.Info.Length > 0;
		_restore.IsVisible = _model.CanRestore;
		_form.IsEnabled = _restore.IsEnabled = _local.IsEnabled = !_model.IsBusy;
	}

	private void ShowStep()
	{
		_shown = _model.Step;
		var form = new StackPanel { Spacing = 10 };
		var email = Widgets.Field(Strings.EmailLabel, Widgets.Tip(Widgets.Input(_model, nameof(SignInViewModel.Email)), _model.Step switch
		{
			SignInStep.SignIn => Strings.SignInLoginHint,
			SignInStep.Register => Strings.RegisterEmailHint,
			_ => Strings.ResetEmailHint,
		}));
		Control Code() => Widgets.Column(8,
			Widgets.Field(Strings.CodeLabel, Widgets.Tip(Widgets.Input(_model, nameof(SignInViewModel.Code), null, 12), Strings.CodeFromEmailHint)),
			Widgets.Tip(Widgets.Button(Strings.SendCode, () => _ = _model.SendCodeAsync()), _model.Step == SignInStep.Reset ? Strings.ResetSendCodeHint : Strings.SendCodeHint));
		Control Password(string label, string path, string hint) => Widgets.Field(label, Widgets.Tip(Widgets.Password(_model, path), hint));
		Button Submit(string text, string hint)
		{
			var button = Widgets.Tip(Widgets.Button(text, () => _ = _model.SubmitAsync(), ButtonKind.Primary), hint);
			button.HorizontalAlignment = HorizontalAlignment.Stretch;
			return button;
		}

		Button Link(string text, SignInStep step)
		{
			var button = Widgets.Button(text, () => _model.Open(step), ButtonKind.Quiet);
			button.HorizontalAlignment = HorizontalAlignment.Center;
			return button;
		}

		switch (_model.Step)
		{
			case SignInStep.SignIn:
				form.Children.AddRange([email, Password(Strings.PasswordLabel, nameof(SignInViewModel.Password), Strings.SignInPasswordHint), Submit(Strings.SignIn, Strings.SignInHint),
					Link(Strings.CreateAccount, SignInStep.Register), Link(Strings.ForgotPassword, SignInStep.Reset)]);
				break;
			case SignInStep.Register:
				form.Children.AddRange([Widgets.Field(Strings.PersonNameLabel, Widgets.Tip(Widgets.Input(_model, nameof(SignInViewModel.Name), null, ValidationLimits.DisplayNameLength), Strings.RegisterNameHint)),
					email, Code(), Password(Strings.PasswordLabel, nameof(SignInViewModel.Password), Strings.PasswordRuleHint), Password(Strings.ConfirmPassword, nameof(SignInViewModel.PasswordAgain), Strings.RepeatPasswordHint),
					Submit(Strings.CreateAccount, Strings.RegisterHint), Link(Strings.BackToSignIn, SignInStep.SignIn)]);
				break;
			default:
				form.Children.AddRange([email, Code(), Password(Strings.NewPassword, nameof(SignInViewModel.Password), Strings.ResetNewPasswordHint), Password(Strings.ConfirmPassword, nameof(SignInViewModel.PasswordAgain), Strings.ResetConfirmationHint),
					Submit(Strings.ResetPassword, Strings.ResetPasswordHint), Link(Strings.BackToSignIn, SignInStep.SignIn)]);
				break;
		}

		_form.Content = form;
	}
}
