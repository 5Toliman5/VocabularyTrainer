namespace VocabularyTrainer.Api.Contract.Words
{
    public record AddWordRequest
    (
        int DeckId,
        string Value,
        IReadOnlyList<WordTranslationDto> Translations
    );
}
