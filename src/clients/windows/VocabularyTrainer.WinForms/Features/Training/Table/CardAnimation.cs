using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	internal enum CardMotion
	{
		None,
		Draw,
		Flip,
		Tear,
		Discard,
		Recycle,
		Return,
		Withdraw,
	}

	// Times one card movement at a time and reports each frame and the end of it.
	internal sealed class CardAnimation : IDisposable
	{
		private readonly System.Windows.Forms.Timer _timer = new() { Interval = 8 };
		private readonly Stopwatch _clock = new();

		public CardAnimation()
		{
			_timer.Tick += OnTick;
		}

		public event EventHandler? Frame;
		public event EventHandler? Elapsed;

		public CardMotion Motion { get; private set; }

		public bool IsRunning => Motion != CardMotion.None;

		public float Progress
		{
			get
			{
				var duration = Motion switch
				{
					CardMotion.Draw => 520f,
					CardMotion.Flip => 470f,
					CardMotion.Tear => 730f,
					CardMotion.Discard => 560f,
					CardMotion.Recycle => 850f,
					CardMotion.Return => 560f,
					CardMotion.Withdraw => 380f,
					_ => 1f
				};

				return Math.Clamp((float)_clock.Elapsed.TotalMilliseconds / duration, 0, 1);
			}
		}

		// The Windows "animation effects" accessibility setting.
		public static bool EnabledInSystem()
		{
			return !SystemParametersInfo(0x1042, 0, out var enabled, 0) || enabled;
		}

		// Remembers the motion without running it, for callers that complete it at once.
		public void Prepare(CardMotion motion) => Motion = motion;

		public void Start()
		{
			_clock.Restart();
			_timer.Start();
		}

		// Returns the motion that was in progress.
		public CardMotion Stop()
		{
			var motion = Motion;
			_timer.Stop();
			_clock.Reset();
			Motion = CardMotion.None;
			return motion;
		}

		public void Dispose()
		{
			Motion = CardMotion.None;
			_timer.Dispose();
		}

		private void OnTick(object? sender, EventArgs args)
		{
			var finished = Progress >= 1;
			(finished ? Elapsed : Frame)?.Invoke(this, EventArgs.Empty);
		}

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool SystemParametersInfo(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);
	}

	internal static class Easing
	{
		public static float Smooth(float value)
		{
			var t = Math.Clamp(value, 0, 1);
			return t * t * (3 - 2 * t);
		}
	}
}
