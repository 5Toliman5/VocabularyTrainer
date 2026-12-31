using Shown = VocabularyTrainer.Client.Core.Models;
using Server = VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Client.Local
{
	// Between the models of the services and of the clients. The shapes follow what a client
	// gets over HTTP, so that a screen cannot tell the two modes apart.
	internal static class ClientMapping
	{
		public static Shown.WordDto ToWord(Server.WordDto word) => new()
		{
			Id = word.Id,
			DictionaryId = word.DictionaryId,
			DictionaryName = word.DictionaryName,
			Value = word.Value,
			LanguageCode = word.LanguageCode,
			Translations = word.Translations.Select(t => new Shown.WordTranslationDto(t.Text, (Shown.TranslationKind)t.Kind)).ToList(),
			AlgorithmCode = word.AlgorithmCode,
			SupportedGrades = word.SupportedGrades?.Select(ToGrade).ToList(),
			RepeatGrades = word.RepeatGrades?.Select(ToGrade).ToList(),
			DateAdded = DateTime.SpecifyKind(word.DateAdded, DateTimeKind.Utc).ToLocalTime(),
			// The concurrency token goes back exactly as it was read.
			DateModified = word.DateModified,
		};

		// A list row carries only the main translation.
		public static Shown.WordDto ToListedWord(Server.WordDto word)
		{
			var primary = word.PrimaryTranslation;

			return ToWord(word) with
			{
				Translations = string.IsNullOrEmpty(primary) ? [] : [new Shown.WordTranslationDto(primary)],
				AlgorithmCode = null,
				SupportedGrades = null,
				RepeatGrades = null,
			};
		}

		public static List<Server.WordTranslationDto> ToDomain(IReadOnlyList<Shown.WordTranslationDto> translations) =>
			translations.Select(t => new Server.WordTranslationDto(t.Text, (Server.TranslationKind)t.Kind)).ToList();

		public static Shown.DictionaryDto ToDictionary(Server.DictionaryDto d) =>
			new(d.Id, d.Name, d.LanguageCode, d.AlgorithmCode, d.WordCount, d.ColorRgb, d.NewWordsPerDay, d.CardBack, d.HasSchedule, d.TranslationLanguageCode);

		public static Shown.AlgorithmInfo ToAlgorithm(Server.AlgorithmInfo a) =>
			new(a.Code, a.DisplayName, a.Description, (Shown.AlgorithmCost)a.Cost, a.SupportedGrades.Select(ToGrade).ToList(), a.HasSchedule);

		public static Shown.ReviewGrade ToGrade(Server.ReviewGrade grade) => (Shown.ReviewGrade)grade;
	}
}
