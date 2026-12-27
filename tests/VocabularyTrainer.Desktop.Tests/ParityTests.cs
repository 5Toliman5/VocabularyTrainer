using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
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
	public Task APaperDeckInTraining_LocksTheFaceAndSaysWhy() => OnApp(async (window, root, shell) =>
	{
		var training = root.Session.GetRequiredService<TrainingViewModel>();
		var settings = root.Session.GetRequiredService<UiSettings>();
		var deck = training.Decks[1];
		Button Face(string name) => window.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == name && button.IsEffectivelyVisible);

		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();
		Assert.True(Face(Strings.FaceRoyal).IsEnabled);

		settings.SetDeckBack(deck.Id, CardBack.Paper);
		shell.GoTo(AppPage.Training);
		await Headless.SettleAsync();
		shell.GoTo(AppPage.Appearance);
		await Headless.SettleAsync();

		Assert.False(Face(Strings.FaceRoyal).IsEnabled);
		Assert.False(Face(Strings.FacePaper).IsEnabled);
		Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text?.Contains($"«{deck.Name}»") == true);
		await Headless.SnapshotAsync(window, "appearance-paper");
	});

	[Fact]
	public Task ANewDeck_IsPaperUnlessChosenOtherwise() => OnApp((_, root, _) =>
	{
		var decks = root.Session.GetRequiredService<DecksViewModel>();

		decks.NewDeck();

		Assert.Equal(CardBack.Paper, decks.Editing!.Back);
		return Task.CompletedTask;
	});

	[Fact]
	public void UnexpectedFailures_AreWrittenDown()
	{
		var folder = Path.Combine(Path.GetTempPath(), $"vt-log-{Guid.NewGuid():N}");
		ErrorLog.Folder = folder;
		try
		{
			ErrorLog.Write(new InvalidOperationException("the deck fell off the table"));

			Assert.Contains("the deck fell off the table", File.ReadAllText(Assert.Single(Directory.GetFiles(folder))));
		}
		finally
		{
			ErrorLog.Folder = null;
			Directory.Delete(folder, recursive: true);
		}
	}
}
