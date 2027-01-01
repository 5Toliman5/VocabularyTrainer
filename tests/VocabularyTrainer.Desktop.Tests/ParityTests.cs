using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;
using Xunit;

namespace VocabularyTrainer.Desktop.Tests;

/// <summary>The small things the WinForms client had besides its main actions.</summary>
public sealed class ParityTests
{
	private static Task OnApp(Func<Window, AppRoot, ShellViewModel, Task> test) => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		await Headless.SettleAsync();
		await test(window, root, root.Session.GetRequiredService<ShellViewModel>());
		window.Close();
	});

	[Fact]
	public Task Catalog_AddButtonAlignsWithTheTableAndOpensDecks() => OnApp(async (window, root, shell) =>
	{
		shell.GoTo(AppPage.Words);
		foreach (var width in new[] { 1920, 1024 })
		{
			window.Width = width;
			await Headless.SettleAsync();
			var page = window.GetVisualDescendants().OfType<WordsView>().Single(view => view.IsEffectivelyVisible);
			var add = page.GetVisualDescendants().OfType<Button>().Single(button =>
				button.Content is TextBlock text && text.Text == Strings.CatalogAddWords);
			var list = page.GetVisualDescendants().OfType<ListBox>().Single(item => item.IsEffectivelyVisible);
			var addPosition = add.TranslatePoint(default, window)!.Value;
			var listPosition = list.TranslatePoint(default, window)!.Value;

			Assert.InRange(Math.Abs(addPosition.X + add.Bounds.Width - (listPosition.X + list.Bounds.Width + 12)), 0, 3);
			Assert.True(addPosition.Y + add.Bounds.Height <= listPosition.Y);
			Assert.True(addPosition.X >= 0 && addPosition.X + add.Bounds.Width <= window.Width);
		}

		var button = window.GetVisualDescendants().OfType<Button>().Single(item =>
			item.IsEffectivelyVisible && item.Content is TextBlock text && text.Text == Strings.CatalogAddWords);
		button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
		Assert.Equal(AppPage.Decks, shell.Page);
	});

	[Fact]
	public Task MyWords_ShowsTheFaceOfTheSelectedWordsDeck() => OnApp(async (window, root, shell) =>
	{
		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<WordsViewModel>();
		var first = model.Items[0];
		while (model.Items.All(word => word.DeckId == first.DeckId) && model.HasMore)
			await model.LoadMoreAsync();
		var second = model.Items.First(word => word.DeckId != first.DeckId);
		shell.Settings.SetDeckFace(first.DeckId, CardFace.Royal);
		shell.Settings.SetDeckFace(second.DeckId, CardFace.Silver);
		await model.SelectAsync(first);
		await Headless.SettleAsync();
		var page = window.GetVisualDescendants().OfType<WordsView>().Single(view => view.IsEffectivelyVisible);
		Assert.Equal("card-face-royal", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
		await model.SelectAsync(second);
		await Headless.SettleAsync();
		Assert.Equal("card-face-silver", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
	});

	[Fact]
	public Task MyWords_SwitchesPaperWhenWordsBelongToDifferentDecks() => OnApp(async (window, root, shell) =>
	{
		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<WordsViewModel>();
		var first = model.Items[0];
		while (model.Items.All(word => word.DeckId == first.DeckId) && model.HasMore)
			await model.LoadMoreAsync();

		var second = model.Items.First(word => word.DeckId != first.DeckId);
		var backs = root.Session.GetRequiredService<DeckBacks>();
		backs.Show(model.Decks.Single(deck => deck.Id == first.DeckId), CardBack.Paper);
		backs.Show(model.Decks.Single(deck => deck.Id == second.DeckId), CardBack.Sheets);
		await model.SelectAsync(first);
		await Headless.SettleAsync();
		var page = window.GetVisualDescendants().OfType<WordsView>().Single(view => view.IsEffectivelyVisible);
		Assert.Single(page.GetVisualDescendants().OfType<PaperScrap>());

		await model.SelectAsync(second);
		await Headless.SettleAsync();
		Assert.Empty(page.GetVisualDescendants().OfType<PaperScrap>());
		Assert.Equal("card-face-typewriter", Assert.Single(page.GetVisualDescendants().OfType<PaperCard>()).Face);
	});

	[Fact]
	public Task MyWords_ShowsEachDecksPaperFace() => OnApp(async (window, root, shell) =>
	{
		var model = root.Session.GetRequiredService<WordsViewModel>();
		var backs = root.Session.GetRequiredService<DeckBacks>();
		foreach (var theme in new[] { TableTheme.Casino, TableTheme.Night })
		{
			shell.SetTheme(theme);
			shell.GoTo(AppPage.Words);
			await Headless.SettleAsync();
			var word = model.Items[0];
			var deck = model.Decks.Single(item => item.Id == word.DeckId);
			foreach (var back in new[] { CardBack.Paper, CardBack.Sheets, CardBack.Classic })
			{
				backs.Show(deck, back);
				await model.SelectAsync(null);
				await model.SelectAsync(word);
				await Headless.SettleAsync();

				var page = window.GetVisualDescendants().OfType<WordsView>().Single(view => view.IsEffectivelyVisible);
				var paper = page.GetVisualDescendants().OfType<PaperScrap>().ToList();
				var cards = page.GetVisualDescendants().OfType<PaperCard>().ToList();
				Assert.Equal(back == CardBack.Paper, paper.Count == 1);
				if (back != CardBack.Paper)
					Assert.Equal(back == CardBack.Sheets ? Art.Toned("card-face-typewriter") : Art.FaceOnTable(shell.Settings.Face), Assert.Single(cards).Face);
				var wordText = page.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == word.Value && text.FontSize == 28);
				var ink = back switch { CardBack.Paper => Art.PaperWriting.Word, CardBack.Sheets => Art.SheetWriting.Word, _ => Art.WritingOf(Art.FaceOnTable(shell.Settings.Face)).Word };
				Assert.Equal(((Avalonia.Media.ISolidColorBrush)ink).Color, ((Avalonia.Media.ISolidColorBrush)wordText.Foreground!).Color);
				await Headless.SnapshotAsync(window, $"words-paper-{theme}-{back}".ToLowerInvariant());
			}
		}

		shell.SetTheme(TableTheme.Casino);
	});

	[Fact]
	public Task MyWords_ExpandsLeftAndGivesWordsMoreRoom() => OnApp(async (window, root, shell) =>
	{
		window.Width = 1920;
		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		var list = window.GetVisualDescendants().OfType<ListBox>().Single(item => item.IsEffectivelyVisible);
		var left = list.TranslatePoint(default, window)!.Value.X;
		Assert.InRange(left, 28, 55);
		Assert.InRange(left + list.Bounds.Width, 1220, 1300);
		var card = window.GetVisualDescendants().OfType<PaperCard>().Single();
		Assert.True(card.Bounds.Width > 500);
		Assert.InRange(Math.Abs(card.Bounds.Height - card.Bounds.Width * CardControl.CardHeight / CardControl.CardWidth), 0, 1);
		var row = list.GetVisualDescendants().OfType<Grid>().First(grid => grid.ColumnDefinitions.Count == 5);
		Assert.True(row.ColumnDefinitions[0].ActualWidth > row.ColumnDefinitions[2].ActualWidth);
		Assert.True(row.ColumnDefinitions[1].ActualWidth > row.ColumnDefinitions[4].ActualWidth);
		await Headless.SnapshotAsync(window, "words-wide-table");
	});

	[Fact]
	public Task MyWords_UsesTheChosenFaceAndItsInkAfterChangingAppearance() => OnApp(async (window, root, shell) =>
	{
		var model = root.Session.GetRequiredService<WordsViewModel>();
		foreach (var theme in Enum.GetValues<TableTheme>())
		{
			shell.SetTheme(theme);
			foreach (var face in Enum.GetValues<CardFace>())
			{
				shell.GoTo(AppPage.Words);
				await Headless.SettleAsync();
				shell.GoTo(AppPage.Appearance);
				shell.SetFace(face);
				shell.GoTo(AppPage.Words);
				await Headless.SettleAsync();
				await model.SelectAsync(model.Items[0]);
				await Headless.SettleAsync();

				var page = window.GetVisualDescendants().OfType<WordsView>().Single(view => view.IsEffectivelyVisible);
				var card = page.GetVisualDescendants().OfType<PaperCard>().Single();
				Assert.Equal(Art.FaceOnTable(face), card.Face);
				var word = page.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == model.Details!.Value && text.FontSize == 28);
				Assert.Equal(((Avalonia.Media.ISolidColorBrush)Art.WritingOf(card.Face!).Word).Color,
					((Avalonia.Media.ISolidColorBrush)word.Foreground!).Color);
				if (theme is TableTheme.Casino or TableTheme.Night)
					await Headless.SnapshotAsync(window, $"words-face-{theme}-{face}".ToLowerInvariant());
			}
		}

		shell.SetTheme(TableTheme.Casino);
		shell.SetFace(CardFace.Medallions);
	});

	[Fact]
	public Task MyWords_CardGrowsWithItsContents() => OnApp(async (window, root, shell) =>
	{
		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<WordsViewModel>();
		var card = window.GetVisualDescendants().OfType<PaperCard>().Single();
		var emptyHeight = card.Bounds.Height;
		await model.SelectAsync(model.Items[0]);
		await Headless.SettleAsync();
		card = window.GetVisualDescendants().OfType<PaperCard>().Single();
		var shortHeight = card.Bounds.Height;

		model.Details = model.Details! with
		{
			Translations = Enumerable.Range(0, 20).Select(i => new WordTranslationDto($"Translation {i} with a longer explanation")).ToArray(),
		};
		await Headless.SettleAsync();
		card = window.GetVisualDescendants().OfType<PaperCard>().Single();
		Assert.True(shortHeight >= emptyHeight);
		Assert.True(card.Bounds.Height > shortHeight);
		var scroll = card.GetVisualAncestors().OfType<ScrollViewer>().First();
		Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
		await Headless.SnapshotAsync(window, "words-long-card");
	});

	[Fact]
	public Task MyWords_CompactWindowCanSwitchBetweenListAndDetails() => OnApp(async (window, root, shell) =>
	{
		window.Width = 1024;
		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<WordsViewModel>();
		await model.SelectAsync(model.Items[0]);
		await Headless.SettleAsync();

		Button Toggle(string name) => window.GetVisualDescendants().OfType<Button>()
			.Single(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == name);
		Toggle(Strings.WordDetails).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
		await Headless.SettleAsync();
		Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == model.Details!.Value);

		Toggle(Strings.WordsList).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
		await Headless.SettleAsync();
		Assert.Contains(window.GetVisualDescendants().OfType<ListBox>(), list => list.IsEffectivelyVisible && ReferenceEquals(list.SelectedItem, model.Selected));
	});

	[Fact]
	public Task MyWords_SaysWhenFiltersWaitAndMarksWhatWasFound() => OnApp(async (window, root, shell) =>
	{
		var model = root.Session.GetRequiredService<WordsViewModel>();
		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		Assert.Equal("", model.FilterHint);

		model.Search = model.Items[0].Value;
		Assert.Equal(Strings.MyWordsDraftFilters, model.FilterHint);
		await model.ApplyAsync();
		Assert.Equal(Strings.MyWordsSearchHint, model.FilterHint);

		await model.SelectAsync(model.Items[0]);
		await Headless.SettleAsync();
		Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
			text => text.Inlines?.OfType<Run>().Any(run => run.Background is not null && run.Text == model.AppliedSearch) == true);
		await Headless.SnapshotAsync(window, "words-marked");

		model.AddWords();
		Assert.Equal(AppPage.Decks, shell.Page);
	});

	[Fact]
	public Task EditedWordThatNoLongerMatches_IsReported() => OnApp(async (window, root, shell) =>
	{
		var model = root.Session.GetRequiredService<WordsViewModel>();
		shell.GoTo(AppPage.Words);
		await Headless.SettleAsync();
		model.Search = model.Items[0].Value;
		await model.ApplyAsync();
		await model.SelectAsync(model.Items[0]);
		await model.EditAsync();
		model.Editing!.Value = "something else entirely";

		await model.SaveEditAsync();
		await Headless.SettleAsync();

		Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Strings.MyWordsSavedMoved);
	});

	[Fact]
	public Task TheTable_TellsAScreenReaderTheWordAndTheAnswer() => OnApp(async (_, root, _) =>
	{
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		Assert.Equal(string.Format(Strings.WordAccessibleName, training.Current!.Value), root.Table!.Spoken);

		await training.FlipAsync();
		await Headless.SettleAsync();

		Assert.Equal(string.Format(Strings.AnswerAccessibleName, training.Current!.PrimaryTranslation), root.Table.Spoken);
	});

	[Fact]
	public Task ButtonsOfTheTable_HaveHints() => OnApp((_, root, _) =>
	{
		var tips = root.Table!.GetVisualDescendants().OfType<Control>().Select(ToolTip.GetTip).OfType<string>().ToList();
		foreach (var hint in new[] { Strings.UndoAnswerHint, Strings.RevealHint, Strings.RememberedHint, Strings.DeleteWordHint, Strings.AlgorithmHelpHint })
			Assert.Contains(hint, tips);
		return Task.CompletedTask;
	});

	[Fact]
	public Task APaperDeckInTraining_DoesNotLockTheOtherFaces() => OnApp(async (window, root, shell) =>
	{
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		var settings = root.Session.GetRequiredService<UiSettings>();
		var deck = training.Decks[1];
		Button Face(string name) => window.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == name && button.IsEffectivelyVisible);

		async Task Pick(int index)
		{
			window.GetVisualDescendants().OfType<ComboBox>()
				.Single(box => AutomationProperties.GetName(box) == Strings.ChooseDeck && box.IsEffectivelyVisible).SelectedIndex = index;
			await Headless.SettleAsync();
		}
		bool Offered(string name) => window.GetVisualDescendants().OfType<Button>()
			.Any(button => AutomationProperties.GetName(button) == name && button.IsEffectivelyVisible);

		settings.SetDeckBack(deck.Id, CardBack.Paper);
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();

		// Slips have no face to choose; another deck of playing cards still offers it.
		await Pick(1);
		Assert.False(Offered(Strings.FaceRoyal));
		await Pick(0);
		Face(Strings.FaceRoyal).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
		await Headless.SettleAsync();
		Assert.Equal(CardFace.Royal, settings.DeckFace(training.Decks[0].Id));
		Assert.Equal(CardFace.Medallions, settings.DeckFace(deck.Id));
		await Headless.SnapshotAsync(window, "appearance-paper");
	});

	[Fact]
	public Task Account_NativeLanguageDefaultsNewDeckTranslation() => OnApp(async (window, root, shell) =>
	{
		shell.GoTo(AppPage.Account);
		await Headless.SettleAsync();
		var field = window.GetVisualDescendants().OfType<AutoCompleteBox>()
			.Single(box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == Strings.NativeLanguage);
		field.Text = LanguageChoice.All().First(language => language.Code == "ru").Name;
		await Headless.SettleAsync();
		Assert.Equal("ru", shell.Settings.NativeLanguage);
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		decks.NewDeck();
		Assert.Equal("ru", decks.Editor.Editing!.TranslationLanguage);

		field.Text = "";
		await Headless.SettleAsync();
		Assert.Null(shell.Settings.NativeLanguage);
	});

	[Fact]
	public Task Account_DefaultDeckLanguageCanBeSetAndCleared() => OnApp(async (window, root, shell) =>
	{
		shell.GoTo(AppPage.Account);
		await Headless.SettleAsync();
		var field = window.GetVisualDescendants().OfType<AutoCompleteBox>()
			.Single(box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == Strings.DefaultDeckLanguage);
		field.Text = LanguageChoice.All().First(language => language.Code == "de").Name;
		await Headless.SettleAsync();
		Assert.Equal("de", shell.Settings.DefaultDeckLanguage);
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		decks.NewDeck();
		Assert.Equal("de", decks.Editor.Editing!.Language);

		field.Text = "";
		await Headless.SettleAsync();
		Assert.Null(shell.Settings.DefaultDeckLanguage);
		decks.NewDeck();
		Assert.Equal("", decks.Editor.Editing!.Language);
	});

	[Fact]
	public Task ANewDeck_IsPlayingCards() => OnApp((_, root, _) =>
	{
		var decks = root.Session.GetRequiredService<DecksViewModel>();
		var settings = root.Session.GetRequiredService<UiSettings>();

		decks.NewDeck();

		Assert.Equal(CardBack.Classic, decks.Editor.Editing!.Back);
		Assert.Equal("", decks.Editor.Editing.Language);
		settings.DefaultDeckLanguage = "de";
		decks.NewDeck();
		Assert.Equal("de", decks.Editor.Editing!.Language);
		Assert.False(decks.Editor.Editing.Changed);
		decks.Editor.Editing.Language = "en";
		Assert.True(decks.Editor.Editing.Changed);
		settings.DefaultDeckLanguage = null;
		decks.NewDeck();
		Assert.Equal("", decks.Editor.Editing!.Language);
		return Task.CompletedTask;
	});

	[Fact]
	public void UnexpectedFailures_AreWrittenDown()
	{
		var folder = Path.Combine(Path.GetTempPath(), $"vt-log-{Guid.NewGuid():N}");
		var log = new FileErrorLog(folder);
		try
		{
			log.Write(new InvalidOperationException("the deck fell off the table"));

			Assert.Contains("the deck fell off the table", File.ReadAllText(Assert.Single(Directory.GetFiles(folder))));
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[Fact]
	public void ErrorLogs_KeepTheirDestinationsSeparate()
	{
		var folder = Path.Combine(Path.GetTempPath(), $"vt-logs-{Guid.NewGuid():N}");
		var first = Path.Combine(folder, "first");
		var second = Path.Combine(folder, "second");
		try
		{
			new FileErrorLog(first).Write(new InvalidOperationException("first failure"));
			new FileErrorLog(second).Write(new InvalidOperationException("second failure"));

			Assert.Contains("first failure", File.ReadAllText(Assert.Single(Directory.GetFiles(first))));
			Assert.DoesNotContain("second failure", File.ReadAllText(Assert.Single(Directory.GetFiles(first))));
			Assert.Contains("second failure", File.ReadAllText(Assert.Single(Directory.GetFiles(second))));
		}
		finally
		{
			if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
		}
	}
}
