using Common;
using System.ComponentModel.DataAnnotations;

namespace VocabularyTrainer.Domain.Entities
{
	public class Word : EntityBase
	{
		[Required]
		public int UserId { get; set; }

		[Required]
		public int DictionaryId { get; set; }

		[Required, MaxLength(ValidationLimits.WordLength)]
		public string Value { get; set; } = null!;

		[Required, MaxLength(ValidationLimits.WordLength)]
		public string NormalizedText { get; set; } = null!;

		[Required, MaxLength(ValidationLimits.LanguageCodeLength)]
		public string LanguageCode { get; set; } = null!;

		public DateTime DateAdded { get; set; }
		public DateTime DateModified { get; set; }

		public User User { get; set; } = null!;
		public UserDictionary Dictionary { get; set; } = null!;

		public ICollection<WordTranslation> Translations { get; set; } = [];
		// At most one of each per TargetKind.
		public ICollection<WordWeightBasedParams> WeightBasedParams { get; set; } = [];
		public ICollection<WordFsrsParams> FsrsParams { get; set; } = [];
		public ICollection<WordLeitnerParams> LeitnerParams { get; set; } = [];
	}
}
