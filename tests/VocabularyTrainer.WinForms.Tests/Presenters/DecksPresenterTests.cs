using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Decks;
using VocabularyTrainer.WinForms.Features.Decks.NewDeck;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Tests.Support;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests
{
	public class DecksPresenterTests
	{
		private readonly PresenterContext _context = new();
		private readonly IDecksView _view = Substitute.For<IDecksView>();
		private readonly IAlgorithmCatalog _catalog = Substitute.For<IAlgorithmCatalog>();
		private readonly IAddDeckPrompt _prompt = Substitute.For<IAddDeckPrompt>();
		private readonly IWordTrainerService _trainer = Substitute.For<IWordTrainerService>();

		public DecksPresenterTests()
		{
			_catalog.GetAllAsync().Returns([new AlgorithmInfo("Fsrs", "FSRS", "", AlgorithmCost.Free, [])]);
			_view.SelectedDeckId.Returns(1);
			_view.InputDeckName.Returns(" Renamed ");
			_view.InputLanguageCode.Returns("de");
			_view.SelectedDeckColorRgb.Returns(0x010203);
			_ = new DecksPresenter(_view, _context.Shell, _context.DecksClient, _catalog, _prompt, _trainer,
				_context.Decks, _context.Runner);
		}

		[Fact]
		public async Task Entering_LoadsAlgorithmsOnceAndDecksEveryTime()
		{
			_view.MyDecksPageEntered += Raise.Event();
			_view.MyDecksPageEntered += Raise.Event();

			await _catalog.Received(1).GetAllAsync();
			await _context.DecksClient.Received(2).GetAllAsync();
		}

		[Fact]
		public async Task Adding_ACancelledDialog_CreatesNothing()
		{
			_view.AddDeckClickRequested += Raise.Event();

			await _context.DecksClient.DidNotReceive().AddAsync(Arg.Any<AddDeckRequest>());
		}

		[Fact]
		public async Task Adding_CreatesAndSelectsTheDeck()
		{
			Answers(new DeckInputEventArgs("New", "fr", "Fsrs", Color.FromArgb(1, 2, 3)));
			_context.DecksClient.AddAsync(Arg.Any<AddDeckRequest>())
				.Returns(Result<DeckDto>.Success(new DeckDto(7, "New", "fr", "Fsrs")));

			_view.AddDeckClickRequested += Raise.Event();

			await _context.DecksClient.Received().AddAsync(new AddDeckRequest("New", "fr", "Fsrs", 0x010203));
			_view.Received().SelectDeck(7);
		}

		[Theory]
		[InlineData(ResultErrorKind.Conflict, true)]
		[InlineData(ResultErrorKind.Unknown, false)]
		public void Adding_AFailure_IsReported(ResultErrorKind kind, bool duplicate)
		{
			Answers(new DeckInputEventArgs("New", null, "Fsrs", Color.Red));
			_context.DecksClient.AddAsync(Arg.Any<AddDeckRequest>())
				.Returns(Result<DeckDto>.Failure("original text", kind));

			_view.AddDeckClickRequested += Raise.Event();

			_context.Shell.Received().ShowError(duplicate ? Constants.DuplicateDeckName : "original text");
			_view.DidNotReceive().SelectDeck(Arg.Any<int>());
		}

		[Fact]
		public async Task Updating_KeepsTheDecksAlgorithmWhenNoneIsSelected()
		{
			await _context.Decks.RefreshAsync();
			_context.DecksClient.UpdateAsync(Arg.Any<UpdateDeckRequest>()).Returns(Result.Success());

			_view.UpdateDeckRequested += Raise.Event();

			await _context.DecksClient.Received().UpdateAsync(
				new UpdateDeckRequest(1, "Renamed", "de", AlgorithmCodes.WeightBased, 0x010203));
			_trainer.Received().ResetWords();
			_view.Received().CloseDeckSettings();
		}

		[Fact]
		public async Task Updating_RequiresAName()
		{
			_view.InputDeckName.Returns("   ");

			_view.UpdateDeckRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.DeckNameRequired);
			await _context.DecksClient.DidNotReceive().UpdateAsync(Arg.Any<UpdateDeckRequest>());
		}

		[Fact]
		public void Updating_AFailure_KeepsTheSettingsOpen()
		{
			_context.DecksClient.UpdateAsync(Arg.Any<UpdateDeckRequest>())
				.Returns(Result.Failure("taken", ResultErrorKind.Conflict));

			_view.UpdateDeckRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.DuplicateDeckName);
			_view.DidNotReceive().CloseDeckSettings();
		}

		[Fact]
		public async Task Deleting_TheLastDeck_RequestsConfirmation()
		{
			await _context.Decks.RefreshAsync();

			_view.DeleteDeckRequested += Raise.Event();

			_context.Shell.Received().Confirm(Arg.Any<string>());
			await _context.DecksClient.DidNotReceive().DeleteAsync(Arg.Any<int>());
		}

		[Theory]
		[InlineData(false, 0)]
		[InlineData(true, 1)]
		public async Task Deleting_FollowsTheConfirmation(bool confirmed, int deletions)
		{
			await TwoDecksAsync();
			_context.Shell.Confirm(Arg.Any<string>()).Returns(confirmed);
			_context.DecksClient.DeleteAsync(1).Returns(Result.Success());

			_view.DeleteDeckRequested += Raise.Event();

			await _context.DecksClient.Received(deletions).DeleteAsync(1);
			_trainer.Received(deletions).ResetWords();
		}

		[Fact]
		public async Task Deleting_AFailure_IsReported()
		{
			await TwoDecksAsync();
			_context.Shell.Confirm(Arg.Any<string>()).Returns(true);
			_context.DecksClient.DeleteAsync(1).Returns(Result.Failure("no"));

			_view.DeleteDeckRequested += Raise.Event();

			_context.Shell.Received().ShowError("no");
			_trainer.DidNotReceive().ResetWords();
		}

		private async Task TwoDecksAsync()
		{
			_context.HasDecks(new DeckDto(1, "A", "en", "Fsrs"), new DeckDto(2, "B", "en", "Fsrs"));
			await _context.Decks.RefreshAsync();
		}

		private void Answers(DeckInputEventArgs input) =>
			_prompt.ShowModal(Arg.Any<IWin32Window>(), Arg.Any<IReadOnlyList<CultureInfo>>(), Arg.Any<IReadOnlyList<AlgorithmInfo>>())
				.Returns(input);
	}

	public class AddCardPresenterTests
	{
		private readonly PresenterContext _context = new();
		private readonly IAddCardView _view = Substitute.For<IAddCardView>();
		private readonly IWordTrainerService _trainer = Substitute.For<IWordTrainerService>();

		public AddCardPresenterTests()
		{
			_view.ValidateAddWordInput().Returns(true);
			_view.SelectedDeckId.Returns(1);
			_view.InputWord.Returns("house");
			_view.InputTranslations.Returns([new WordTranslationDto("дом")]);
			_ = new AddCardPresenter(_view, _context.Shell, _trainer, _context.Decks, _context.Runner);
		}

		[Fact]
		public async Task AValidCard_IsAddedAndCounted()
		{
			await _context.Decks.RefreshAsync();
			_trainer.AddWordAsync(Arg.Any<AddWordRequest>()).Returns(Result.Success());

			_view.AddWordRequested += Raise.Event();

			await _view.Received().ClearAddWordInputAsync();
			Assert.Equal(3, _context.Decks.Find(1).WordCount);
		}

		[Fact]
		public async Task InvalidInput_IsNotSent()
		{
			_view.ValidateAddWordInput().Returns(false);

			_view.AddWordRequested += Raise.Event();

			await _trainer.DidNotReceive().AddWordAsync(Arg.Any<AddWordRequest>());
		}

		[Fact]
		public void WithoutADeck_TheViewIsTold()
		{
			_view.SelectedDeckId.Returns((int?)null);

			_view.AddWordRequested += Raise.Event();

			_view.Received().ShowAddingDeckError(Constants.NoDeckAvailable);
		}

		[Fact]
		public async Task AFailure_KeepsTheInput()
		{
			_trainer.AddWordAsync(Arg.Any<AddWordRequest>()).Returns(Result.Failure("duplicate"));

			_view.AddWordRequested += Raise.Event();

			_context.Shell.Received().ShowError("duplicate");
			await _view.DidNotReceive().ClearAddWordInputAsync();
		}
	}
}
