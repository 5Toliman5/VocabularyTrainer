using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.DataAccess.Repositories
{
	internal static class TargetQueries
	{
		// The words that can be practised this way at all.
		public static IQueryable<Word> For(this IQueryable<Word> words, IVocabularyTrainerDbContext db, TargetKind target)
		{
			if (target == TargetKind.Recognition) return words;

			var languages = SpokenLanguages.Codes;

			return words.Where(w => languages.Contains(w.LanguageCode.ToLower())
				&& db.TrainingReviews.Any(r => r.WordId == w.Id && (r.TargetKind == null || r.TargetKind == TargetKind.Recognition)));
		}

		// Null in the history means a review made before there was anything but recognition.
		public static IQueryable<TrainingReview> Of(this IQueryable<TrainingReview> reviews, TargetKind target)
		{
			return target == TargetKind.Recognition
				? reviews.Where(r => r.TargetKind == null || r.TargetKind == target)
				: reviews.Where(r => r.TargetKind == target);
		}
	}
}
