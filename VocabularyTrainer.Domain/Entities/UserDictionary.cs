using Common;
using System.ComponentModel.DataAnnotations;

namespace VocabularyTrainer.Domain.Entities
{
	public class UserDictionary : EntityBase
	{
		[Required]
		public int UserId { get; set; }

		[Required]
		[MaxLength(ValidationLimits.DictionaryNameLength)]
		public string Name { get; set; } = null!;

		[MaxLength(ValidationLimits.LanguageCodeLength)]
		public string? LanguageCode { get; set; }

		public int? ColorRgb { get; set; }

		public int NewWordsPerDay { get; set; } = ValidationLimits.DefaultNewWordsPerDay;

		[Required]
		public int AlgorithmId { get; set; }

		public User User { get; set; } = null!;
		public Algorithm Algorithm { get; set; } = null!;

		public ICollection<Word> Words { get; set; } = [];
	}
}
