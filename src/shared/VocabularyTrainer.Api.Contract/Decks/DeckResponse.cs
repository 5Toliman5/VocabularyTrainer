namespace VocabularyTrainer.Api.Contract.Decks
{
    public record DeckResponse
    (
        int Id,
        string Name,
        string? LanguageCode,
        string AlgorithmCode,
        int WordCount,
        int? ColorRgb = null,
        int NewWordsPerDay = 20,
        int? CardBack = null,
        bool HasSchedule = false,
        string? TranslationLanguageCode = null
    );
}
