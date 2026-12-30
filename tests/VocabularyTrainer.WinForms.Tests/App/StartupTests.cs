using VocabularyTrainer.Client.Core.Services;
using System.Drawing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.Sqlite;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.AppStart;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Features.Training.Table;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Tests.AppTests
{
	// A real database in a folder of its own, as the application opens it.
	public sealed class CompositionTests : IDisposable
	{
		private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vt-{Guid.NewGuid():N}");
		private readonly IStartupPrompt _prompt = Substitute.For<IStartupPrompt>();

		public void Dispose()
		{
			Serilog.Log.CloseAndFlush();
			SqliteConnection.ClearAllPools();

			if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
		}

		[Fact]
		public void EveryRegisteredService_CanBeConstructed()
		{
			var services = DependencyResolver.ConstructServices(_folder);

			using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
			using var scope = provider.CreateScope();

			Assert.NotNull(scope.ServiceProvider.GetRequiredService<IAccountClient>());
			Assert.Contains(services, service => service.ServiceType == typeof(MainFormPresenter));
		}

		[Fact]
		public async Task Startup_CreatesTheDatabaseWithoutAskingAnything()
		{
			using var provider = Build();
			using var scope = provider.CreateScope();

			Assert.True(scope.ServiceProvider.GetRequiredService<LocalStartup>().Open());

			Assert.True(File.Exists(Path.Combine(_folder, "vocabulary.db")));
			Assert.NotNull(scope.ServiceProvider.GetRequiredService<IAccountClient>().CurrentUser);
			Assert.Empty(await scope.ServiceProvider.GetRequiredService<IDictionariesClient>().GetAllAsync());
			Assert.Empty(_prompt.ReceivedCalls());
		}

		[Fact]
		public void Startup_OverADamagedFile_AsksAndLeavesItAlone()
		{
			var path = Damage();
			_prompt.Ask(default, default).ReturnsForAnyArgs(StartupChoice.Retry, StartupChoice.Close);
			using var provider = Build();
			using var scope = provider.CreateScope();

			Assert.False(scope.ServiceProvider.GetRequiredService<LocalStartup>().Open());

			_prompt.Received(2).Ask(Constants.LocalDataDamaged, path);
			Assert.Equal("not a database", File.ReadAllText(path)[..14]);
		}

		[Fact]
		public async Task Startup_CanRestoreACopyOverADamagedFile()
		{
			var copy = Path.Combine(_folder, "copy.db");

			using (var first = Build())
			using (var session = first.CreateScope())
			{
				Assert.True(session.ServiceProvider.GetRequiredService<LocalStartup>().Open());
				await session.ServiceProvider.GetRequiredService<ILocalData>().BackupAsync(copy);
			}

			SqliteConnection.ClearAllPools();
			Damage();
			_prompt.Ask(default, default).ReturnsForAnyArgs(StartupChoice.Restore, StartupChoice.Close);
			_prompt.PickCopy().Returns(copy);
			using var provider = Build();
			using var scope = provider.CreateScope();

			Assert.True(scope.ServiceProvider.GetRequiredService<LocalStartup>().Open());

			_prompt.DidNotReceiveWithAnyArgs().ShowError(default);
		}

		[Fact]
		public void TheDataFolder_CanBeChosenOnTheCommandLine()
		{
			Assert.Equal(_folder, DataFolder.From(["--data", _folder]));
			Assert.Equal(VocabularyTrainer.Client.Local.DependencyInjection.DefaultDataFolder, DataFolder.From([]));
		}

		[Theory]
		[InlineData(null)]
		[InlineData("")]
		[InlineData("--other")]
		public void TheDataFolder_MustFollowAnExplicitOption(string? value)
		{
			string[] args = value is null
				? ["--data"]
				: ["--data", value];
			var error = Assert.Throws<ArgumentException>(() => DataFolder.From(args));
			Assert.Equal(Constants.DataFolderRequired, error.Message);
		}

		[Fact]
		public void Startup_WhenTheDataFolderCannotBeCreated_OffersRecovery()
		{
			Directory.CreateDirectory(_folder);
			var obstruction = Path.Combine(_folder, "blocked");
			File.WriteAllText(obstruction, "keep this file");
			var dataFolder = Path.Combine(obstruction, "data");
			_prompt.Ask(default, default).ReturnsForAnyArgs(StartupChoice.Close);
			var services = DependencyResolver.ConstructServices(dataFolder);
			services.AddSingleton(_prompt);
			using var provider = services.BuildServiceProvider(validateScopes: true);
			using var scope = provider.CreateScope();

			Assert.False(scope.ServiceProvider.GetRequiredService<LocalStartup>().Open());
			_prompt.Received(1).Ask(Constants.LocalDataFailed, Path.Combine(dataFolder, "vocabulary.db"));
			Assert.Equal("keep this file", File.ReadAllText(obstruction));
		}

		[Fact]
		public void Startup_WhenOnlyLoggingIsUnavailable_StillOpensTheDatabase()
		{
			Directory.CreateDirectory(_folder);
			File.WriteAllText(Path.Combine(_folder, "logs"), "not a directory");
			using var provider = Build();
			using var scope = provider.CreateScope();

			Assert.True(scope.ServiceProvider.GetRequiredService<LocalStartup>().Open());
			Assert.True(File.Exists(Path.Combine(_folder, "vocabulary.db")));
			Assert.Empty(_prompt.ReceivedCalls());
		}

		private string Damage()
		{
			Directory.CreateDirectory(_folder);
			var path = Path.Combine(_folder, "vocabulary.db");
			File.WriteAllText(path, "not a database" + new string('x', 4096));

			return path;
		}

		private ServiceProvider Build()
		{
			var services = DependencyResolver.ConstructServices(_folder);
			services.AddSingleton(_prompt);

			return services.BuildServiceProvider(validateScopes: true);
		}
	}

	public class SharedLogicTests
	{
		[Theory]
		[InlineData(900, 500, 1f)]
		[InlineData(600, 320, 1f)]
		[InlineData(1800, 1000, 2f)]
		public void Table_PlacesThePilesAndCardInsideWithoutOverlap(int width, int height, float scale)
		{
			var table = new TableGeometry(new Size(width, height), scale);
			var bounds = new RectangleF(0, 0, width, height);

			Assert.True(bounds.Contains(table.Deck));
			Assert.True(bounds.Contains(table.Card));
			Assert.True(bounds.Contains(table.Discard));
			Assert.False(table.Deck.IntersectsWith(table.Card));
			Assert.False(table.Card.IntersectsWith(table.Discard));
			Assert.True(table.DeckHitArea().Contains(table.Deck));
			Assert.True(bounds.Contains(table.DeleteHitArea()));
			Assert.True(table.StackTop(table.Deck, 10).Y <= table.Deck.Y);
		}

		[Fact]
		public void Algorithms_AreFoundByCodeAndOnlyFsrsIsScheduled()
		{
			Assert.False(AlgorithmPresentation.Find("weightbased").HasSchedule);
			Assert.True(AlgorithmPresentation.Find(AlgorithmCodes.Fsrs).HasSchedule);
			Assert.Null(AlgorithmPresentation.Find("unknown"));
			Assert.Null(AlgorithmPresentation.Find(null));
		}

		[Fact]
		public void TranslationKinds_HaveDistinctNames()
		{
			var names = Enum.GetValues<TranslationKind>().Select(TranslationKindNames.Of).ToList();

			Assert.Equal(names.Count, names.Distinct().Count());
		}
	}
}
