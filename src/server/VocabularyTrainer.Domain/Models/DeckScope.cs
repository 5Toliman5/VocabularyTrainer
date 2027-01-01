using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace VocabularyTrainer.Domain.Models
{
	// Wire: IParsable accepts "all" or a deck id string.
	public readonly record struct DeckScope : IParsable<DeckScope>
	{
		public const string AllToken = "all";

		public static DeckScope All { get; } = new(null);

		public static DeckScope Single(int deckId) => new(deckId);

		// Lifts a nullable id (UI / wire convenience) into a scope.
		public static DeckScope FromNullableId(int? deckId) =>
			deckId is null ? All : Single(deckId.Value);

		public int? DeckId { get; }

		public bool IsAll => DeckId is null;

		private DeckScope(int? deckId) => DeckId = deckId;

		public override string ToString() =>
			DeckId is { } id ? id.ToString(CultureInfo.InvariantCulture) : AllToken;

		public static DeckScope Parse(string s, IFormatProvider? provider) =>
			TryParse(s, provider, out var scope)
				? scope
				: throw new FormatException($"'{s}' is not a valid DeckScope. Use '{AllToken}' or a positive integer id.");

		public static bool TryParse(
			[NotNullWhen(true)] string? s,
			IFormatProvider? provider,
			out DeckScope result)
		{
			if (string.IsNullOrWhiteSpace(s))
			{
				result = default;
				return false;
			}

			if (string.Equals(s, AllToken, StringComparison.OrdinalIgnoreCase))
			{
				result = All;
				return true;
			}

			if (int.TryParse(s, NumberStyles.Integer, provider ?? CultureInfo.InvariantCulture, out var id) && id > 0)
			{
				result = Single(id);
				return true;
			}

			result = default;
			return false;
		}
	}
}
