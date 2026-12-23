using Common.Wrappers;
using Microsoft.Extensions.Logging;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.ApiClient;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.WinApp.Presenter.AddDictionary;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp.Presenter.Main
{
	public partial class MainFormPresenter : IDisposable
	{
		private readonly IMainFormView _view;
		private readonly IAccountClient _accountClient;
		private readonly IAccountSettingsClient _accountSettingsClient;
		private readonly IWordTrainerService _wordTrainerService;
		private readonly IDictionariesClient _dictionariesClient;
		private readonly IWordsClient _wordsClient;
		private readonly IAlgorithmCatalog _algorithmCatalog;
		private readonly ILogger<MainFormPresenter> _logger;
		private readonly AddDictionaryFormPresenter _addDictionaryFormPresenter;

		private bool _isBusy;
		private UserModel _user;
		private List<DictionaryDto> _dictionaries = [];
		private IReadOnlyList<AlgorithmInfo> _algorithms = [];

		public MainFormPresenter(
			IMainFormView view,
			IAccountClient accountClient,
			IAccountSettingsClient accountSettingsClient,
			IWordTrainerService wordTrainerService,
			IDictionariesClient dictionariesClient,
			IWordsClient wordsClient,
			IAlgorithmCatalog algorithmCatalog,
			AddDictionaryFormPresenter addDictionaryFormPresenter,
			ILogger<MainFormPresenter> logger)
		{
			_view = view;
			_accountClient = accountClient;
			_accountSettingsClient = accountSettingsClient;
			_wordTrainerService = wordTrainerService;
			_dictionariesClient = dictionariesClient;
			_wordsClient = wordsClient;
			_algorithmCatalog = algorithmCatalog;
			_addDictionaryFormPresenter = addDictionaryFormPresenter;
			_logger = logger;

			// The presenter is only created after the startup sign-in succeeded.
			_user = accountClient.CurrentUser ?? throw new InvalidOperationException("No user is signed in.");
			_view.SetCurrentUser(_user);

			SubscribeToEvents();
		}

		public void Dispose()
		{
			_view.TrainingPageEntered -= OnTrainingPageEntered;
			_view.GradeRequested -= OnGradeRequested;
			_view.DiscardRequested -= OnDiscardRequested;
			_view.EarlyPracticeRequested -= OnEarlyPracticeRequested;
			_view.LogoutRequested -= OnLogoutRequested;
			_view.TrainingDictionaryChanged -= OnTrainingDictionaryChanged;
			_view.AddWordRequested -= OnAddWordRequested;
			_view.ShowNextWordRequested -= OnShowNextWordRequested;
			_view.ShowTranslationRequested -= OnShowTranslationRequested;
			_view.DeleteWordRequested -= OnDeleteWordRequested;
			_view.AddDictionaryClickRequested -= OnAddDictionaryClickRequested;
			_view.UpdateDictionaryRequested -= OnUpdateDictionaryRequested;
			_view.DeleteDictionaryRequested -= OnDeleteDictionaryRequested;
			_view.MyDictionariesPageEntered -= OnMyDictionariesPageEntered;
			_view.MyWordsPageEntered -= OnMyWordsPageEntered;
			_view.ApplyWordFilterRequested -= OnApplyWordFilterRequested;
			_view.PreviousWordPageRequested -= OnPreviousWordPageRequested;
			_view.NextWordPageRequested -= OnNextWordPageRequested;
			_view.EditWordRequested -= OnEditWordRequested;
			_view.DeleteMyWordsWordRequested -= OnDeleteMyWordsWordRequested;
			_view.MyWordsSortChanged -= OnMyWordsSortChanged;
			_view.ResetWordFilterRequested -= OnResetWordFilterRequested;
			_view.MyWordsSelectionChanged -= OnMyWordsSelectionChanged;
			_view.MyWordsPageSizeChanged -= OnMyWordsPageSizeChanged;
			_view.RetryMyWordsRequested -= OnRetryMyWordsRequested;
			_view.RemoveMyWordsFilterRequested -= OnRemoveMyWordsFilterRequested;
			_view.AccountPageEntered -= OnAccountPageEntered;
			_view.SaveDisplayNameRequested -= OnSaveDisplayNameRequested;
			_view.ChangePasswordRequested -= OnChangePasswordRequested;
			_view.SendLinkEmailCodeRequested -= OnSendLinkEmailCodeRequested;
			_view.LinkEmailRequested -= OnLinkEmailRequested;
			_view.UnlinkIdentityRequested -= OnUnlinkIdentityRequested;
			_view.SignOutEverywhereRequested -= OnSignOutEverywhereRequested;
		}

		private void SubscribeToEvents()
		{
			_view.TrainingPageEntered += OnTrainingPageEntered;
			_view.GradeRequested += OnGradeRequested;
			_view.DiscardRequested += OnDiscardRequested;
			_view.EarlyPracticeRequested += OnEarlyPracticeRequested;
			_view.LogoutRequested += OnLogoutRequested;
			_view.TrainingDictionaryChanged += OnTrainingDictionaryChanged;
			_view.AddWordRequested += OnAddWordRequested;
			_view.ShowNextWordRequested += OnShowNextWordRequested;
			_view.ShowTranslationRequested += OnShowTranslationRequested;
			_view.DeleteWordRequested += OnDeleteWordRequested;
			_view.AddDictionaryClickRequested += OnAddDictionaryClickRequested;
			_view.UpdateDictionaryRequested += OnUpdateDictionaryRequested;
			_view.DeleteDictionaryRequested += OnDeleteDictionaryRequested;
			_view.MyDictionariesPageEntered += OnMyDictionariesPageEntered;
			_view.MyWordsPageEntered += OnMyWordsPageEntered;
			_view.ApplyWordFilterRequested += OnApplyWordFilterRequested;
			_view.PreviousWordPageRequested += OnPreviousWordPageRequested;
			_view.NextWordPageRequested += OnNextWordPageRequested;
			_view.EditWordRequested += OnEditWordRequested;
			_view.DeleteMyWordsWordRequested += OnDeleteMyWordsWordRequested;
			_view.MyWordsSortChanged += OnMyWordsSortChanged;
			_view.ResetWordFilterRequested += OnResetWordFilterRequested;
			_view.MyWordsSelectionChanged += OnMyWordsSelectionChanged;
			_view.MyWordsPageSizeChanged += OnMyWordsPageSizeChanged;
			_view.RetryMyWordsRequested += OnRetryMyWordsRequested;
			_view.RemoveMyWordsFilterRequested += OnRemoveMyWordsFilterRequested;
			_view.AccountPageEntered += OnAccountPageEntered;
			_view.SaveDisplayNameRequested += OnSaveDisplayNameRequested;
			_view.ChangePasswordRequested += OnChangePasswordRequested;
			_view.SendLinkEmailCodeRequested += OnSendLinkEmailCodeRequested;
			_view.LinkEmailRequested += OnLinkEmailRequested;
			_view.UnlinkIdentityRequested += OnUnlinkIdentityRequested;
			_view.SignOutEverywhereRequested += OnSignOutEverywhereRequested;
		}

		private async Task ExecuteIfFreeAsync(Func<Task> action)
		{
			if (_isBusy) return;
			try
			{
				_isBusy = true;
				_view.SetTrainingBusy(true);
				await action();
			}
			catch (SessionExpiredException)
			{
				_view.ShowError(Constants.SessionExpired);
				_view.RestartApplication();
			}
			catch (Exception ex) when (ApiFailures.IsUnreachable(ex))
			{
				_logger.LogError(ex, "API request failed");
				_view.ShowError(Constants.ServerUnavailable);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Unexpected error");
				_view.ShowError(string.Format(Constants.UnexpectedError, ex.Message));
			}
			finally
			{
				_isBusy = false;
				_view.SetTrainingBusy(false);
			}
		}

		private static string DisplayError(IResult result)
		{
			return result.ErrorCode switch
			{
				"dictionary.not_found" => Constants.DeckNotFound,
				"dictionary.already_exists" => Constants.DuplicateDictionaryName,
				"dictionary.last_remaining" => Constants.CannotDeleteLastDictionary,
				"training.invalid_grade" => Constants.UnsupportedDeckGrade,
				_ => result.ErrorMessage
			};
		}

		private async void OnLogoutRequested(object? sender, EventArgs e)
		{
			await ExecuteIfFreeAsync(async () =>
			{
				await _accountClient.LogoutAsync();
				_view.RestartApplication();
			});
		}

		private async Task RefreshDictionariesAsync()
		{
			_dictionaries = await _dictionariesClient.GetAllAsync();
			_view.LoadDictionaries(_dictionaries);
		}

		private async Task EnsureAlgorithmsLoadedAsync()
		{
			if (_algorithms.Count > 0)
			{
				return;
			}

			_algorithms = await _algorithmCatalog.GetAllAsync();
			_view.LoadAlgorithms(_algorithms);
		}

		private string ResolveAlgorithmCodeForUpdate(int dictionaryId)
		{
			var selected = _view.SelectedDictionaryAlgorithmCode;

			if (!string.IsNullOrEmpty(selected))
			{
				return selected;
			}

			var dictionary = _dictionaries.FirstOrDefault(d => d.Id == dictionaryId);
			return dictionary?.AlgorithmCode ?? AlgorithmCodes.Default;
		}
	}
}

