namespace VocabularyTrainer.Api.Contract.Dictionaries
{
    public record UpdateDictionaryRequest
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
