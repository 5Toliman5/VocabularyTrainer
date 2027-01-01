namespace VocabularyTrainer.Presentation;

public interface IErrorLog
{
	void Write(Exception exception);
}

/// <summary>Writes nothing, for measuring runs and heads that keep no log.</summary>
public sealed class NullErrorLog : IErrorLog
{
	public void Write(Exception exception) { }
}
