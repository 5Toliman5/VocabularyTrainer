using VocabularyTrainer.Application.Resources;
using VocabularyTrainer.Domain.Models.Auth;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Application.Services.Auth
{
	public class EmailVerificationCodeSender(IEmailSender emailSender) : IVerificationCodeSender
	{
		public string Channel => IdentityProviders.Email;

		public Task SendAsync(string target, string code, VerificationPurpose purpose, TimeSpan lifetime)
		{
			var action = purpose switch
			{
				VerificationPurpose.Register => Messages.EmailRegister,
				VerificationPurpose.ResetPassword => Messages.EmailResetPassword,
				VerificationPurpose.LinkIdentity => Messages.EmailLinkIdentity,
				VerificationPurpose.DeleteAccount => Messages.EmailDeleteAccount,
				_ => Messages.EmailConfirm,
			};

			var minutes = (int)Math.Ceiling(lifetime.TotalMinutes);
			var expiry = string.Format(Messages.EmailExpiry, minutes);

			var text =
				$"{Messages.EmailIntro} {code}\n\n" +
				$"{action} {expiry}\n\n" +
				Messages.EmailIgnore;

			var html =
				$"<p>{Messages.EmailIntro}</p>" +
				$"<p style=\"font-size:28px;font-weight:bold;letter-spacing:4px\">{code}</p>" +
				$"<p>{action} {expiry}</p>" +
				$"<p style=\"color:#777\">{Messages.EmailIgnore}</p>";

			var message = new EmailMessage(target, string.Format(Messages.EmailSubject, code), text, html);
			return emailSender.SendAsync(message);
		}
	}
}
