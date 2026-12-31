namespace VocabularyTrainer.Api.Contract.Dictionaries
{
    public record DictionaryResponse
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
