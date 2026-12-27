using Common;
using Common.Wrappers;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Words;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Tests.Support;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests
{
	public class MyWordsPresenterTests
	{
		private readonly PresenterContext _context = new();
		private readonly IMyWordsView _view = Substitute.For<IMyWordsView>();
		private readonly IWordsClient _words = Substitute.For<IWordsClient>();
		private readonly IWordTrainerService _trainer = Substitute.For<IWordTrainerService>();

		private static readonly WordDto Word = new() { Id = 5, DictionaryId = 1, Value = "house", Translations = [new("дом")] };
		private static readonly UpdateWordRequest Edit = new(5, "home", [new("дом")], default);

		public MyWordsPresenterTests()
		{
			_view.MyWordsDictionaryId.Returns((int?)null);
			_view.MyWordsDateFrom.Returns((DateTime?)null);
			_view.MyWordsDateTo.Returns((DateTime?)null);
			_view.SelectedMyWordsWord.Returns((WordDto)null);
			Returns(Page(1, Word));
			_ = new MyWordsPresenter(_view, _context.Shell, _words, _trainer, _context.Decks, _context.Runner,
				NullLogger<MyWordsPresenter>.Instance);
		}

		[Fact]
		public void Entering_LoadsTheFirstPage()
		{
			_view.MyWordsPageEntered += Raise.Event();

			_view.Received().LoadMyWordsPage(Arg.Is<PagedResult<WordDto>>(page => page.Items.Count == 1), false);
			_view.Received().SetMyWordsLoading(false);
		}

		[Theory]
		[InlineData(0, true)]
		[InlineData(3, false)]
		public void AnEmptyResult_TellsAnEmptyCollectionFromNoMatches(int total, bool collectionEmpty)
		{
			_words.GetPagedAsync(Arg.Any<GetWordsPagedRequest>()).Returns(
				call => Page(call.Arg<GetWordsPagedRequest>().PageSize == 1 ? total : 0));

			_view.MyWordsPageEntered += Raise.Event();

			var expected = collectionEmpty ? Constants.MyWordsEmptyCollection : Constants.MyWordsNoMatches;
			_view.Received().ShowMyWordsStatus(expected, false);
			_view.Received().ShowMyWordDetails(null, Constants.MyWordsNoDetails);
		}

		[Fact]
		public async Task ApplyingFilters_SendsThem()
		{
			_view.MyWordsDictionaryId.Returns(1);
			_view.MyWordsSearch.Returns("ho");
			_view.MyWordsLanguage.Returns("en");

			_view.ApplyWordFilterRequested += Raise.Event();

			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r =>
				r.DictionaryId == 1 && r.Search == "ho" && r.Language == "en" && r.Page == 1 && r.PageSize == 50));
		}

		[Fact]
		public async Task ApplyingAReversedDateRange_IsRejected()
		{
			_view.MyWordsDateFrom.Returns(new DateTime(2026, 2, 1));
			_view.MyWordsDateTo.Returns(new DateTime(2026, 1, 1));

			_view.ApplyWordFilterRequested += Raise.Event();

			_view.Received().ShowMyWordsDateError(Constants.InvalidDates);
			await _words.DidNotReceive().GetPagedAsync(Arg.Any<GetWordsPagedRequest>());
		}

		[Theory]
		[InlineData(WordFilter.Search)]
		[InlineData(WordFilter.Deck)]
		[InlineData(WordFilter.Language)]
		[InlineData(WordFilter.From)]
		[InlineData(WordFilter.To)]
		public async Task RemovingAFilter_ReloadsWithoutIt(WordFilter filter)
		{
			_view.MyWordsDictionaryId.Returns(1);
			_view.MyWordsSearch.Returns("ho");
			_view.MyWordsLanguage.Returns("en");
			_view.MyWordsDateFrom.Returns(new DateTime(2026, 1, 1));
			_view.MyWordsDateTo.Returns(new DateTime(2026, 2, 1));
			_view.ApplyWordFilterRequested += Raise.Event();
			_words.ClearReceivedCalls();

			_view.RemoveMyWordsFilterRequested += Raise.Event<EventHandler<WordFilter>>(_view, filter);

			_view.Received().ClearMyWordsFilter(filter);
			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r =>
				(r.Search == null) == (filter == WordFilter.Search)
				&& (r.DictionaryId == null) == (filter == WordFilter.Deck)
				&& (r.Language == null) == (filter == WordFilter.Language)
				&& (r.DateFrom == null) == (filter == WordFilter.From)
				&& (r.DateTo == null) == (filter == WordFilter.To)));
		}

		[Fact]
		public async Task SortingByTheSameColumnTwice_ReversesTheOrder()
		{
			Sort(WordSortBy.Value);
			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r => r.SortBy == WordSortBy.Value && !r.SortDesc));

			Sort(WordSortBy.Value);
			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r => r.SortBy == WordSortBy.Value && r.SortDesc));
		}

		[Fact]
		public async Task Reset_RestoresTheDefaults()
		{
			Sort(WordSortBy.Value);
			_words.ClearReceivedCalls();

			_view.ResetWordFilterRequested += Raise.Event();

			_view.Received().ResetMyWordsFilters();
			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r => r.SortBy == WordSortBy.DateAdded && r.SortDesc));
		}

		[Fact]
		public async Task ChangingThePageSize_ReloadsFromTheStart()
		{
			_view.MyWordsPageSizeChanged += Raise.Event();

			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r => r.Page == 1));
		}

		[Fact]
		public async Task NextPage_IsAppended()
		{
			_view.NextWordPageRequested += Raise.Event();

			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r => r.Page == 2));
			_view.Received().LoadMyWordsPage(Arg.Any<PagedResult<WordDto>>(), true);
		}

		[Fact]
		public async Task AFailedAppend_IsRetriedAsAnAppend()
		{
			_words.GetPagedAsync(Arg.Any<GetWordsPagedRequest>()).ThrowsAsync(PresenterContext.Unreachable());
			_view.NextWordPageRequested += Raise.Event();
			_view.Received().ShowMyWordsStatus(Constants.MyWordsLoadMoreFailed, true);

			Returns(Page(1, Word));
			_view.RetryMyWordsRequested += Raise.Event();

			_view.Received().LoadMyWordsPage(Arg.Any<PagedResult<WordDto>>(), true);
			await _context.Dictionaries.DidNotReceive().GetAllAsync();
		}

		[Fact]
		public void AFailedDeckRefresh_MarksTheResultsStale()
		{
			_context.Dictionaries.GetAllAsync().ThrowsAsync(PresenterContext.Unreachable());

			_view.MyWordsPageEntered += Raise.Event();

			_view.Received().ShowMyWordsStatus(Constants.MyWordsStaleResults, true, true);
			_context.Shell.Received().ShowError(Constants.ServerUnavailable);
		}

		[Fact]
		public async Task AFilterOnADeletedDeck_IsDropped()
		{
			_view.MyWordsDictionaryId.Returns(9);
			_view.ApplyWordFilterRequested += Raise.Event();
			_words.ClearReceivedCalls();

			_view.MyWordsPageEntered += Raise.Event();

			_context.Shell.Received().ShowError(Constants.MyWordsDeckUnavailable);
			await _words.Received().GetPagedAsync(Arg.Is<GetWordsPagedRequest>(r => r.DictionaryId == null));
		}

		[Fact]
		public void Selection_ShowsTheDetails()
		{
			Select();
			_words.GetByIdAsync(5).Returns(Word);

			_view.MyWordsSelectionChanged += Raise.Event();

			_view.Received().ShowMyWordDetails(Word, Constants.MyWordsUnavailableWord);
		}

		[Fact]
		public void Selection_OfNothing_AsksToSelectAWord()
		{
			_view.MyWordsSelectionChanged += Raise.Event();

			_view.Received().ShowMyWordDetails(null, Constants.MyWordsSelectWord);
		}

		[Fact]
		public void Selection_ThatFailsToLoad_OffersARetry()
		{
			Select();
			_words.GetByIdAsync(5).ThrowsAsync(PresenterContext.Unreachable());

			_view.MyWordsSelectionChanged += Raise.Event();

			_view.Received().ShowMyWordDetails(null, Constants.MyWordsDetailsFailed, true);
		}

		[Fact]
		public void Selection_WithAnExpiredSession_Restarts()
		{
			Select();
			_words.GetByIdAsync(5).ThrowsAsync(new SessionExpiredException());

			_view.MyWordsSelectionChanged += Raise.Event();

			_context.Shell.Received().RestartApplication();
		}

		[Fact]
		public void Selection_IgnoresALateAnswerForAnEarlierWord()
		{
			var slow = new TaskCompletionSource<WordDto>();
			Select();
			_words.GetByIdAsync(5).Returns(slow.Task, Task.FromResult(Word with { Value = "second" }));
			_view.MyWordsSelectionChanged += Raise.Event();
			_view.MyWordsSelectionChanged += Raise.Event();

			slow.SetResult(Word);

			_view.DidNotReceive().ShowMyWordDetails(Word, Arg.Any<string>());
		}

		[Fact]
		public async Task Editing_SavesReloadsAndReportsAMovedWord()
		{
			Select();
			_words.GetByIdAsync(5).Returns(Word);
			_view.EditWord(Word).Returns(Edit);
			_words.UpdateAsync(Edit).Returns(Result.Success());
			_view.SelectMyWord(5, Arg.Any<int>()).Returns(false);

			_view.EditWordRequested += Raise.Event();

			await _words.Received().UpdateAsync(Edit);
			_trainer.Received().ResetWords();
			_view.Received().ShowMyWordsStatus(Constants.MyWordsSavedMoved, false);
		}

		[Fact]
		public async Task Editing_ReopensTheFormAfterACorrectableError()
		{
			Select();
			_words.GetByIdAsync(5).Returns(Word);
			_view.EditWord(Arg.Any<WordDto>()).Returns(Edit, (UpdateWordRequest)null);
			_words.UpdateAsync(Edit).Returns(Result.Failure("duplicate", ResultErrorKind.Conflict));

			_view.EditWordRequested += Raise.Event();

			_context.Shell.Received().ShowError("duplicate");
			_view.Received().EditWord(Arg.Is<WordDto>(word => word.Value == "home"));
			await _words.DidNotReceive().GetPagedAsync(Arg.Any<GetWordsPagedRequest>());
		}

		[Fact]
		public async Task Editing_AStaleWord_ReloadsInsteadOfRetrying()
		{
			Select();
			_words.GetByIdAsync(5).Returns(Word);
			_view.EditWord(Word).Returns(Edit);
			_words.UpdateAsync(Edit).Returns(Result.Failure("stale", ResultErrorKind.Conflict, ErrorCodes.Word.Stale));

			_view.EditWordRequested += Raise.Event();

			_view.Received(1).EditWord(Arg.Any<WordDto>());
			await _words.Received().GetPagedAsync(Arg.Any<GetWordsPagedRequest>());
		}

		[Fact]
		public void Editing_AMissingWord_IsReported()
		{
			Select();
			_words.GetByIdAsync(5).Returns((WordDto)null);

			_view.EditWordRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.MissingWord);
		}

		[Fact]
		public async Task Editing_RestoresThePagesThatWereLoaded()
		{
			_words.GetPagedAsync(Arg.Any<GetWordsPagedRequest>()).Returns(call =>
			{
				var page = call.Arg<GetWordsPagedRequest>().Page;
				return new PagedResult<WordDto>([Word with { Id = page }], 100, page, 50);
			});
			_view.NextWordPageRequested += Raise.Event();
			Select();
			_words.GetByIdAsync(5).Returns((WordDto)null);

			_view.EditWordRequested += Raise.Event();

			_view.Received().LoadMyWordsPage(Arg.Is<PagedResult<WordDto>>(result => result.Items.Count == 2), false);
			await _words.Received().GetByIdAsync(5);
		}

		[Fact]
		public async Task Deleting_ReloadsTheList()
		{
			Select();
			_words.DeleteAsync(5).Returns(Result.Success());

			_view.DeleteMyWordsWordRequested += Raise.Event();

			_trainer.Received().ResetWords();
			await _words.Received().GetPagedAsync(Arg.Any<GetWordsPagedRequest>());
		}

		[Fact]
		public async Task AFailedDeletion_IsReported()
		{
			Select();
			_words.DeleteAsync(5).Returns(Result.Failure("no"));

			_view.DeleteMyWordsWordRequested += Raise.Event();

			_context.Shell.Received().ShowError("no");
			await _words.DidNotReceive().GetPagedAsync(Arg.Any<GetWordsPagedRequest>());
		}

		private static PagedResult<WordDto> Page(int total, params WordDto[] words) => new(words, total, 1, 50);

		private void Returns(PagedResult<WordDto> page) =>
			_words.GetPagedAsync(Arg.Any<GetWordsPagedRequest>()).Returns(Task.FromResult(page));

		private void Select() => _view.SelectedMyWordsWord.Returns(Word);

		private void Sort(WordSortBy sortBy) => _view.MyWordsSortChanged += Raise.Event<EventHandler<WordSortBy>>(_view, sortBy);
	}
}
