using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class AccountDeletionTests
{
	[Fact]
	public Task Deleting_AsksFirst_AndSignsOut() => Headless.Run(async () =>
	{
		var services = Headless.Services();
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		var account = services.GetRequiredService<FakeAccount>();
		var model = root.Session.GetRequiredService<AccountViewModel>();
		model.DeletionPassword = "password";

		var deleting = model.DeleteAccountAsync();
		await Headless.SettleAsync();

		// The question is open and nothing has happened yet.
		var dialogs = root.Session.GetRequiredService<DialogHost>();
		Assert.True(dialogs.Asking);
		Assert.NotNull(account.CurrentUser);
		var confirm = dialogs.GetVisualDescendants().OfType<Button>().First();
		confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		await deleting;

		Assert.Null(account.CurrentUser);
		window.Close();
	});
}
