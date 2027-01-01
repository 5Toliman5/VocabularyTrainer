namespace VocabularyTrainer.Api.Contract.Decks
{
    public record UpdateDeckRequest
    (
        string Name,
        string? LanguageCode,
        string AlgorithmCode,
        int? ColorRgb = null,
        int? NewWordsPerDay = null,
        int? CardBack = null,
        string? TranslationLanguageCode = null
    );
}
