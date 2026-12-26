using Avalonia.Controls;

namespace VocabularyTrainer.Desktop.Training;

/// <summary>Drives movements from the compositor's frame callback and records how far apart the frames were.</summary>
public sealed class Animator
{
	private readonly List<double> _frames = [];

	public TopLevel? Surface { get; set; }

	// Tests feed frames by hand, to stop a movement at any moment.
	public Action<Action<TimeSpan>>? FrameSource { get; set; }

	// Tests switch motion off and get the final pose at once.
	public bool Instant { get; set; }

	private bool Still => Instant || (Surface is null && FrameSource is null);

	private void Request(Action<TimeSpan> frame)
	{
		if (FrameSource is not null)
			FrameSource(frame);
		else
			Surface!.RequestAnimationFrame(frame);
	}

	/// <summary>Calls <paramref name="step"/> with progress from 0 to 1.</summary>
	public Task RunAsync(int milliseconds, Action<double> step)
	{
		if (Still)
		{
			step(1);
			return Task.CompletedTask;
		}

		var done = new TaskCompletionSource();
		var elapsed = 0.0;
		Loop(seconds =>
		{
			elapsed += seconds * 1000;
			var progress = Math.Min(1, elapsed / milliseconds);
			step(progress);
			if (progress < 1)
				return true;

			done.SetResult();
			return false;
		});
		return done.Task;
	}

	/// <summary>Calls <paramref name="step"/> every frame with the seconds passed until it returns false.</summary>
	public void Loop(Func<double, bool> step)
	{
		if (Still)
			return;

		TimeSpan? previous = null;

		// The compositor's time, not the clock: it advances evenly however late the callback runs.
		void Frame(TimeSpan time)
		{
			var seconds = previous is { } last
				? (time - last).TotalSeconds
				: 0;
			if (previous is not null)
				_frames.Add(seconds * 1000);
			previous = time;

			// A stalled frame must not make things jump.
			if (step(Math.Min(seconds, 0.05)))
				Request(Frame);
		}

		Request(Frame);
	}

	public string Report()
	{
		if (_frames.Count == 0)
			return "no frames";

		var sorted = _frames.Order().ToList();
		return FormattableString.Invariant(
			$"frames {sorted.Count}, median {sorted[sorted.Count / 2]:0.0} ms, 95% {sorted[(int)(sorted.Count * 0.95)]:0.0} ms, worst {sorted[^1]:0.0} ms, over 20 ms: {sorted.Count(f => f > 20)}");
	}

	public static double EaseOut(double t) => 1 - Math.Pow(1 - t, 3);

	public static double EaseInOut(double t) => t < 0.5
		? 4 * t * t * t
		: 1 - Math.Pow(-2 * t + 2, 3) / 2;

	// Overshoots a little and settles, as a thing with weight does.
	public static double Settle(double t) => 1 + 2.2 * Math.Pow(t - 1, 3) + 1.2 * Math.Pow(t - 1, 2);
}
