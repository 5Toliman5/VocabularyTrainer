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
		private readonly IAddDictionaryPrompt _prompt = Substitute.For<IAddDictionaryPrompt>();
		private readonly IWordTrainerService _trainer = Substitute.For<IWordTrainerService>();

		public DecksPresenterTests()
		{
			_catalog.GetAllAsync().Returns([new AlgorithmInfo("Fsrs", "FSRS", "", AlgorithmCost.Free, [])]);
			_view.SelectedDeckId.Returns(1);
			_view.InputDictionaryName.Returns(" Renamed ");
			_view.InputLanguageCode.Returns("de");
			_view.SelectedDictionaryColorRgb.Returns(0x010203);
			_ = new DecksPresenter(_view, _context.Shell, _context.Dictionaries, _catalog, _prompt, _trainer,
				_context.Decks, _context.Runner);
		}

		[Fact]
		public async Task Entering_LoadsAlgorithmsOnceAndDecksEveryTime()
		{
			_view.MyDictionariesPageEntered += Raise.Event();
			_view.MyDictionariesPageEntered += Raise.Event();

			await _catalog.Received(1).GetAllAsync();
			await _context.Dictionaries.Received(2).GetAllAsync();
		}

		[Fact]
		public async Task Adding_ACancelledDialog_CreatesNothing()
		{
			_view.AddDictionaryClickRequested += Raise.Event();

			await _context.Dictionaries.DidNotReceive().AddAsync(Arg.Any<AddDictionaryRequest>());
		}

		[Fact]
		public async Task Adding_CreatesAndSelectsTheDeck()
		{
			Answers(new DictionaryInputEventArgs("New", "fr", "Fsrs", Color.FromArgb(1, 2, 3)));
			_context.Dictionaries.AddAsync(Arg.Any<AddDictionaryRequest>())
				.Returns(Result<DictionaryDto>.Success(new DictionaryDto(7, "New", "fr", "Fsrs")));

			_view.AddDictionaryClickRequested += Raise.Event();

			await _context.Dictionaries.Received().AddAsync(new AddDictionaryRequest("New", "fr", "Fsrs", 0x010203));
			_view.Received().SelectDeck(7);
		}

		[Theory]
		[InlineData(ResultErrorKind.Conflict, true)]
		[InlineData(ResultErrorKind.Unknown, false)]
		public void Adding_AFailure_IsReported(ResultErrorKind kind, bool duplicate)
		{
			Answers(new DictionaryInputEventArgs("New", null, "Fsrs", Color.Red));
			_context.Dictionaries.AddAsync(Arg.Any<AddDictionaryRequest>())
				.Returns(Result<DictionaryDto>.Failure("original text", kind));

			_view.AddDictionaryClickRequested += Raise.Event();

			_context.Shell.Received().ShowError(duplicate ? Constants.DuplicateDictionaryName : "original text");
			_view.DidNotReceive().SelectDeck(Arg.Any<int>());
		}

		[Fact]
		public async Task Updating_KeepsTheDecksAlgorithmWhenNoneIsSelected()
		{
			await _context.Decks.RefreshAsync();
			_context.Dictionaries.UpdateAsync(Arg.Any<UpdateDictionaryRequest>()).Returns(Result.Success());

			_view.UpdateDictionaryRequested += Raise.Event();

			await _context.Dictionaries.Received().UpdateAsync(
				new UpdateDictionaryRequest(1, "Renamed", "de", AlgorithmCodes.WeightBased, 0x010203));
			_trainer.Received().ResetWords();
			_view.Received().CloseDeckSettings();
		}

		[Fact]
		public async Task Updating_RequiresAName()
		{
			_view.InputDictionaryName.Returns("   ");

			_view.UpdateDictionaryRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.DictionaryNameRequired);
			await _context.Dictionaries.DidNotReceive().UpdateAsync(Arg.Any<UpdateDictionaryRequest>());
		}

		[Fact]
		public void Updating_AFailure_KeepsTheSettingsOpen()
		{
			_context.Dictionaries.UpdateAsync(Arg.Any<UpdateDictionaryRequest>())
				.Returns(Result.Failure("taken", ResultErrorKind.Conflict));

			_view.UpdateDictionaryRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.DuplicateDictionaryName);
			_view.DidNotReceive().CloseDeckSettings();
		}

		[Fact]
		public async Task Deleting_TheLastDeck_RequestsConfirmation()
		{
			await _context.Decks.RefreshAsync();

			_view.DeleteDictionaryRequested += Raise.Event();

			_context.Shell.Received().Confirm(Arg.Any<string>());
			await _context.Dictionaries.DidNotReceive().DeleteAsync(Arg.Any<int>());
		}

		[Theory]
		[InlineData(false, 0)]
		[InlineData(true, 1)]
		public async Task Deleting_FollowsTheConfirmation(bool confirmed, int deletions)
		{
			await TwoDecksAsync();
			_context.Shell.Confirm(Arg.Any<string>()).Returns(confirmed);
			_context.Dictionaries.DeleteAsync(1).Returns(Result.Success());

			_view.DeleteDictionaryRequested += Raise.Event();

			await _context.Dictionaries.Received(deletions).DeleteAsync(1);
			_trainer.Received(deletions).ResetWords();
		}

		[Fact]
		public async Task Deleting_AFailure_IsReported()
		{
			await TwoDecksAsync();
			_context.Shell.Confirm(Arg.Any<string>()).Returns(true);
			_context.Dictionaries.DeleteAsync(1).Returns(Result.Failure("no"));

			_view.DeleteDictionaryRequested += Raise.Event();

			_context.Shell.Received().ShowError("no");
			_trainer.DidNotReceive().ResetWords();
		}

		private async Task TwoDecksAsync()
		{
			_context.HasDecks(new DictionaryDto(1, "A", "en", "Fsrs"), new DictionaryDto(2, "B", "en", "Fsrs"));
			await _context.Decks.RefreshAsync();
		}

		private void Answers(DictionaryInputEventArgs input) =>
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

			_view.Received().ShowAddingDictionaryError(Constants.NoDictionaryAvailable);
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
