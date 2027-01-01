using VocabularyTrainer.Client.Core.Pronunciation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public interface IPronunciationAudio
{
	void Play(byte[] audio);
	void Pause();
	void Resume();
	bool IsPlaying { get; }
	void Stop();
}

public enum PronunciationPlayback { Unavailable, Loading, Ready, Playing, Paused }

public sealed class PronunciationPlayer(IPronunciationClient client, IPronunciationAudio audio) : IDisposable
{
	private CancellationTokenSource? _pending;
	private byte[]? _audio;
	private int? _wordId;
	public event Action? Changed;
	public string Message { get; private set; } = "";
	public PronunciationPlayback State { get; private set; }

	public async Task PrepareAsync(int wordId)
	{
		Stop();
		_wordId = wordId;
		var pending = new CancellationTokenSource();
		_pending = pending;
		SetState(PronunciationPlayback.Loading);
		try
		{
			while (!pending.IsCancellationRequested)
			{
				var result = await client.GetAsync(wordId, pending.Token);
				if (pending.IsCancellationRequested) return;
				if (result.Successful)
				{
					_audio = result.Value;
					SetState(PronunciationPlayback.Ready);
					return;
				}
				if (result.ErrorCode != "pronunciation.pending")
				{
					Message = Strings.PronunciationUnavailable;
					SetState(PronunciationPlayback.Unavailable);
					return;
				}
				await Task.Delay(TimeSpan.FromSeconds(2), pending.Token);
			}
		}
		catch (OperationCanceledException) when (pending.IsCancellationRequested) { }
		catch (Exception)
		{
			if (!pending.IsCancellationRequested)
			{
				Message = Strings.PronunciationUnavailable;
				SetState(PronunciationPlayback.Unavailable);
			}
		}
		finally
		{
			if (ReferenceEquals(_pending, pending)) _pending = null;
			pending.Dispose();
		}
	}

	public async Task PlayAsync(int wordId)
	{
		if (_wordId != wordId || _audio is null) await PrepareAsync(wordId);
		if (_wordId == wordId && State == PronunciationPlayback.Ready) Toggle();
	}

	public void Toggle()
	{
		try
		{
			switch (State)
			{
				case PronunciationPlayback.Ready when _audio is not null:
					audio.Play(_audio);
					SetState(PronunciationPlayback.Playing);
					break;
				case PronunciationPlayback.Playing:
					audio.Pause();
					SetState(PronunciationPlayback.Paused);
					break;
				case PronunciationPlayback.Paused:
					audio.Resume();
					SetState(PronunciationPlayback.Playing);
					break;
			}
		}
		catch (Exception)
		{
			Message = Strings.PronunciationUnavailable;
			SetState(PronunciationPlayback.Unavailable);
		}
	}

	public void Replay()
	{
		if (_audio is null || State != PronunciationPlayback.Paused) return;
		audio.Stop();
		SetState(PronunciationPlayback.Ready);
		Toggle();
	}

	public void RefreshPlayback()
	{
		if (State == PronunciationPlayback.Playing && !audio.IsPlaying)
		{
			audio.Stop();
			SetState(PronunciationPlayback.Ready);
		}
	}

	public void Stop()
	{
		_pending?.Cancel();
		_pending = null;
		audio.Stop();
		_audio = null;
		_wordId = null;
		Message = "";
		SetState(PronunciationPlayback.Unavailable);
	}

	private void SetState(PronunciationPlayback state)
	{
		State = state;
		Changed?.Invoke();
	}

	public void Dispose() => Stop();
}
