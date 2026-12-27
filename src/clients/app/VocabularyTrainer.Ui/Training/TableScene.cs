namespace VocabularyTrainer.Ui.Training;

/// <summary>What stands on a table and where. A theme names its scene; the table asks the scene, never the theme.</summary>
public sealed record TableScene
{
	/// <summary>Where the current card is read.</summary>
	public required Pose CardRest { get; init; }

	public required double PileY { get; init; }

	/// <summary>How far thrown cards may fall from the middle of the pile, and how much they may turn.</summary>
	public required (double X, double Y, double Angle) PileSpread { get; init; }

	public required double DeckCountDrop { get; init; }

	/// <summary>Words are typed onto the card, whatever it is made of.</summary>
	public bool TypesWords { get; init; }

	/// <summary>What a card is deleted with.</summary>
	public required Func<Animator, Eraser> CreateEraser { get; init; }

	public static TableScene Cards { get; } = new()
	{
		CardRest = new(720, 430, -1.2, 1, TiltX: CardControl.ReadingTilt, Lift: 58),
		PileY = 420,
		PileSpread = (80, 56, 70),
		DeckCountDrop = 135,
		CreateEraser = animator => new ScissorsEraser(animator),
	};

	public static TableScene Typing { get; } = new()
	{
		// Above the platen of the typewriter.
		CardRest = new(720, 192, -0.4, 0.86, TiltX: CardControl.ReadingTilt, Lift: 46),
		// The tray lies lower (casino.py), clear of the basket above it.
		PileY = 490,
		// Sheets thrown into the wire tray lie nearly square to it.
		PileSpread = (30, 20, 14),
		DeckCountDrop = 150,
		TypesWords = true,
		CreateEraser = animator => new BasketEraser(animator),
	};
}
