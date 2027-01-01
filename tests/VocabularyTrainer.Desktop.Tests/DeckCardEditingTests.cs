using Microsoft.Extensions.DependencyInjection;
using Avalonia.Automation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.SampleData;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;
using VocabularyTrainer.Ui.Styling;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class DeckCardEditingTests
{
	[Fact]
	public async Task DeckSelectionWhileBusyDoesNotReplaceCurrentDeck()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		var selected = model.Selected!.Id;
		var other = model.Decks.First(deck => deck.Id != selected).Id;
		Assert.True(await model.SelectAsync(selected));
		var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var pending = model.Runner.RunAsync(() => completion.Task);

		try
		{
			Assert.False(await model.SelectAsync(other));
			Assert.Equal(selected, model.Selected!.Id);
		}
		finally
		{
			completion.SetResult();
			await pending;
		}
	}

	[Fact]
	public async Task BrowsingStopsAtTheEndsAndNewCardReturnsToTheDraft()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var words = scope.ServiceProvider.GetRequiredService<IWordsClient>();
		await model.EnterAsync();
		model.NewDeck();
		model.Editor.Editing!.Name = "Two card deck";
		await model.Editor.SaveAsync();
		var deck = model.Selected!.Id;
		await words.AddAsync(new AddWordRequest("first", [], deck));
		await words.AddAsync(new AddWordRequest("second", [], deck));
		await model.EnterAsync();
		model.Cards.NewWord.Value = "draft";

		await model.Cards.BrowseAsync(1);
		var first = model.Cards.ViewedWord!.Id;
		Assert.Equal("1 / 2", model.Cards.CardPosition);
		await model.Cards.BrowseAsync(-1);
		Assert.Equal(first, model.Cards.ViewedWord!.Id);
		await model.Cards.BrowseAsync(1);
		var last = model.Cards.ViewedWord!.Id;
		Assert.Equal("2 / 2", model.Cards.CardPosition);
		await model.Cards.BrowseAsync(1);
		Assert.Equal(last, model.Cards.ViewedWord!.Id);
		await model.Cards.ReturnToNewAsync();
		Assert.Null(model.Cards.ViewedWord);
		Assert.Equal("draft", model.Cards.NewWord.Value);
	}

	[Fact]
	public async Task OpeningNewDeckRespectsAnUnsavedCard()
	{
		var dialogs = new ChoiceDialogs(UnsavedChoice.Stay);
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		await model.Cards.BrowseAsync(1);
		model.Cards.NewWord.Value = "unsaved edit";

		model.NewDeck();
		await Task.Yield();

		Assert.Null(model.Editor.Editing);
		Assert.NotNull(model.Cards.ViewedWord);
		Assert.Equal("unsaved edit", model.Cards.NewWord.Value);
	}

	[Fact]
	public Task CardTurnAnimatesBeforeDisplayingTheNextWord() => Headless.Run(async () =>
	{
		List<Action<TimeSpan>> frames = [];
		var animator = new Animator { Instant = true, FrameSource = frames.Add };
		var root = new AppRoot(Headless.Services(), animator);
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		Assert.NotNull(model.Selected);
		animator.Instant = false;
		frames.Clear();
		var button = window.GetVisualDescendants().OfType<Button>()
			.Single(item => AutomationProperties.GetName(item) == Strings.CardEdit);
		var card = (Control)root.GetVisualDescendants().OfType<PaperCard>().Single().Parent!.Parent!;
		button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		var moving = root.GetVisualDescendants().OfType<DeckCardMotion>().Single();
		var flying = Assert.Single(moving.GetVisualDescendants().OfType<CardControl>());
		Assert.True(flying.HasEditorFace);
		Assert.Equal(180, flying.Pose.Spin);
		Assert.Equal(0, card.Opacity);
		Assert.False(card.IsEnabled);
		var start = flying.Pose;
		var time = TimeSpan.Zero;
		var sawMovement = false;
		for (var i = 0; i < 80; i++)
		{
			time += TimeSpan.FromMilliseconds(20);
			var pending = frames.ToArray();
			frames.Clear();
			foreach (var frame in pending) frame(time);
			if (flying.Pose != start) sawMovement = true;
			if (i == 9) await Headless.SnapshotAsync(window, "deck-deal-motion");
			if (i == 26) await Headless.SnapshotAsync(window, "deck-editor-face-motion");
			await Task.Delay(1);
		}
		Assert.True(sawMovement);
		Assert.NotNull(root.Session.GetRequiredService<DecksViewModel>().Cards.ViewedWord);
		Assert.Equal(1, card.Opacity);
		Assert.True(card.IsEnabled);
		Assert.Null(card.RenderTransform);
		var newCard = window.GetVisualDescendants().OfType<Button>().Single(item => AutomationProperties.GetName(item) == Strings.CardNew);
		Assert.True(newCard.IsVisible);

		foreach (var label in new[] { Strings.CardNext, Strings.CardPrevious })
		{
			var navigation = window.GetVisualDescendants().OfType<Button>()
				.Single(item => AutomationProperties.GetName(item) == label);
			navigation.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			Assert.Single(root.GetVisualDescendants().OfType<DeckCardMotion>());
			for (var i = 0; i < 45; i++)
			{
				time += TimeSpan.FromMilliseconds(20);
				var pending = frames.ToArray();
				frames.Clear();
				foreach (var frame in pending) frame(time);
				Assert.All(root.GetVisualDescendants().OfType<DeckCardMotion>()
					.SelectMany(motion => motion.GetVisualDescendants().OfType<CardControl>()), item => Assert.True(item.HasEditorFace));
				await Task.Delay(1);
			}
			Assert.True(card.IsEnabled);
		}
		newCard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Assert.Null(model.Cards.ViewedWord);
		Assert.False(newCard.IsVisible);
		for (var i = 0; i < 45; i++)
		{
			time += TimeSpan.FromMilliseconds(20);
			var pending = frames.ToArray();
			frames.Clear();
			foreach (var frame in pending) frame(time);
			await Task.Delay(1);
		}
		window.Close();
	});

	[Fact]
	public Task DraggingCardEdgeBrowsesTheDeck() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var paper = root.GetVisualDescendants().OfType<PaperCard>().Single();
		var card = (Control)paper.Parent!.Parent!;
		var start = card.TranslatePoint(new Point(card.Bounds.Width - 20, card.Bounds.Height / 2), window)!.Value;
		var end = start + new Vector(-100, 0);
		window.MouseDown(start, MouseButton.Left);
		window.MouseMove(end, RawInputModifiers.LeftMouseButton);
		window.MouseUp(end, MouseButton.Left);
		await Headless.SettleAsync();
		Assert.NotNull(root.Session.GetRequiredService<DecksViewModel>().Cards.ViewedWord);
		window.Close();
	});

	[Fact]
	public Task RightClickingAnotherDeckDoesNotDiscardAnUnsavedCard() => Headless.Run(async () =>
	{
		var dialogs = new ChoiceDialogs(UnsavedChoice.Stay);
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<DecksViewModel>();
		var initial = model.Selected!.Id;
		var target = model.Decks.First(deck => deck.Id != initial);
		await model.Cards.BrowseAsync(1);
		var wordId = model.Cards.ViewedWord!.Id;
		model.Cards.NewWord.Value = "unsaved before right click";
		var page = window.GetVisualDescendants().OfType<DecksView>().Single(view => view.IsEffectivelyVisible);
		var button = page.GetVisualDescendants().OfType<Button>().Single(item =>
			AutomationProperties.GetName(item) == $"{target.Name}, {DeckTiles.Cards(target.WordCount)}");
		var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;

		window.MouseDown(point, MouseButton.Right);
		window.MouseUp(point, MouseButton.Right);
		await Headless.SettleAsync();

		Assert.Equal(initial, model.Selected!.Id);
		Assert.Equal(wordId, model.Cards.ViewedWord!.Id);
		Assert.Equal("unsaved before right click", model.Cards.NewWord.Value);
		Assert.Null(model.Editor.Editing);
		window.Close();
	});

	[Theory]
	[InlineData(UnsavedChoice.Stay)]
	[InlineData(UnsavedChoice.Save)]
	[InlineData(UnsavedChoice.Discard)]
	public async Task SelectingAnotherDeckRespectsUnsavedCardChanges(UnsavedChoice choice)
	{
		var dialogs = new ChoiceDialogs(choice);
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var words = scope.ServiceProvider.GetRequiredService<IWordsClient>();
		await model.EnterAsync();
		var initial = model.Selected!.Id;
		var target = model.Decks.First(deck => deck.Id != initial).Id;
		await model.Cards.BrowseAsync(1);
		var word = Assert.IsType<WordDto>(model.Cards.ViewedWord);
		model.Cards.NewWord.Value = "changed before deck selection";

		var selected = await model.SelectAsync(target);

		var stored = Assert.IsType<WordDto>(await words.GetByIdAsync(word.Id));
		Assert.Equal(choice != UnsavedChoice.Stay, selected);
		Assert.Equal(choice == UnsavedChoice.Stay ? initial : target, model.Selected!.Id);
		Assert.Equal(choice == UnsavedChoice.Save ? "changed before deck selection" : word.Value, stored.Value);
		if (choice == UnsavedChoice.Stay)
			Assert.Equal(word.Id, model.Cards.ViewedWord!.Id);
		else
			Assert.Null(model.Cards.ViewedWord);
	}

	[Theory]
	[InlineData(UnsavedChoice.Stay)]
	[InlineData(UnsavedChoice.Save)]
	[InlineData(UnsavedChoice.Discard)]
	public async Task NavigationRespectsTheUnsavedChangesChoice(UnsavedChoice choice)
	{
		var dialogs = new ChoiceDialogs(choice);
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var words = scope.ServiceProvider.GetRequiredService<IWordsClient>();
		await model.EnterAsync();
		await model.Cards.BrowseAsync(1);
		var first = Assert.IsType<WordDto>(model.Cards.ViewedWord);
		model.Cards.NewWord.Value = "changed for navigation";

		await model.Cards.BrowseAsync(1);

		var stored = Assert.IsType<WordDto>(await words.GetByIdAsync(first.Id));
		if (choice == UnsavedChoice.Stay)
		{
			Assert.Equal(first.Id, model.Cards.ViewedWord!.Id);
			Assert.Equal("changed for navigation", model.Cards.NewWord.Value);
			Assert.Equal(first.Value, stored.Value);
		}
		else
		{
			Assert.NotEqual(first.Id, model.Cards.ViewedWord!.Id);
			Assert.Equal(choice == UnsavedChoice.Save ? "changed for navigation" : first.Value, stored.Value);
		}
	}

	[Fact]
	public Task BrowseControlOpensAnExistingEditableCard() => Headless.Run(async () =>
	{
		var root = new AppRoot(Headless.Services(), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var button = window.GetVisualDescendants().OfType<Button>()
			.Single(item => AutomationProperties.GetName(item) == Strings.CardEdit);
		button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		await Headless.SettleAsync();

		var model = root.Session.GetRequiredService<DecksViewModel>();
		Assert.NotNull(model.Cards.ViewedWord);
		Assert.NotEmpty(model.Cards.CardPosition);
		Assert.NotEmpty(model.Cards.NewWord.Value);
		await Headless.SnapshotAsync(window, "browsing-card");
		window.Close();
	});

	[Fact]
	public async Task BrowsingAndSavingKeepsNewDraftAndUpdatesExistingCard()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var words = scope.ServiceProvider.GetRequiredService<IWordsClient>();
		await model.EnterAsync();
		model.Cards.NewWord.Value = "draft word";
		model.Cards.NewWord.Entries[0].Text = "draft translation";

		await model.Cards.BrowseAsync(1);
		var original = Assert.IsType<WordDto>(model.Cards.ViewedWord);
		model.Cards.NewWord.Entries[0].Text = "updated translation";
		await model.Cards.AddAsync();

		var saved = Assert.IsType<WordDto>(await words.GetByIdAsync(original.Id));
		Assert.Equal("updated translation", saved.Translations[0].Text);
		Assert.Equal(original.Id, model.Cards.ViewedWord!.Id);
		await model.Cards.ReturnToNewAsync();
		Assert.Null(model.Cards.ViewedWord);
		Assert.Equal("draft word", model.Cards.NewWord.Value);
		Assert.Equal("draft translation", model.Cards.NewWord.Entries[0].Text);
	}

	[Fact]
	public async Task StaleSaveKeepsEditedTextAndCurrentCard()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var words = scope.ServiceProvider.GetRequiredService<IWordsClient>();
		await model.EnterAsync();
		await model.Cards.BrowseAsync(1);
		var original = Assert.IsType<WordDto>(model.Cards.ViewedWord);
		var update = new UpdateWordRequest(original.Id, original.Value + " changed", original.Translations, original.DateModified);
		Assert.True((await words.UpdateAsync(update)).Successful);
		model.Cards.NewWord.Value = "unsaved local edit";

		await model.Cards.AddAsync();

		Assert.NotEmpty(model.Cards.AddError);
		Assert.Equal(original.Id, model.Cards.ViewedWord!.Id);
		Assert.Equal("unsaved local edit", model.Cards.NewWord.Value);
	}

	[Fact]
	public void CommaModeAddsToTheFocusedTranslationWithoutReplacingIt()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.Cards.NewWord.Entries[0].Text = "one";
		model.Cards.NewWord.AddEntry();
		model.Cards.NewWord.Entries[1].Text = "two";
		model.Suggestions.ActiveEntry = model.Cards.NewWord.Entries[1];
		model.Suggestions.Comma = true;

		model.Suggestions.Use(new TranslationOption("three", null, "https://en.wiktionary.org/wiki/test"));

		Assert.Equal("one", model.Cards.NewWord.Entries[0].Text);
		Assert.Equal("two, three", model.Cards.NewWord.Entries[1].Text);
	}

	private sealed class ChoiceDialogs(UnsavedChoice choice) : IDialogs
	{
		public Task<UnsavedChoice> UnsavedChangesAsync(string title, string message) => Task.FromResult(choice);
		public Task<bool> ConfirmAsync(string title, string message, string action) => Task.FromResult(false);
		public Task<(bool Confirmed, bool Skip)> ConfirmSkippableAsync(string title, string message, string action) => Task.FromResult((false, false));
		public void ShowError(string message) { }
		public void ShowInfo(string message) { }
	}
}
