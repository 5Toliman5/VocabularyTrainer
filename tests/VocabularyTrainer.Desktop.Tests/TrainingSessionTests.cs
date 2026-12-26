using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Tests;

public class TrainingSessionTests
{
	private static TrainingSession Create() => new([new("one", "один"), new("two", "два"), new("three", "три")]);

	[Fact]
	public void Remember_PutsCardOnPileAndDealsNext()
	{
		var session = Create();
		session.Flip();

		session.Remember();

		Assert.Equal("two", session.Current!.Value);
		Assert.False(session.Revealed);
		Assert.Equal((1, 1), (session.DeckCount, session.PileCount));
	}

	[Fact]
	public void Back_ReturnsLastCardAndKeepsTheCurrentOneNext()
	{
		var session = Create();
		session.Remember();

		session.Back();

		Assert.Equal("one", session.Current!.Value);
		Assert.Equal(0, session.PileCount);
		session.Remember();
		Assert.Equal("two", session.Current!.Value);
	}

	[Fact]
	public void Back_WithEmptyPile_DoesNothing()
	{
		var session = Create();

		Assert.False(session.Back());
		Assert.Equal("one", session.Current!.Value);
	}

	[Fact]
	public void Delete_DropsTheCardForGood()
	{
		var session = Create();

		session.Delete();
		session.Remember();
		session.Remember();
		session.Restart();

		Assert.Equal("two", session.Current!.Value);
		Assert.Equal(1, session.DeckCount);
	}
}
