using System.ComponentModel.DataAnnotations;

namespace VocabularyTrainer.Domain.Entities
{
	public class UserDictionary : EntityBase
	{
		[Required]
		public int UserId { get; set; }

		[Required]
		[MaxLength(50)]
		public string Name { get; set; } = null!;

		[MaxLength(10)]
		public string? LanguageCode { get; set; }

		public int? ColorRgb { get; set; }

		[Required]
		public int AlgorithmId { get; set; }

		public User User { get; set; } = null!;
		public Algorithm Algorithm { get; set; } = null!;

		public ICollection<Word> Words { get; set; } = [];
	}
}
