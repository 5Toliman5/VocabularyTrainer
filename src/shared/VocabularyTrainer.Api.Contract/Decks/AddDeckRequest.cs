namespace VocabularyTrainer.Api.Contract.Decks
{
    // The default mirrors VocabularyTrainer.Domain.Models.AlgorithmCodes.Default.
    // Kept as a literal here to keep Api.Contract free of Domain references.
    public record AddDeckRequest
    (
        string Name,
        string? LanguageCode,
        string AlgorithmCode = "WeightBased",
        int? ColorRgb = null,
        int? NewWordsPerDay = null,
        int? CardBack = null,
        string? TranslationLanguageCode = null
    );
}
