using System.Runtime.InteropServices;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Pronunciation;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Desktop.Session;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class PronunciationPlayerTests
{
	[DllImport("winmm.dll", EntryPoint = "waveOutGetNumDevs")]
	private static extern uint AudioOutputDevices();

	[Fact]
	public void WindowsAudioCanPauseAndResumeSilentWav()
	{
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The player uses Windows audio.");
		// A build server has no sound card, and then nothing can be played.
		Assert.SkipWhen(AudioOutputDevices() == 0, "No audio output device.");
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);
		const int dataLength = 24000 * 2 * 3;
		writer.Write("RIFF"u8);
		writer.Write(36 + dataLength);
		writer.Write("WAVEfmt "u8);
		writer.Write(16);
		writer.Write((short)1);
		writer.Write((short)1);
		writer.Write(24000);
		writer.Write(48000);
		writer.Write((short)2);
		writer.Write((short)16);
		writer.Write("data"u8);
		writer.Write(dataLength);
		writer.Write(new byte[dataLength]);

		using var audio = new WindowsPronunciationAudio();
		audio.Play(stream.ToArray());
		Assert.True(audio.IsPlaying);
		audio.Pause();
		Assert.False(audio.IsPlaying);
		audio.Resume();
		Assert.True(audio.IsPlaying);
		audio.Stop();
		Assert.False(audio.IsPlaying);
	}

	[Fact]
	public void ServerSessionCanCreateThePlayer()
	{
		if (!OperatingSystem.IsWindows()) return;
		using var services = AppServices.BuildForServer(new Uri("http://localhost:8080"), new UiSettings(null));
		using var scope = services.CreateScope();

		Assert.NotNull(scope.ServiceProvider.GetRequiredService<PronunciationPlayer>());
	}

	[Fact]
	public async Task ReadyAudioIsPlayedAndCanBeStopped()
	{
		var client = new Client();
		var audio = new Audio();
		using var player = new PronunciationPlayer(client, audio);
		var playback = player.PlayAsync(1);
		client.Completion.SetResult(Result<byte[]>.Success([1, 2, 3]));
		await playback;

		Assert.Equal(new byte[] { 1, 2, 3 }, audio.Played);
		player.Stop();
		Assert.Null(audio.Played);
	}

	[Fact]
	public async Task StopDiscardsAResultThatArrivesAfterSelectionChanges()
	{
		var client = new Client();
		var audio = new Audio();
		using var player = new PronunciationPlayer(client, audio);
		var playback = player.PlayAsync(1);
		player.Stop();
		client.Completion.SetResult(Result<byte[]>.Success([1, 2, 3]));
		await playback;

		Assert.Null(audio.Played);
		Assert.Equal("", player.Message);
	}

	[Fact]
	public async Task UnavailableAudioDoesNotShowAPlayableState()
	{
		var client = new Client();
		var audio = new Audio();
		using var player = new PronunciationPlayer(client, audio);
		var playback = player.PlayAsync(1);
		client.Completion.SetResult(Result<byte[]>.Failure("unsupported", ResultErrorKind.Validation, "pronunciation.language_unsupported"));
		await playback;

		Assert.Equal(PronunciationPlayback.Unavailable, player.State);
		Assert.Null(audio.Played);
	}

	[Fact]
	public async Task PendingAudioBecomesAvailableWhenBackgroundGenerationFinishes()
	{
		var audio = new Audio();
		using var player = new PronunciationPlayer(new PendingClient(), audio);
		var preparation = player.PrepareAsync(1);
		Assert.Equal(PronunciationPlayback.Loading, player.State);
		await preparation;
		Assert.Equal(PronunciationPlayback.Ready, player.State);
		Assert.Null(audio.Played);
	}

	[Fact]
	public async Task PauseResumeAndReplayUseTheSameDownloadedAudio()
	{
		var client = new Client();
		var audio = new Audio();
		using var player = new PronunciationPlayer(client, audio);
		var prepare = player.PrepareAsync(1);
		client.Completion.SetResult(Result<byte[]>.Success([1, 2, 3]));
		await prepare;

		player.Toggle();
		Assert.Equal(PronunciationPlayback.Playing, player.State);
		player.Toggle();
		Assert.Equal(PronunciationPlayback.Paused, player.State);
		Assert.True(audio.Paused);
		player.Toggle();
		Assert.Equal(PronunciationPlayback.Playing, player.State);
		player.Toggle();
		player.Replay();
		Assert.Equal(PronunciationPlayback.Playing, player.State);
		Assert.Equal(2, audio.Starts);
	}

	private sealed class Client : IPronunciationClient
	{
		public TaskCompletionSource<Result<byte[]>> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
		public Task<Result<byte[]>> GetAsync(int wordId, CancellationToken cancellationToken = default) => Completion.Task;
	}

	private sealed class PendingClient : IPronunciationClient
	{
		private int _calls;
		public Task<Result<byte[]>> GetAsync(int wordId, CancellationToken cancellationToken = default)
		{
			_calls++;
			return Task.FromResult(_calls == 1
				? Result<byte[]>.Failure("pending", ResultErrorKind.Unknown, "pronunciation.pending")
				: Result<byte[]>.Success([1, 2, 3]));
		}
	}

	private sealed class Audio : IPronunciationAudio
	{
		public byte[]? Played { get; private set; }
		public bool Paused { get; private set; }
		public bool IsPlaying => Played is not null && !Paused;
		public int Starts { get; private set; }
		public void Play(byte[] audio) { Played = audio; Paused = false; Starts++; }
		public void Pause() => Paused = true;
		public void Resume() => Paused = false;
		public void Stop() { Played = null; Paused = false; }
	}
}
