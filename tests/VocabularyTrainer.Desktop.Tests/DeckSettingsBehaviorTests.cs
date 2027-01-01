using Common.Wrappers;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Desktop;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.SampleData;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class DeckSettingsBehaviorTests
{
	[Fact]
	public async Task CommandsWithoutAnExistingEditorOrSavedDeck_DoNothing()
	{
		var dialogs = new RecordingDialogs { Confirm = true };
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		var count = model.Decks.Count;

		await model.Editor.SaveAsync();
		await model.Editor.DeleteAsync();
		model.NewDeck();
		await model.Editor.DeleteAsync();

		Assert.Equal(count, model.Decks.Count);
		Assert.NotNull(model.Editor.Editing);
		Assert.Equal(0, dialogs.Confirmations);
	}

	[Fact]
	public async Task DeleteEditorForRemovedDeck_DoesNothing()
	{
		var dialogs = new RecordingDialogs { Confirm = true };
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var client = scope.ServiceProvider.GetRequiredService<IDecksClient>();
		var catalog = scope.ServiceProvider.GetRequiredService<DeckCatalog>();
		await model.EnterAsync();
		var id = model.Selected!.Id;
		model.EditDeck();
		var draft = model.Editor.Editing;
		Assert.True((await client.DeleteAsync(id)).Successful);
		await catalog.RefreshAsync();

		await model.Editor.DeleteAsync();

		Assert.Same(draft, model.Editor.Editing);
		Assert.Equal(0, dialogs.Confirmations);
	}

	[Fact]
	public async Task Update_SavesTrimmedNameAndClosesEditor()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var client = scope.ServiceProvider.GetRequiredService<IDecksClient>();
		await model.EnterAsync();
		var id = model.Selected!.Id;
		model.EditDeck();
		model.Editor.Editing!.Name = "  Renamed deck  ";

		await model.Editor.SaveAsync();

		Assert.Null(model.Editor.Editing);
		Assert.Equal(id, model.Selected!.Id);
		Assert.Equal("Renamed deck", model.Selected.Name);
		Assert.Equal("Renamed deck", (await client.GetByIdAsync(id))!.Name);
	}

	[Fact]
	public async Task Create_ValidatesNameAndPreservesDraftOnDuplicate()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		var originalCount = model.Decks.Count;
		var existingName = model.Selected!.Name;
		model.NewDeck();
		var draft = model.Editor.Editing!;

		draft.Name = "  ";
		await model.Editor.SaveAsync();
		Assert.Equal(Strings.DeckNameRequired, draft.Error);
		Assert.Same(draft, model.Editor.Editing);
		Assert.Equal(originalCount, model.Decks.Count);

		draft.Name = existingName;
		await model.Editor.SaveAsync();
		Assert.NotEmpty(draft.Error);
		Assert.Same(draft, model.Editor.Editing);
		Assert.Equal(originalCount, model.Decks.Count);

		draft.Name = "  Created deck  ";
		await model.Editor.SaveAsync();
		Assert.Null(model.Editor.Editing);
		Assert.Equal("Created deck", model.Selected!.Name);
		Assert.Equal(originalCount + 1, model.Decks.Count);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task CancelChangedDeck_RespectsConfirmation(bool confirm)
	{
		var dialogs = new RecordingDialogs { Confirm = confirm };
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		model.EditDeck();
		var draft = model.Editor.Editing!;
		draft.Name += " changed";

		await model.Editor.CancelAsync();

		Assert.Equal(1, dialogs.Confirmations);
		if (confirm)
			Assert.Null(model.Editor.Editing);
		else
			Assert.Same(draft, model.Editor.Editing);
	}

	[Fact]
	public async Task CancelUnchangedDeck_DoesNotAsk()
	{
		var dialogs = new RecordingDialogs();
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		model.EditDeck();

		await model.Editor.CancelAsync();

		Assert.Null(model.Editor.Editing);
		Assert.Equal(0, dialogs.Confirmations);
	}

	[Fact]
	public async Task UpdateFailure_KeepsDraftAndOriginalDeck()
	{
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		var original = model.Selected!;
		var other = model.Decks.First(deck => deck.Id != original.Id);
		model.EditDeck();
		var draft = model.Editor.Editing!;
		draft.Name = other.Name;

		await model.Editor.SaveAsync();

		Assert.Same(draft, model.Editor.Editing);
		Assert.NotEmpty(draft.Error);
		Assert.Equal(original.Name, model.Selected!.Name);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Delete_RespectsConfirmation(bool confirm)
	{
		var dialogs = new RecordingDialogs { Confirm = confirm };
		using var services = AppServices.Build(new FakeBackend(), new UiSettings(null), items => items.AddSingleton<IDialogs>(dialogs));
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		var client = scope.ServiceProvider.GetRequiredService<IDecksClient>();
		await model.EnterAsync();
		var id = model.Selected!.Id;
		model.EditDeck();
		var draft = model.Editor.Editing;

		await model.Editor.DeleteAsync();

		Assert.Equal(1, dialogs.Confirmations);
		if (confirm)
		{
			Assert.Null(await client.GetByIdAsync(id));
			Assert.Null(model.Editor.Editing);
			Assert.DoesNotContain(model.Decks, deck => deck.Id == id);
		}
		else
		{
			Assert.NotNull(await client.GetByIdAsync(id));
			Assert.Same(draft, model.Editor.Editing);
		}
	}

	[Fact]
	public async Task DeleteFailure_PreservesTheEditorAndDeck()
	{
		var backend = new FakeBackend();
		var client = new FailingDeleteClient(new FakeDecksClient(backend));
		var dialogs = new RecordingDialogs { Confirm = true };
		using var services = AppServices.Build(backend, new UiSettings(null), items =>
		{
			items.AddSingleton<IDialogs>(dialogs);
			items.AddSingleton<IDecksClient>(client);
		});
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<DecksViewModel>();
		await model.EnterAsync();
		var id = model.Selected!.Id;
		model.EditDeck();
		var draft = model.Editor.Editing!;

		await model.Editor.DeleteAsync();

		Assert.Same(draft, model.Editor.Editing);
		Assert.NotEmpty(draft.Error);
		Assert.NotNull(await client.GetByIdAsync(id));
		Assert.Contains(model.Decks, deck => deck.Id == id);
	}

	private sealed class RecordingDialogs : IDialogs
	{
		public bool Confirm { get; init; }
		public int Confirmations { get; private set; }

		public Task<bool> ConfirmAsync(string title, string message, string action)
		{
			Confirmations++;
			return Task.FromResult(Confirm);
		}

		public Task<(bool Confirmed, bool Skip)> ConfirmSkippableAsync(string title, string message, string action) => Task.FromResult((false, false));
		public void ShowError(string message) { }
		public void ShowInfo(string message) { }
	}

	private sealed class FailingDeleteClient(IDecksClient inner) : IDecksClient
	{
		public Task<List<DeckDto>> GetAllAsync() => inner.GetAllAsync();
		public Task<DeckDto?> GetByIdAsync(int deckId) => inner.GetByIdAsync(deckId);
		public Task<Result<DeckDto>> AddAsync(AddDeckRequest request) => inner.AddAsync(request);
		public Task<Result> UpdateAsync(UpdateDeckRequest request) => inner.UpdateAsync(request);
		public Task<Result> DeleteAsync(int deckId) => Task.FromResult(Result.Failure("Deletion refused", ResultErrorKind.Conflict));
	}
}
