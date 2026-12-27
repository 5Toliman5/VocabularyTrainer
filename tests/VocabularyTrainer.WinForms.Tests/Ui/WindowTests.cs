using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.WinForms.Features.Decks.NewDeck;
using VocabularyTrainer.WinForms.Features.Login;
using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Features.Training.Table;
using VocabularyTrainer.WinForms.Features.Words;

namespace VocabularyTrainer.WinForms.Tests.UiTests
{
	// Smoke tests: the windows are built, filled and painted off screen, without opening any dialog.
	public class WindowTests
	{
		private static readonly DictionaryDto[] Decks =
		[
			new(1, "English", "en", AlgorithmCodes.WeightBased, 3, 0x336699),
			new(2, "Spanish", "es", AlgorithmCodes.Sm2),
		];

		private static readonly WordDto Word = new()
		{
			Id = 1, DictionaryId = 1, DictionaryName = "English", Value = "house", LanguageCode = "en",
			Translations = [new("дом"), new("building", TranslationKind.Explanation)],
			DateAdded = DateTime.UtcNow, DateModified = DateTime.UtcNow,
		};

		[WinFormsFact]
		public void MainWindow_ShowsDataOnEveryPage()
		{
			using var form = new MainForm();

			// A user id no real account has, so nothing of the developer's preferences is read.
			form.SetCurrentUser(new UserModel(-1, "Tester"));
			form.LoadDictionaries(Decks);
			form.SetBusy(true);
			form.SetBusy(false);

			var training = form.TrainingView;
			training.SetTrainingAlgorithm(AlgorithmCodes.Sm2);
			training.SetTrainingDeckRemaining(2);
			training.SetCurrentWordDictionary("English");
			training.DisplayNewWord("house");
			training.SetGrades([ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy]);
			training.DisplayTranslation("дом");
			training.SetShowNextButtonText("Next");
			training.SetNextTrainingDue(DateTime.UtcNow.AddDays(1));
			training.SetEarlyPracticeAvailable(true);
			training.SetTrainingQueueEmpty(true);
			training.ClearShowWordOutput();
			training.ResetTrainingTable();
			Assert.Null(training.SelectedTrainingDictionaryId);

			var decks = form.DecksView;
			decks.LoadAlgorithms([new AlgorithmInfo("Sm2", "SM-2", "", AlgorithmCost.Free, [])]);
			decks.EnsureDeckSelected();
			decks.SelectDeck(2);
			decks.CloseDeckSettings();
			Assert.Equal(2, decks.SelectedDeckId);
			Assert.NotEmpty(decks.NeutralCultures);
			Assert.Empty(form.AddCardView.InputWord);
			form.AddCardView.ShowAddingDictionaryError("error");

			var words = form.MyWordsView;
			words.LoadMyWordsPage(new PagedResult<WordDto>([Word], 2, 1, 1));
			words.LoadMyWordsPage(new PagedResult<WordDto>([Word with { Id = 2 }], 2, 2, 1), append: true);
			words.ShowMyWordDetails(Word, "unavailable");
			words.ShowMyWordDetails(null, "failed", canRetry: true);
			words.ShowMyWordsFilters(new GetWordsPagedRequest { Search = "ho", DictionaryId = 1, Language = "en" });
			words.ClearMyWordsFilter(WordFilter.Search);
			words.SetMyWordsLoading(true);
			words.SetMyWordsLoading(false);
			words.ShowMyWordsStatus("stale", true, stale: true);
			words.ShowMyWordsDateError("dates");
			words.ResetMyWordsFilters();
			Assert.Null(words.MyWordsDictionaryId);
			Assert.True(words.MyWordsPageSize > 0);

			var account = form.AccountView;
			account.LoadIdentities([new UserIdentityDto(1, "email", "a@example.com", DateTime.UtcNow, null)]);
			account.ClearPasswordInputs();
			account.ClearLinkEmailInputs();
			Assert.Empty(account.InputNewPassword);

			Paint(form);
		}

		[WinFormsFact]
		public async Task TrainingActions_KeepTheirAppearanceDuringDiscard()
		{
			if (!CardAnimation.EnabledInSystem()) return;

			using var form = new MainForm();
			ShowOffScreen(form);
			var training = form.TrainingView;
			var deck = Descendants(form).OfType<FlashcardDeck>().Single();
			var reveal = Descendants(form).OfType<Button>().Single(button => button.Name == "ShowTranslationButton");
			training.DisplayNewWord("house");
			deck.FinishAnimation();
			training.DisplayTranslation("дом");
			deck.FinishAnimation();
			var caption = reveal.Text;
			var color = reveal.BackColor;

			form.SetBusy(true);
			var discard = training.AnimateDiscardedWordAsync();
			Assert.True(deck.IsAnimating);
			Assert.False(reveal.Enabled);
			Assert.Equal(caption, reveal.Text);
			Assert.Equal(color, reveal.BackColor);

			deck.FinishAnimation();
			await discard;
		}

		[WinFormsFact]
		public void MainWindow_PaintsEveryTab()
		{
			using var form = new MainForm();
			form.LoadDictionaries(Decks);
			var tabs = Descendants(form).OfType<TabControl>().First();

			foreach (TabPage page in tabs.TabPages)
			{
				tabs.SelectedTab = page;
				Paint(form);
			}

			Assert.Equal(5, tabs.TabPages.Count);
		}

		[WinFormsFact]
		public void LoginWindow_ShowsStatusAndReturnsToSignIn()
		{
			using var form = new LoginForm();
			var raised = 0;
			form.SignInRequested += (_, _) => raised++;

			ShowOffScreen(form);
			form.SetBusy(true);
			form.SetBusy(false);
			form.ShowError("bad");
			form.ShowInfo("good");
			form.ShowSignInPage("a@example.com");
			((Button)form.AcceptButton).PerformClick();
			Paint(form);

			Assert.Equal("a@example.com", form.SignInLogin);
			Assert.Empty(form.SignInPassword);
			Assert.Empty(form.RegisterEmail);
			Assert.Empty(form.ResetCode);
			Assert.Equal(1, raised);

			form.CompleteSuccessfully();
			Assert.Equal(DialogResult.OK, form.DialogResult);
		}

		[WinFormsFact]
		public void NewDeckWindow_ResolvesTheLanguageAndAlgorithm()
		{
			using var form = new AddDictionaryForm();
			var german = CultureInfo.GetCultureInfo("de");
			form.Initialize([german], [new AlgorithmInfo("Sm2", "SM-2", "", AlgorithmCost.Free, []),
				new AlgorithmInfo(AlgorithmCodes.WeightBased, "Weight", "", AlgorithmCost.Free, [])]);

			ShowOffScreen(form);
			var language = Descendants(form).OfType<ComboBox>().First(box => box.DropDownStyle != ComboBoxStyle.DropDownList);

			Assert.Null(form.DictionaryLanguageCode);
			language.Text = german.DisplayName;
			Assert.Equal("de", form.DictionaryLanguageCode);
			Assert.Equal(AlgorithmCodes.WeightBased, form.DictionaryAlgorithmCode);
			Assert.Empty(form.DictionaryName);
			Paint(form);
		}

		[WinFormsFact]
		public void EditWordWindow_ReturnsTheEditedWord()
		{
			using var form = new EditWordForm(Word);
			ShowOffScreen(form);
			Paint(form);

			typeof(EditWordForm).GetMethod("Save", BindingFlags.NonPublic | BindingFlags.Instance)
				.Invoke(form, [null, EventArgs.Empty]);

			Assert.Equal(DialogResult.OK, form.DialogResult);
			Assert.Equal("house", form.EditedWord.Value);
			Assert.Equal(Word.Translations, form.EditedWord.Translations);
			Assert.Equal(Word.DateModified, form.EditedWord.ExpectedDateModified);
		}

		private static void ShowOffScreen(Form form)
		{
			form.StartPosition = FormStartPosition.Manual;
			form.Location = new Point(-4000, -4000);
			form.ShowInTaskbar = false;
			form.Show();
		}

		private static void Paint(Form form)
		{
			using var bitmap = new Bitmap(form.Width, form.Height);
			form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
		}

		private static IEnumerable<Control> Descendants(Control root) =>
			root.Controls.Cast<Control>().SelectMany(child => Descendants(child).Prepend(child));
	}
}
