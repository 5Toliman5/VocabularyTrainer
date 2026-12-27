namespace VocabularyTrainer.Presentation;

/// <summary>Told when decks or their words change on another screen, so that training does not show what is gone.</summary>
public interface IDeckChanges
{
	void Invalidate();
}
