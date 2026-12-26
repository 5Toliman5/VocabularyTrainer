namespace VocabularyTrainer.Desktop.Training;

public sealed record Word(string Value, string Translation);

/// <summary>Where every card of a sitting is; knows nothing about drawing.</summary>
public sealed class TrainingSession
{
	private readonly List<Word> _deck;
	private readonly Stack<Word> _pile = new();

	public TrainingSession(IEnumerable<Word> words)
	{
		_deck = [.. words];
		Draw();
	}

	public Word? Current { get; private set; }
	public bool Revealed { get; private set; }
	public int DeckCount => _deck.Count;
	public int PileCount => _pile.Count;

	public void Flip() => Revealed = !Revealed && Current is not null;

	public bool Remember()
	{
		if (Current is null)
			return false;

		_pile.Push(Current);
		Draw();
		return true;
	}

	public bool Back()
	{
		if (_pile.Count == 0)
			return false;

		if (Current is not null)
			_deck.Insert(0, Current);

		Current = _pile.Pop();
		Revealed = false;
		return true;
	}

	public bool Delete()
	{
		if (Current is null)
			return false;

		Draw();
		return true;
	}

	public void Restart()
	{
		_deck.AddRange(_pile.Reverse());
		_pile.Clear();
		if (Current is null)
			Draw();
	}

	private void Draw()
	{
		Revealed = false;
		Current = _deck.FirstOrDefault();
		if (Current is not null)
			_deck.RemoveAt(0);
	}
}

public static class DemoWords
{
	public static IReadOnlyList<Word> Create() =>
	[
		new("serendipity", "счастливая случайность"),
		new("resilient", "стойкий, жизнестойкий"),
		new("to procrastinate", "откладывать на потом"),
		new("meticulous", "дотошный"),
		new("wanderlust", "тяга к путешествиям"),
		new("ubiquitous", "вездесущий"),
		new("to take for granted", "принимать как должное"),
		new("eloquent", "красноречивый"),
	];
}
