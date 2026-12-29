using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Client.Local;
using VocabularyTrainer.WinForms.Features.Data;
using VocabularyTrainer.WinForms.Features.Shell;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests;

public sealed class LocalDataPresenterTests
{
	[Fact]
	public async Task CopyAndRestore_PreservePreviousDatabaseAndRequestRestart()
	{
		var folder = Path.Combine(Path.GetTempPath(), $"vt-winforms-data-{Guid.NewGuid():N}");
		try
		{
			var services = new ServiceCollection();
			services.AddLocalClient(folder);
			using var provider = services.BuildServiceProvider(validateScopes: true);
			using var scope = provider.CreateScope();
			Assert.True(await scope.ServiceProvider.GetRequiredService<IAccountClient>().TryRestoreSessionAsync());

			var decks = scope.ServiceProvider.GetRequiredService<IDictionariesClient>();
			var deck = await decks.AddAsync(new AddDictionaryRequest("Test", "en"));
			Assert.True(deck.Successful, deck.ErrorMessage);
			var words = scope.ServiceProvider.GetRequiredService<IWordsClient>();
			var first = await words.AddAsync(new AddWordRequest("first", [new WordTranslationDto("one")], deck.Value.Id));
			Assert.True(first.Successful, first.ErrorMessage);

			var copy = Path.Combine(folder, "copy.db");
			var view = Substitute.For<IDataView>();
			view.AskCopyTarget().Returns(copy);
			view.AskCopySource().Returns(copy);
			var shell = Substitute.For<IShellView>();
			shell.Confirm(Arg.Any<string>()).Returns(true);
			TaskCompletionSource? finished = null;
			shell.When(item => item.SetBusy(false)).Do(_ => finished?.TrySetResult());
			var runner = new ViewActionRunner(shell, NullLogger<ViewActionRunner>.Instance);
			_ = new DataPresenter(view, shell, scope.ServiceProvider.GetRequiredService<ILocalData>(), runner);

			async Task Act(Action action)
			{
				finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
				action();
				await finished.Task.WaitAsync(TimeSpan.FromSeconds(15));
				shell.DidNotReceiveWithAnyArgs().ShowError(default!);
			}

			await Act(() => view.SaveCopyRequested += Raise.Event());
			Assert.True(File.Exists(copy));
			var second = await words.AddAsync(new AddWordRequest("second", [new WordTranslationDto("two")], deck.Value.Id));
			Assert.True(second.Successful, second.ErrorMessage);

			await Act(() => view.RestoreRequested += Raise.Event());
			shell.Received(1).RestartApplication();
			var restored = await words.GetAllAsync(deck.Value.Id);
			Assert.Equal("first", Assert.Single(restored).Value);

			var previous = Path.Combine(folder, "vocabulary.db.before-restore.bak");
			using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = previous, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
			await connection.OpenAsync();
			using var command = connection.CreateCommand();
			command.CommandText = "SELECT COUNT(*) FROM Words";
			Assert.Equal(2L, (long)(await command.ExecuteScalarAsync())!);
		}
		finally
		{
			SqliteConnection.ClearAllPools();
			if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
		}
	}
}
