using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Presentation;

/// <summary>The settings of a deck: the draft being edited, and what saving or deleting it changes.</summary>
public sealed partial class DeckSettingsEditor(
	IDecksClient client,
	DeckSelection selection,
	IDialogs dialogs,
	IDeckChanges training,
	DeckBacks backs,
	UiSettings settings,
	ShellViewModel shell,
	ActionRunner runner) : ObservableObject
{
	[ObservableProperty]
	private DeckDraft? _editing;

	// A new deck starts as playing cards, so that the face chosen for the app shows on it.
	public void New() =>
		Editing = new DeckDraft(null, CardBack.Classic, settings.DefaultDeckLanguage, settings.DefaultFace, settings.NativeLanguage);

	public void Edit()
	{
		if (selection.Current is { } deck)
			Editing = new DeckDraft(deck, backs.Of(deck.Id), face: settings.DeckFace(deck.Id));
	}

	/// <summary>Changes one of the languages of the deck on the table, without opening its settings.</summary>
	public Task SetLanguageAsync(bool translation, string? language) => runner.RunAsync(async () =>
	{
		if (selection.Current is not { } deck) return;
		var source = translation ? deck.LanguageCode : language;
		var target = translation ? language : deck.TranslationLanguageCode;
		if (source == deck.LanguageCode && target == deck.TranslationLanguageCode) return;
		var request = new UpdateDeckRequest(deck.Id, deck.Name, source, deck.AlgorithmCode, deck.ColorRgb,
			deck.NewWordsPerDay, deck.CardBack, target);
		var result = await client.UpdateAsync(request);
		if (!result.Successful)
		{
			dialogs.ShowError(Messages.Of(result));
			selection.ShowAgain();
			return;
		}
		training.Invalidate();
		await selection.ReloadAsync(deck.Id);
	});

	/// <summary>Closes the settings, asking first when something was changed.</summary>
	public Task CancelAsync() => runner.RunAsync(async () =>
	{
		if (Editing is not { } draft || (draft.Changed && !await dialogs.ConfirmAsync(Strings.DeckSettings, Strings.DiscardDeckSettings, Strings.Discard)))
			return;

		Editing = null;
	});

	public Task SaveAsync() => runner.RunAsync(async () =>
	{
		if (Editing is not { } draft)
			return;

		var name = draft.Name.Trim();
		if (name.Length == 0)
		{
			draft.Error = Strings.DeckNameRequired;
			return;
		}

		var language = draft.Language.Length == 0 ? null : draft.Language;
		int saved;
		if (draft.Id is { } id)
		{
			var result = await client.UpdateAsync(new UpdateDeckRequest(id, name, language, draft.Algorithm, draft.Color, draft.NewWordsPerDay, (int)draft.Back, draft.TranslationLanguage));
			if (!result.Successful)
			{
				draft.Error = Messages.Of(result);
				return;
			}

			saved = id;
		}
		else
		{
			var result = await client.AddAsync(new AddDeckRequest(name, language, draft.Algorithm, draft.Color, draft.NewWordsPerDay, (int)draft.Back, draft.TranslationLanguage));
			if (!result.Successful)
			{
				draft.Error = Messages.Of(result);
				return;
			}

			saved = result.Value.Id;
		}

		settings.SetDeckFace(saved, draft.Face);
		shell.CardsRestyled();
		Editing = null;
		training.Invalidate();
		await selection.ReloadAsync(saved);
		if (selection.Find(saved) is { } stored)
			backs.Show(stored, draft.Back);
	});

	public Task DeleteAsync() => runner.RunAsync(async () =>
	{
		if (Editing?.Id is not { } id || selection.Find(id) is not { } deck)
			return;

		var message = string.Format(Strings.DeleteDeckConfirmation, deck.Name, deck.WordCount);
		if (!await dialogs.ConfirmAsync(Strings.DeleteDeckTitle, message, Strings.Delete))
			return;

		var result = await client.DeleteAsync(id);
		if (!result.Successful)
		{
			Editing.Error = Messages.Of(result);
			return;
		}

		backs.Forget(id);
		settings.ForgetDeckFace(id);
		Editing = null;
		training.Invalidate();
		await selection.ReloadAsync(null);
	});
}
