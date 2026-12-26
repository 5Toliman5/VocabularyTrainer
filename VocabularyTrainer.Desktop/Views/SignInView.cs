using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Common;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Styling;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>Sign-in, registration with a code from a letter and password reset.</summary>
internal sealed class SignInView : ScreenView
{
	private readonly SignInViewModel _model;
	private readonly ContentControl _form = new();
	private readonly TextBlock _error = Ui.Text("", 14, Look.Current.Danger, wrap: true);
	private readonly TextBlock _info = Ui.Text("", 14, Look.Current.Accent, wrap: true);
	private readonly StackPanel _body;
	private SignInStep? _shown;

	public SignInView(SignInViewModel model)
	{
		_model = model;
		Watch(model);

		var title = Ui.Heading("Vocabulary Club", 34);
		title.HorizontalAlignment = HorizontalAlignment.Center;
		_body = Ui.Column(14, title, _form, _info, _error);
		if (model.DemoHint is { } hint)
			_body.Children.Add(Ui.Muted(hint, wrap: true));

		var panel = Ui.Panel(_body, 30);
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
		_form.IsEnabled = !_model.IsBusy;
	}

	private void ShowStep()
	{
		_shown = _model.Step;
		var form = new StackPanel { Spacing = 10 };
		var email = Ui.Field(Strings.EmailLabel, Ui.Input(_model, nameof(SignInViewModel.Email)));
		Control Code() => Ui.Column(8,
			Ui.Field(Strings.CodeLabel, Ui.Input(_model, nameof(SignInViewModel.Code), null, 12)),
			Ui.Button(Strings.SendCode, () => _ = _model.SendCodeAsync()));
		Control Password(string label, string path) => Ui.Field(label, Ui.Password(_model, path));
		Button Submit(string text)
		{
			var button = Ui.Button(text, () => _ = _model.SubmitAsync(), ButtonKind.Primary);
			button.HorizontalAlignment = HorizontalAlignment.Stretch;
			return button;
		}

		Button Link(string text, SignInStep step)
		{
			var button = Ui.Button(text, () => _model.Open(step), ButtonKind.Quiet);
			button.HorizontalAlignment = HorizontalAlignment.Center;
			return button;
		}

		switch (_model.Step)
		{
			case SignInStep.SignIn:
				form.Children.AddRange([email, Password(Strings.PasswordLabel, nameof(SignInViewModel.Password)), Submit(Strings.SignIn),
					Link(Strings.CreateAccount, SignInStep.Register), Link(Strings.ForgotPassword, SignInStep.Reset)]);
				break;
			case SignInStep.Register:
				form.Children.AddRange([Ui.Field(Strings.PersonNameLabel, Ui.Input(_model, nameof(SignInViewModel.Name), null, ValidationLimits.DisplayNameLength)),
					email, Code(), Password(Strings.PasswordLabel, nameof(SignInViewModel.Password)), Password(Strings.ConfirmPassword, nameof(SignInViewModel.PasswordAgain)),
					Submit(Strings.CreateAccount), Link(Strings.BackToSignIn, SignInStep.SignIn)]);
				break;
			default:
				form.Children.AddRange([email, Code(), Password(Strings.NewPassword, nameof(SignInViewModel.Password)), Password(Strings.ConfirmPassword, nameof(SignInViewModel.PasswordAgain)),
					Submit(Strings.ResetPassword), Link(Strings.BackToSignIn, SignInStep.SignIn)]);
				break;
		}

		_form.Content = form;
	}
}
