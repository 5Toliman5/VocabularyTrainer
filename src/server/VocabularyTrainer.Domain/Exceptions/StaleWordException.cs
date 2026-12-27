namespace VocabularyTrainer.Domain.Exceptions;

public sealed class StaleWordException() : Exception("The word has changed. Reopen it to load the latest version.");
