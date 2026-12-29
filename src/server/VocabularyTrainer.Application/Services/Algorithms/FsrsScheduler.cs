using VocabularyTrainer.Domain.Models;

namespace VocabularyTrainer.Application.Services.Algorithms
{
	/// <summary>How hard a word is for this person (1–10) and how many days the memory of it lasts.</summary>
	public readonly record struct FsrsMemory(double Stability, double Difficulty);

	// FSRS-6 as py-fsrs computes it (MIT, open-spaced-repetition/py-fsrs), without learning steps and fuzzing.
	// Change it only together with the reference values in the tests.
	public static class FsrsScheduler
	{
		public const double DesiredRetention = 0.9;
		public const int MaximumIntervalDays = 36500;

		private const double MinStability = 0.001;
		private const double MinDifficulty = 1;
		private const double MaxDifficulty = 10;

		private static readonly double[] W =
		[
			0.212, 1.2931, 2.3065, 8.2956, 6.4133, 0.8334, 3.0194, 0.001, 1.8722, 0.1666, 0.796,
			1.4835, 0.0614, 0.2629, 1.6483, 0.6014, 1.8729, 0.5425, 0.0912, 0.0658, 0.1542,
		];

		private static readonly double Decay = -W[20];
		private static readonly double Factor = Math.Pow(0.9, 1 / Decay) - 1;

		/// <param name="previous">Null for a word answered for the first time.</param>
		/// <param name="elapsedDays">Whole days since the previous answer.</param>
		public static FsrsMemory Next(FsrsMemory? previous, ReviewGrade grade, int elapsedDays)
		{
			// FSRS counts grades from 1.
			var rating = (int)grade + 1;

			if (previous is not { } memory)
			{
				return new FsrsMemory(Math.Max(MinStability, W[rating - 1]), Clamp(InitialDifficulty(rating)));
			}

			var stability = elapsedDays < 1
				? SameDayStability(memory.Stability, rating)
				: grade == ReviewGrade.Again
					? ForgottenStability(memory, Retrievability(memory.Stability, elapsedDays))
					: RecalledStability(memory, Retrievability(memory.Stability, elapsedDays), grade);

			return new FsrsMemory(Math.Max(MinStability, stability), NextDifficulty(memory.Difficulty, rating));
		}

		/// <summary>Days until the chance of recalling the word falls to <see cref="DesiredRetention"/>.</summary>
		public static int IntervalDays(double stability)
		{
			var days = stability / Factor * (Math.Pow(DesiredRetention, 1 / Decay) - 1);

			return (int)Math.Clamp(Math.Round(days), 1, MaximumIntervalDays);
		}

		// A first guess for a word that so far has only an SM-2 history: its interval is how long the memory
		// lasts, and an ease of 2.5 is as hard as a word first answered "Good", an ease of 1.3 the hardest.
		public static FsrsMemory FromSm2(int intervalDays, decimal easeFactor)
		{
			var usual = InitialDifficulty((int)ReviewGrade.Good + 1);
			var difficulty = usual + (2.5 - (double)easeFactor) / 1.2 * (MaxDifficulty - usual);

			return new FsrsMemory(Math.Max(1, intervalDays), Clamp(difficulty));
		}

		private static double InitialDifficulty(int rating) => W[4] - Math.Exp(W[5] * (rating - 1)) + 1;

		private static double Clamp(double difficulty) => Math.Clamp(difficulty, MinDifficulty, MaxDifficulty);

		private static double Retrievability(double stability, int elapsedDays) =>
			Math.Pow(1 + Factor * elapsedDays / stability, Decay);

		private static double SameDayStability(double stability, int rating)
		{
			var increase = Math.Exp(W[17] * (rating - 3 + W[18])) * Math.Pow(stability, -W[19]);

			return stability * (rating == 1 ? increase : Math.Max(increase, 1));
		}

		private static double ForgottenStability(FsrsMemory memory, double retrievability) => Math.Min(
			W[11] * Math.Pow(memory.Difficulty, -W[12]) * (Math.Pow(memory.Stability + 1, W[13]) - 1) * Math.Exp((1 - retrievability) * W[14]),
			memory.Stability / Math.Exp(W[17] * W[18]));

		private static double RecalledStability(FsrsMemory memory, double retrievability, ReviewGrade grade)
		{
			var hardPenalty = grade == ReviewGrade.Hard ? W[15] : 1;
			var easyBonus = grade == ReviewGrade.Easy ? W[16] : 1;

			return memory.Stability * (1 + Math.Exp(W[8]) * (11 - memory.Difficulty) * Math.Pow(memory.Stability, -W[9])
				* (Math.Exp((1 - retrievability) * W[10]) - 1) * hardPenalty * easyBonus);
		}

		private static double NextDifficulty(double difficulty, int rating)
		{
			var delta = -W[6] * (rating - 3);
			var damped = difficulty + (MaxDifficulty - difficulty) * delta / 9;

			return Clamp(W[7] * InitialDifficulty((int)ReviewGrade.Easy + 1) + (1 - W[7]) * damped);
		}
	}
}
