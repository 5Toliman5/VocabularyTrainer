namespace VocabularyTrainer.Ui.Training;

internal static class CardFlights
{
	/// <summary>An arc above the table: the card rises, turns over on the way and lands.</summary>
	public static Task FlyAsync(this Animator animator, CardControl card, Pose start, Pose end, int milliseconds, double height, Func<double, double> ease) =>
		animator.RunAsync(milliseconds, t =>
		{
			var travel = ease(t);
			var turn = Animator.EaseInOut(t);
			var arc = Math.Sin(Math.PI * Math.Min(1, t * 1.05));
			var pose = Pose.Between(start, end, travel);
			card.Pose = pose with
			{
				Y = pose.Y - height * arc,
				Spin = start.Spin + (end.Spin - start.Spin) * turn,
				Lift = start.Lift + (end.Lift - start.Lift) * turn + height * arc * 0.6,
				TiltX = pose.TiltX + 14 * arc * (height / 110),
			};
		});
}
