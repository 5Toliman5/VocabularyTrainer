using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	// The Leitner rules on their own: where an answer puts a card (specs/leitner.md).
	public static class LeitnerBoxes
	{
		private static readonly int[] IntervalDays = [1, 3, 7, 14, 30];

		// Null means the answer leaves the card where it is.
		public static (int Level, DateTime NextDueAt)? Next(int? level, DateTime? dueAt, ReviewGrade grade, DateTime nowUtc)
		{
			if (grade is not (ReviewGrade.Again or ReviewGrade.Good))
			{
				throw new ArgumentOutOfRangeException(nameof(grade), grade, "Leitner knows only Again and Good.");
			}

			// Practising ahead of the date does not move it, unless the word was forgotten.
			if (dueAt > nowUtc && grade == ReviewGrade.Good) return null;

			var next = level is null || grade == ReviewGrade.Again ? 1 : Math.Min(level.Value + 1, IntervalDays.Length);

			return (next, nowUtc.AddDays(IntervalDays[next - 1]));
		}
	}
}
