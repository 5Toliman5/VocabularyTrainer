using CommunityToolkit.Mvvm.ComponentModel;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Presentation;

/// <summary>The decks of the decks screen and the one on the table, shared by its parts.</summary>
public sealed partial class DeckSelection(DeckCatalog decks) : ObservableObject
{
	[ObservableProperty]
	private DeckDto? _current;

	public IReadOnlyList<DeckDto> Decks => decks.Decks;

	/// <summary>Another deck, or the same one with other data, is on the table.</summary>
	public event Action? CurrentChanged;

	/// <summary>Raised when the deck list was reloaded, even with the same content.</summary>
	public event Action? Reloaded;

	public DeckDto? Find(int? id) => decks.Find(id);

	public void Choose(int id) => Current = decks.Find(id);

	/// <summary>Has the screen show the current deck again, dropping what a control claims instead.</summary>
	public void ShowAgain() => OnPropertyChanged(nameof(Current));

	public async Task ReloadAsync(int? selectId)
	{
		await decks.RefreshAsync();
		Current = decks.Find(selectId) ?? decks.Decks.FirstOrDefault();
		Reloaded?.Invoke();
	}

	partial void OnCurrentChanged(DeckDto? value) => CurrentChanged?.Invoke();
}
