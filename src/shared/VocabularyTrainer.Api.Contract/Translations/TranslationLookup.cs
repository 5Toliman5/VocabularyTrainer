namespace VocabularyTrainer.Api.Contract.Translations;

public sealed record TranslationLookupRequest(string Text, string SourceLanguage, string TargetLanguage, bool IncludeApproximate = false);
public sealed record TranslationSuggestionResponse(string Text, string? Meaning, string SourceUrl, bool IsApproximate = false);
