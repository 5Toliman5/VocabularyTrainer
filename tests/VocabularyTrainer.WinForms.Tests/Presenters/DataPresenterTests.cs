using NSubstitute.ExceptionExtensions;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.WinForms.Features.Data;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Tests.Support;

namespace VocabularyTrainer.WinForms.Tests.PresenterTests
{
	public class DataPresenterTests
	{
		private readonly PresenterContext _context = new();
		private readonly IDataView _view = Substitute.For<IDataView>();
		private readonly ILocalData _data = Substitute.For<ILocalData>();

		public DataPresenterTests()
		{
			_view.AskCopyTarget().Returns("copy.db");
			_view.AskCopySource().Returns("copy.db");
			_context.Shell.Confirm(Arg.Any<string>()).Returns(true);
			_ = new DataPresenter(_view, _context.Shell, _data, _context.Runner);
		}

		[Fact]
		public async Task SavingACopy_WritesTheChosenFile()
		{
			_view.SaveCopyRequested += Raise.Event();

			await _data.Received().BackupAsync("copy.db");
			_context.Shell.Received().ShowInfo(Constants.CopySaved);
		}

		[Fact]
		public async Task Restoring_ReplacesTheDatabaseAndStartsAnew()
		{
			_view.RestoreRequested += Raise.Event();

			await _data.Received().RestoreAsync("copy.db");
			_context.Shell.Received().ShowInfo(Constants.CopyRestored);
			_context.Shell.Received().RestartApplication();
		}

		[Fact]
		public async Task GivingUp_ChangesNothing()
		{
			_view.AskCopyTarget().Returns((string)null);
			_context.Shell.Confirm(Arg.Any<string>()).Returns(false);

			_view.SaveCopyRequested += Raise.Event();
			_view.RestoreRequested += Raise.Event();

			await _data.DidNotReceiveWithAnyArgs().BackupAsync(default);
			await _data.DidNotReceiveWithAnyArgs().RestoreAsync(default);
		}

		[Fact]
		public void ARefusedCopy_IsExplainedAndNothingRestarts()
		{
			_data.RestoreAsync("copy.db").ThrowsAsync(new LocalDataException(LocalDataError.Foreign));

			_view.RestoreRequested += Raise.Event();

			_context.Shell.Received().ShowError(Constants.LocalDataForeign);
			_context.Shell.DidNotReceive().RestartApplication();
		}
	}
}
