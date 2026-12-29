using TargetKind = VocabularyTrainer.Domain.Models.TargetKind;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Client.Local;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Features.Training;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests;

public sealed class Sm2LocalTrainingTests
{
	[Theory]
	[InlineData(ReviewGrade.Again, 0, 1, 1.70)]
	[InlineData(ReviewGrade.Hard, 1, 0, 2.36)]
	[InlineData(ReviewGrade.Good, 1, 0, 2.50)]
	[InlineData(ReviewGrade.Easy, 1, 0, 2.60)]
	public async Task Presenter_ReviewsAndUndoesSm2InLocalDatabase(ReviewGrade grade, int repetitions, int lapses, double ease)
	{
		var folder = Path.Combine(Path.GetTempPath(), $"vt-winforms-sm2-{Guid.NewGuid():N}");
		try
		{
			var services = new ServiceCollection();
			services.AddLocalClient(folder);
			using var provider = services.BuildServiceProvider(validateScopes: true);
			using var scope = provider.CreateScope();
			var account = scope.ServiceProvider.GetRequiredService<IAccountClient>();
			Assert.True(await account.TryRestoreSessionAsync());

			var dictionaries = scope.ServiceProvider.GetRequiredService<IDictionariesClient>();
			var deck = await dictionaries.AddAsync(new AddDictionaryRequest("SM2 test", "en", AlgorithmCodes.Sm2));
			Assert.True(deck.Successful, deck.ErrorMessage);
			var words = scope.ServiceProvider.GetRequiredService<IWordsClient>();
			var added = await words.AddAsync(new AddWordRequest("book", [new WordTranslationDto("книга")], deck.Value.Id));
			Assert.True(added.Successful, added.ErrorMessage);

			var view = Substitute.For<ITrainingView>();
			view.SelectedTrainingDictionaryId.Returns(deck.Value.Id);
			var shell = Substitute.For<IShellView>();
			TaskCompletionSource? finished = null;
			shell.When(item => item.SetBusy(false)).Do(_ => finished?.TrySetResult());
			var runner = new ViewActionRunner(shell, NullLogger<ViewActionRunner>.Instance);
			var trainer = scope.ServiceProvider.GetRequiredService<IWordTrainerService>();
			var catalog = new DeckCatalog(dictionaries, shell);
			_ = new TrainingPresenter(view, shell, trainer, catalog, runner);

			async Task Act(Action action)
			{
				finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
				action();
				await finished.Task.WaitAsync(TimeSpan.FromSeconds(15));
				shell.DidNotReceiveWithAnyArgs().ShowError(default!);
			}

			await Act(() => view.TrainingPageEntered += Raise.Event());
			Assert.Equal(added.Value, trainer.GetCurrentWord()!.Id);
			view.Received().SetGrades(Arg.Is<IReadOnlyList<ReviewGrade>>(items => items.SequenceEqual(new[] { ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy })));

			if (grade == ReviewGrade.Easy)
			{
				await Act(() => view.DiscardRequested += Raise.Event());
			}
			else
			{
				await Act(() => view.ShowTranslationRequested += Raise.Event());
				await Act(() => view.GradeRequested += Raise.Event<EventHandler<ReviewGrade>>(view, grade));
			}

			using (var read = provider.CreateScope())
			{
				var state = await read.ServiceProvider.GetRequiredService<IWordSm2ParamsRepository>().GetAsync(added.Value, TargetKind.Recognition);
				Assert.NotNull(state);
				Assert.Equal(repetitions, state.Repetitions);
				Assert.Equal(lapses, state.Lapses);
				Assert.Equal((decimal)ease, state.EaseFactor);
				Assert.Equal(1, state.IntervalDays);
				Assert.True(state.NextDueAt > DateTime.UtcNow);
			}

			var status = await scope.ServiceProvider.GetRequiredService<ITrainingClient>().GetStatusAsync(DictionaryScope.Single(deck.Value.Id));
			Assert.Equal(1, status.ReviewedToday);
			if (grade == ReviewGrade.Again) Assert.Equal(added.Value, trainer.GetCurrentWord()!.Id);
			else Assert.Null(trainer.GetCurrentWord());

			if (grade == ReviewGrade.Good)
			{
				var due = status.NextDueAt;
				await Act(() => view.EarlyPracticeRequested += Raise.Event());
				Assert.Equal(added.Value, trainer.GetCurrentWord()!.Id);
				await Act(() => view.ShowTranslationRequested += Raise.Event());
				await Act(() => view.GradeRequested += Raise.Event<EventHandler<ReviewGrade>>(view, ReviewGrade.Good));
				status = await scope.ServiceProvider.GetRequiredService<ITrainingClient>().GetStatusAsync(DictionaryScope.Single(deck.Value.Id));
				Assert.Equal(2, status.ReviewedToday);
				Assert.Equal(due, status.NextDueAt);

				await Act(() => view.UndoRequested += Raise.Event());
				status = await scope.ServiceProvider.GetRequiredService<ITrainingClient>().GetStatusAsync(DictionaryScope.Single(deck.Value.Id));
				Assert.Equal(1, status.ReviewedToday);
				Assert.Equal(due, status.NextDueAt);
			}

			await Act(() => view.UndoRequested += Raise.Event());
			Assert.Equal(added.Value, trainer.GetCurrentWord()!.Id);
			using (var read = provider.CreateScope())
			{
				Assert.Null(await read.ServiceProvider.GetRequiredService<IWordSm2ParamsRepository>().GetAsync(added.Value, TargetKind.Recognition));
			}
			status = await scope.ServiceProvider.GetRequiredService<ITrainingClient>().GetStatusAsync(DictionaryScope.Single(deck.Value.Id));
			Assert.Equal(0, status.ReviewedToday);
		}
		finally
		{
			SqliteConnection.ClearAllPools();
			if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
		}
	}
}
