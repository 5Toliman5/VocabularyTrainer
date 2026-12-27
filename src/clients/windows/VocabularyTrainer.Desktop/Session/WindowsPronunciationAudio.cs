using System.Runtime.InteropServices;
using System.Text;
using VocabularyTrainer.Presentation;

namespace VocabularyTrainer.Desktop.Session;

internal sealed class WindowsPronunciationAudio : IPronunciationAudio, IDisposable
{
	private readonly string _alias = "vt" + Guid.NewGuid().ToString("N");
	private string? _file;
	private bool _opened;

	public WindowsPronunciationAudio() { }

	[DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode)]
	private static extern int Send(string command, StringBuilder? result, int length, IntPtr callback);

	public void Play(byte[] audio)
	{
		Stop();
		_file = Path.Combine(Path.GetTempPath(), $"vocabulary-pronunciation-{Guid.NewGuid():N}.wav");
		try
		{
			File.WriteAllBytes(_file, audio);
			Execute($"open \"{_file}\" type waveaudio alias {_alias}");
			_opened = true;
			Execute($"play {_alias}");
		}
		catch
		{
			Stop();
			throw;
		}
	}

	public void Pause() => Execute($"pause {_alias}");
	public void Resume() => Execute($"resume {_alias}");

	public bool IsPlaying
	{
		get
		{
			if (!_opened) return false;
			var state = new StringBuilder(32);
			if (Send($"status {_alias} mode", state, state.Capacity, IntPtr.Zero) != 0) return false;
			return state.ToString().Equals("playing", StringComparison.OrdinalIgnoreCase);
		}
	}

	public void Stop()
	{
		if (_opened)
		{
			Send($"close {_alias}", null, 0, IntPtr.Zero);
			_opened = false;
		}
		if (_file is not null)
		{
			File.Delete(_file);
			_file = null;
		}
	}

	private static void Execute(string command)
	{
		if (Send(command, null, 0, IntPtr.Zero) != 0) throw new InvalidOperationException("Audio playback failed.");
	}

	public void Dispose() => Stop();
}
