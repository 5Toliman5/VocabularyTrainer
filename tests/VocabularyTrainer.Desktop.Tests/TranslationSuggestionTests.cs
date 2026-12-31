using Microsoft.Extensions.DependencyInjection;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using VocabularyTrainer.Ui;
using VocabularyTrainer.Ui.Views;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.SampleData;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class TranslationSuggestionTests
{
	[Fact]
	public async Task UnsupportedTargetLanguageIsNotDiscarded()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.Selected = new DictionaryDto(1, "Deck", "en", "WeightBased", TranslationLanguageCode: "fr");
		model.NewWord.Value = "house";

		await model.FindSuggestionsAsync();

		Assert.Equal("fr", model.SuggestionLanguage);
		Assert.Equal(Strings.SuggestionUnsupported, model.SuggestionMessage);
	}

	[Fact]
	public async Task DeckTranslationLanguageSurvivesCreateAndEdit()
	{
		var settings = new UiSettings(null) { NativeLanguage = "ru" };
		using var services = AppServices.Build(new FakeBackend(), settings);
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		model.NewDeck();
		model.Editing!.Name = "Translation test";
		await model.SaveDeckAsync();
		Assert.Equal("ru", model.Selected!.TranslationLanguageCode);

		settings.NativeLanguage = "de";
		model.EditDeck();
		Assert.Equal("ru", model.Editing!.TranslationLanguage);
		model.Editing.TranslationLanguage = "es";
		await model.SaveDeckAsync();
		Assert.Equal("es", model.Selected!.TranslationLanguageCode);
		Assert.Equal("es", model.SuggestionLanguage);
	}

	[Fact]
	public void NewDeckDefaultsToNativeLanguageWithoutChangingExistingDecks()
	{
		var settings = new UiSettings(null) { NativeLanguage = "ru" };
		using var services = AppServices.Build(new FakeBackend(), settings);
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.NewDeck();
		Assert.Equal("ru", model.Editing!.TranslationLanguage);
		model.Editing.TranslationLanguage = "es";
		Assert.True(model.Editing.Changed);

		model.Selected = new DictionaryDto(1, "Deck", "de", "WeightBased", TranslationLanguageCode: "en");
		settings.NativeLanguage = "es";
		model.EditDeck();
		Assert.Equal("en", model.Editing!.TranslationLanguage);
		Assert.Equal("en", model.SuggestionLanguage);
	}

	[Fact]
	public async Task EditingAndRestoringWordDoesNotRestoreStaleResults()
	{
		var source = new SuggestionSource();
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<ITranslationSuggestionsClient>(source));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.Selected = new DictionaryDto(1, "Deck", "en", "WeightBased", TranslationLanguageCode: "ru");
		model.SuggestionLanguage = "ru";
		model.NewWord.Value = "house";

		var pending = model.FindSuggestionsAsync();
		model.NewWord.Value = "home";
		model.NewWord.Value = "house";
		source.Complete(new TranslationOption("дом", "building", "https://www.wikidata.org/entity/L512", true));
		await pending;

		Assert.Empty(model.Suggestions);
		Assert.Empty(model.NewWord.Entries[0].Text);
	}

	[Fact]
	public void SelectingTranslationPreservesExistingInput()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.NewWord.Entries[0].Text = "already entered";

		model.UseSuggestion(new TranslationOption("дом", null, "https://www.wikidata.org/entity/L512"));

		Assert.Equal("already entered", model.NewWord.Entries[0].Text);
		Assert.Equal("дом", model.NewWord.Entries[1].Text);
	}

	[Theory]
	[InlineData("deck")]
	[InlineData("language")]
	public async Task ChangingSearchContextDiscardsPendingResults(string change)
	{
		var source = new SuggestionSource();
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<ITranslationSuggestionsClient>(source));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.Selected = new DictionaryDto(1, "Deck", "en", "WeightBased");
		model.SuggestionLanguage = "ru";
		model.NewWord.Value = "house";

		var pending = model.FindSuggestionsAsync();
		if (change == "deck") model.Selected = new DictionaryDto(2, "Other", "en", "WeightBased");
		else model.SuggestionLanguage = "de";
		source.Complete(new TranslationOption("дом", null, "https://www.wikidata.org/entity/L512"));
		await pending;

		Assert.Empty(model.Suggestions);
		Assert.False(model.SuggestionsBusy);
	}

	[Fact]
	public async Task ProviderFailureLeavesManualEntryAvailable()
	{
		var source = new SuggestionSource();
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<ITranslationSuggestionsClient>(source));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.Selected = new DictionaryDto(1, "Deck", "en", "WeightBased");
		model.SuggestionLanguage = "ru";
		model.NewWord.Value = "house";
		model.NewWord.Entries[0].Text = "мой перевод";

		var pending = model.FindSuggestionsAsync();
		source.Fail();
		await pending;

		Assert.Equal(Strings.SuggestionUnavailable, model.SuggestionMessage);
		Assert.Equal("мой перевод", model.NewWord.Entries[0].Text);
		Assert.False(model.SuggestionsBusy);
	}

	[Fact]
	public void SelectingWhenTranslationLinesAreFullDoesNotOverwriteThem()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		model.NewWord.Entries[0].Text = "one";
		model.NewWord.AddEntry();
		model.NewWord.Entries[1].Text = "two";
		model.NewWord.AddEntry();
		model.NewWord.Entries[2].Text = "three";

		model.UseSuggestion(new TranslationOption("дом", null, "https://www.wikidata.org/entity/L512"));

		Assert.Equal(new[] { "one", "two", "three" }, model.NewWord.Entries.Select(entry => entry.Text));
		Assert.Equal(Strings.SuggestionNoRoom, model.SuggestionMessage);
	}
	[Fact]
	public Task SearchAndSelectThroughDesktopControls() => Headless.Run(async () =>
	{
		var source = new SuggestionSource();
		var root = new AppRoot(Headless.Services(change: items => items.AddSingleton<ITranslationSuggestionsClient>(source)), new Animator { Instant = true });
		var window = Headless.Show(root, 1360, 850);
		await root.StartAsync();
		root.Session.GetRequiredService<ShellViewModel>().GoTo(AppPage.Decks);
		await Headless.SettleAsync();
		var model = root.Session.GetRequiredService<DecksViewModel>();
		model.Selected = new DictionaryDto(1, "Deck", "en", "WeightBased", TranslationLanguageCode: "ru");
		model.NewWord.Value = "house";
		var languages = window.GetVisualDescendants().OfType<ComboBox>()
			.Single(box => box.ItemsSource is IEnumerable<LanguageChoice>);
		Assert.Equal("ru", ((LanguageChoice)languages.SelectedItem!).Code);
		var search = window.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == Strings.SuggestionFind);
		search.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Assert.True(model.SuggestionsBusy);
		source.Complete(new TranslationOption("дом", "building", "https://www.wikidata.org/entity/L512", true));
		await Headless.SettleAsync();
		var result = window.GetVisualDescendants().OfType<Button>()
			.Single(button => AutomationProperties.GetName(button) == $"дом ({Strings.SuggestionApproximate}) — building");
		result.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

		Assert.Equal("дом", model.NewWord.Entries[0].Text);
		Assert.Empty(model.Suggestions);
		window.Close();
	});
	private sealed class SuggestionSource : ITranslationSuggestionsClient
	{
		private readonly TaskCompletionSource<IReadOnlyList<TranslationOption>> _pending = new();
		public bool Available => true;
		public Task<IReadOnlyList<TranslationOption>> FindAsync(string text, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken) => _pending.Task;
		public void Complete(TranslationOption option) => _pending.SetResult([option]);
		public void Fail() => _pending.SetException(new HttpRequestException());
	}
}
