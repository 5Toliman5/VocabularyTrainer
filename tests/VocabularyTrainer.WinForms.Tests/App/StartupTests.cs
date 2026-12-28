using VocabularyTrainer.Client.Core.Services;
using System.Drawing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.AppStart;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Features.Training.Table;
using VocabularyTrainer.WinForms.Shared;

namespace VocabularyTrainer.WinForms.Tests.AppTests
{
	public sealed class TokenStoreTests : IDisposable
	{
		private readonly string _directory = Path.Combine(Path.GetTempPath(), $"vt-{Guid.NewGuid():N}");

		private string FilePath => Path.Combine(_directory, "session.dat");

		public void Dispose()
		{
			if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
		}

		[Fact]
		public void Token_IsStoredEncryptedAndCleared()
		{
			var store = Create();
			Assert.Null(store.Load());

			store.Save("refresh-token");

			Assert.Equal("refresh-token", Create().Load());
			Assert.DoesNotContain("refresh-token", File.ReadAllText(FilePath));

			store.Clear();
			Assert.Null(store.Load());
		}

		[Fact]
		public void ACorruptedFile_ReadsAsNoSession()
		{
			Directory.CreateDirectory(_directory);
			File.WriteAllBytes(FilePath, [1, 2, 3]);

			Assert.Null(Create().Load());
		}

		[Fact]
		public async Task TheLock_IsExclusiveUntilReleased()
		{
			var lease = await Create().AcquireAsync(CancellationToken.None);
			using var impatient = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create().AcquireAsync(impatient.Token).AsTask());

			lease.Dispose();
			using var next = await Create().AcquireAsync(CancellationToken.None);
			Assert.NotNull(next);
		}

		private DpapiTokenStore Create() => new(NullLogger<DpapiTokenStore>.Instance, FilePath);
	}

	public class CompositionTests
	{
		[Fact]
		public void Configuration_IsReadFromTheApplicationFolder()
		{
			Assert.NotEmpty(ConfigLoader.Load().ApiBaseUrl);
		}

		[Fact]
		public void EveryRegisteredService_CanBeConstructed()
		{
			var services = DependencyResolver.ConstructServices();

			using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
			using var scope = provider.CreateScope();

			Assert.NotNull(scope.ServiceProvider.GetRequiredService<IAccountClient>());
			Assert.Contains(services, service => service.ServiceType == typeof(MainFormPresenter));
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
		public void Algorithms_AreFoundByCodeAndOnlySm2IsScheduled()
		{
			Assert.False(AlgorithmPresentation.Find("weightbased").HasSchedule);
			Assert.True(AlgorithmPresentation.Find(AlgorithmCodes.Sm2).HasSchedule);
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
