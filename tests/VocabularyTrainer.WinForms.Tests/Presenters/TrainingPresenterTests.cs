using Common.Wrappers;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Training;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Tests.Support;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests
{
	public class TrainingPresenterTests
	{
		private readonly PresenterContext _context = new();
		private readonly ITrainingView _view = Substitute.For<ITrainingView>();
		private readonly IWordTrainerService _trainer = Substitute.For<IWordTrainerService>();

		private static readonly WordDto Word = new()
		{
			Id = 5, DictionaryId = 1, DictionaryName = "English", Value = "house",
			Translations = [new("note", TranslationKind.Mnemonic), new("дом"), new("building", TranslationKind.Explanation)],
			SupportedGrades = [ReviewGrade.Again, ReviewGrade.Good, ReviewGrade.Easy],
		};

		public TrainingPresenterTests()
		{
			_view.SelectedTrainingDictionaryId.Returns((int?)null);
			_trainer.ReviewCurrentWordAsync(Arg.Any<ReviewGrade>()).Returns(Result.Success());
			_trainer.DeleteCurrentWordAsync().Returns(Result.Success());
			_trainer.GetStatusAsync().Returns(new TrainingStatus(null));
			_ = new TrainingPresenter(_view, _context.Shell, _trainer, _context.Decks, _context.Runner);
		}

		[Fact]
		public void Entering_ShowsTheFirstWord()
		{
			_trainer.GetNewWordAsync().Returns(Word);
			_trainer.GetWordsCount().Returns(3);

			Enter();

			_view.Received().DisplayNewWord("house");
			_view.Received().SetCurrentWordDictionary("English");
			_view.Received().SetTrainingAlgorithm(AlgorithmCodes.WeightBased);
			_view.Received().SetTrainingDeckRemaining(2);
			_view.Received().SetGrades(Word.SupportedGrades);
		}

		[Fact]
		public void Entering_WithACurrentWord_OnlyUpdatesTheCounter()
		{
			_trainer.GetCurrentWord().Returns(Word);
			_trainer.GetWordsCount().Returns(3);

			Enter();

			_view.Received().SetTrainingDeckRemaining(2);
			_view.DidNotReceive().DisplayNewWord(Arg.Any<string>());
		}

		[Fact]
		public void ChangingTheDeck_ResetsTheTableOnlyForANewScope()
		{
			_view.TrainingDictionaryChanged += Raise.Event<EventHandler<int?>>(_view, (int?)1);
			_view.DidNotReceive().ResetTrainingTable();

			_trainer.SetScope(DictionaryScope.Single(1)).Returns(true);
			_view.TrainingDictionaryChanged += Raise.Event<EventHandler<int?>>(_view, (int?)1);

			_view.Received(1).ResetTrainingTable();
		}

		[Theory]
		[InlineData(0, "StartDictionary")]
		[InlineData(1, "StartWords")]
		[InlineData(2, "NoCards")]
		public void AnEmptyQueue_ExplainsWhy(int situation, string expected)
		{
			if (situation == 0) _context.HasDecks();
			if (situation == 1) _context.HasDecks(new DictionaryDto(1, "Empty", "en", AlgorithmCodes.WeightBased));

			Enter();

			var message = (string)typeof(Constants).GetProperty(expected).GetValue(null);
			_view.Received().SetTrainingQueueEmpty(true);
			_view.Received().DisplayTrainingMessage(message);
		}

		[Fact]
		public void AnEmptyScheduledDeck_ShowsTheNextReviewAndOffersEarlyPractice()
		{
			var due = DateTime.UtcNow.AddDays(1);
			_context.HasDecks(new DictionaryDto(1, "English", "en", AlgorithmCodes.Sm2, 4));
			_trainer.GetStatusAsync().Returns(new TrainingStatus(due));

			Enter();

			_view.Received().SetNextTrainingDue(due);
			_view.Received().SetEarlyPracticeAvailable(true);
			_view.Received().DisplayTrainingMessage(Arg.Is<string>(text => text.StartsWith(Constants.Sm2ScheduledMessage)));
		}

		[Fact]
		public void Translation_IsShownOnceOrderedByKind()
		{
			_trainer.GetCurrentWord().Returns(Word);

			Reveal();
			Reveal();

			_view.Received(1).DisplayTranslation(string.Join(Environment.NewLine,
				"дом", $"{Constants.ExplanationLabel} — building", $"{Constants.MnemonicLabel} — note"));
		}

		[Fact]
		public async Task Grading_BeforeTheTranslationWasShown_DoesNothing()
		{
			_trainer.GetCurrentWord().Returns(Word);

			Grade(ReviewGrade.Good);

			await _trainer.DidNotReceive().ReviewCurrentWordAsync(Arg.Any<ReviewGrade>());
		}

		[Fact]
		public async Task Grading_AfterReveal_ReviewsAndMovesOn()
		{
			_trainer.GetCurrentWord().Returns(Word);
			Reveal();

			Grade(ReviewGrade.Easy);

			await _trainer.Received().ReviewCurrentWordAsync(ReviewGrade.Easy);
			await _view.Received().AnimateDiscardedWordAsync();
			await _trainer.Received().GetNewWordAsync();
		}

		[Fact]
		public async Task ShowNext_GradesGood()
		{
			_trainer.GetCurrentWord().Returns(Word);
			Reveal();

			_view.ShowNextWordRequested += Raise.Event();

			await _trainer.Received().ReviewCurrentWordAsync(ReviewGrade.Good);
		}

		[Fact]
		public async Task Grading_WithoutACurrentWord_ReloadsTraining()
		{
			Grade(ReviewGrade.Good);

			await _view.Received().AnimateDiscardToDeckAsync();
			await _trainer.Received().GetNewWordAsync();
		}

		[Theory]
		[InlineData(ResultErrorKind.Conflict, 1)]
		[InlineData(ResultErrorKind.Unknown, 0)]
		public void AFailedReview_DropsTheQueueOnlyWhenTheWordIsOutdated(ResultErrorKind kind, int resets)
		{
			_trainer.GetCurrentWord().Returns(Word);
			_trainer.ReviewCurrentWordAsync(Arg.Any<ReviewGrade>()).Returns(Result.Failure("failed", kind));
			Reveal();

			Grade(ReviewGrade.Good);

			_context.Shell.Received().ShowError("failed");
			_trainer.Received(resets).ResetWords();
		}

		[Fact]
		public async Task Discarding_UsesTheHighestGradeWithoutReveal()
		{
			_trainer.GetCurrentWord().Returns(Word);

			_view.DiscardRequested += Raise.Event();

			await _trainer.Received().ReviewCurrentWordAsync(ReviewGrade.Easy);
		}

		[Fact]
		public async Task Undo_TakesTheCardBack()
		{
			_trainer.CanUndo.Returns(true);
			_trainer.UndoReviewAsync().Returns(Result.Success());
			_trainer.GetCurrentWord().Returns(Word);
			Reveal();
			Grade(ReviewGrade.Good);

			_view.UndoRequested += Raise.Event();

			await _trainer.Received().UndoReviewAsync();
			await _view.Received().ReturnCardToDeckAsync();
			_view.Received().TakeBackCard(true);
			_view.Received().DisplayNewWord("house");
		}

		[Fact]
		public async Task Undo_WithoutHistoryDoesNothing()
		{
			_view.UndoRequested += Raise.Event();

			await _trainer.DidNotReceive().UndoReviewAsync();
		}

		[Fact]
		public void TheEndOfARound_SummarisesTheSession()
		{
			_context.HasDecks(new DictionaryDto(1, "English", "en", AlgorithmCodes.WeightBased, 1));
			_trainer.GetCurrentWord().Returns(Word);
			Reveal();

			Grade(ReviewGrade.Again);

			_view.Received().DisplayTrainingMessage(Arg.Is<string>(text => text.StartsWith(string.Format(Constants.SessionSummary, 1, 1))));
		}

		[Fact]
		public async Task EarlyPractice_IsStartedOnRequest()
		{
			_view.EarlyPracticeRequested += Raise.Event();

			await _trainer.Received().StartEarlyPracticeAsync();
		}

		[Fact]
		public async Task Deleting_RequiresConfirmation()
		{
			_trainer.GetCurrentWord().Returns(Word);

			_view.DeleteWordRequested += Raise.Event();
			await _trainer.DidNotReceive().DeleteCurrentWordAsync();

			_view.ConfirmTrainingWordDeletion("house").Returns(true);
			_view.DeleteWordRequested += Raise.Event();

			await _trainer.Received().DeleteCurrentWordAsync();
			await _view.Received().AnimateDeletedWordAsync();
		}

		[Fact]
		public async Task AFailedDeletion_IsReported()
		{
			_trainer.GetCurrentWord().Returns(Word);
			_view.ConfirmTrainingWordDeletion("house").Returns(true);
			_trainer.DeleteCurrentWordAsync().Returns(Result.Failure("no"));

			_view.DeleteWordRequested += Raise.Event();

			_context.Shell.Received().ShowError("no");
			await _view.DidNotReceive().AnimateDeletedWordAsync();
		}

		[Fact]
		public void AnOfflineServer_IsReported()
		{
			_trainer.GetNewWordAsync().ThrowsAsync(PresenterContext.Unreachable());

			Enter();

			_context.Shell.Received().ShowError(Constants.ServerUnavailable);
		}

		private void Enter() => _view.TrainingPageEntered += Raise.Event();

		private void Reveal() => _view.ShowTranslationRequested += Raise.Event();

		private void Grade(ReviewGrade grade) => _view.GradeRequested += Raise.Event<EventHandler<ReviewGrade>>(_view, grade);
	}
}
