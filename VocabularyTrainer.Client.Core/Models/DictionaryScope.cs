using System.Globalization;

namespace VocabularyTrainer.Client.Core.Models
{
	public readonly record struct DictionaryScope
	{
		public static DictionaryScope All { get; } = new(null);
		public static DictionaryScope Single(int dictionaryId) => new(dictionaryId);
		public static DictionaryScope FromNullableId(int? dictionaryId) => new(dictionaryId);

		public int? DictionaryId { get; }
		public bool IsAll => DictionaryId is null;

		private DictionaryScope(int? dictionaryId) => DictionaryId = dictionaryId;

		public override string ToString()
		{
			return DictionaryId is { } id
				? id.ToString(CultureInfo.InvariantCulture)
				: "all";
		}
	}
}
