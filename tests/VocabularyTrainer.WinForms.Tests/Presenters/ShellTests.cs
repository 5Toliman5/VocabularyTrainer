using VocabularyTrainer.Client.Core.Services;
using Common;
using Common.Wrappers;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Tests.Support;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests
{
	public class ShellTests
	{
		private readonly PresenterContext _context = new();

		[Fact]
		public async Task Catalog_PushesTheDecksToTheWindowAndCountsAddedWords()
		{
			await _context.Decks.RefreshAsync();
			_context.Decks.CountAddedWord(1);
			_context.Decks.CountAddedWord(99);

			Assert.Equal(3, _context.Decks.Find(1).WordCount);
			Assert.Null(_context.Decks.Find(99));
			_context.Shell.Received(2).LoadDictionaries(Arg.Any<IReadOnlyList<DictionaryDto>>());
		}

		[Fact]
		public async Task Runner_IgnoresAnActionWhileAnotherIsRunning()
		{
			var release = new TaskCompletionSource();
			var secondRan = false;

			var first = _context.Runner.RunAsync(() => release.Task);
			await _context.Runner.RunAsync(() =>
			{
				secondRan = true;
				return Task.CompletedTask;
			});
			release.SetResult();
			await first;

			Assert.False(secondRan);
			_context.Shell.Received(1).SetBusy(true);
			_context.Shell.Received(1).SetBusy(false);
		}

		[Fact]
		public async Task Runner_RestartsWhenTheSessionExpired()
		{
			await _context.Runner.RunAsync(() => throw new SessionExpiredException());

			_context.Shell.Received().ShowError(Constants.SessionExpired);
			_context.Shell.Received().RestartApplication();
		}

		[Fact]
		public async Task Runner_ReportsAnUnreachableServerAndUnexpectedErrors()
		{
			await _context.Runner.RunAsync(() => throw PresenterContext.Unreachable());
			await _context.Runner.RunAsync(() => throw new InvalidOperationException("boom"));

			_context.Shell.Received().ShowError(Constants.ServerUnavailable);
			_context.Shell.Received().ShowError(string.Format(Constants.UnexpectedError, "boom"));
		}

		[Theory]
		[InlineData(ErrorCodes.Dictionary.NotFound)]
		[InlineData(ErrorCodes.Dictionary.AlreadyExists)]
		[InlineData(ErrorCodes.Dictionary.LastRemaining)]
		[InlineData(ErrorCodes.Training.InvalidGrade)]
		public void ResultMessages_ReplaceKnownCodesWithClientTexts(string code)
		{
			var message = ResultMessages.DisplayError(Result.Failure("server text", ResultErrorKind.Validation, code));

			Assert.NotEqual("server text", message);
			Assert.NotEmpty(message);
		}

		[Fact]
		public void ResultMessages_KeepTheServerTextOtherwise()
		{
			Assert.Equal("server text", ResultMessages.DisplayError(Result.Failure("server text")));
		}
	}
}
