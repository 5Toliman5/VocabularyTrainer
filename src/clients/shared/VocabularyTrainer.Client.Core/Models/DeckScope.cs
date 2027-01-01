using System.Globalization;

namespace VocabularyTrainer.Client.Core.Models
{
	public readonly record struct DeckScope
	{
		public static DeckScope All { get; } = new(null);
		public static DeckScope Single(int deckId) => new(deckId);
		public static DeckScope FromNullableId(int? deckId) => new(deckId);

		public int? DeckId { get; }
		public bool IsAll => DeckId is null;

		private DeckScope(int? deckId) => DeckId = deckId;

		public override string ToString()
		{
			return DeckId is { } id
				? id.ToString(CultureInfo.InvariantCulture)
				: "all";
		}
	}
}
