using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Common.Wrappers;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Pronunciation;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Training;
using VocabularyTrainer.Ui.Views;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class WordsPronunciationTests
{
	[Fact]
	public Task SavedWordUsesTheSameSpeakerPauseAndReplay() => Headless.Run(async () =>
	{
		using var services = Headless.Services();
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<WordsViewModel>();
		var client = new Client();
		var audio = new Audio();
		using var player = new PronunciationPlayer(client, audio);
		var view = new WordsView(model, player);
		var window = Headless.Show(view, 1360, 850);
		await view.EnterAsync();
		await model.SelectAsync(model.Items[0]);
		await Headless.SettleAsync();

		var controls = window.GetVisualDescendants().OfType<PronunciationControls>().Single();
		var buttons = controls.GetVisualDescendants().OfType<Button>().ToArray();
		Assert.Equal(2, buttons.Length);
		Assert.True(buttons[0].IsVisible);
		Assert.False(buttons[1].IsVisible);
		Assert.Equal(Strings.PronunciationPlay, AutomationProperties.GetName(buttons[0]));
		buttons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Assert.Equal(PronunciationPlayback.Playing, player.State);
		buttons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Assert.Equal(PronunciationPlayback.Paused, player.State);
		Assert.True(buttons[1].IsVisible);
		await Headless.SnapshotAsync(window, "words-pronunciation-paused");
		buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Assert.Equal(PronunciationPlayback.Playing, player.State);
		Assert.Equal(2, audio.Starts);
		audio.Finish();
		await Headless.SettleAsync();
		Assert.Equal(PronunciationPlayback.Ready, player.State);
		Assert.False(buttons[1].IsVisible);

		client.UnavailableWord = model.Items[1].Id;
		await model.SelectAsync(model.Items[1]);
		await Headless.SettleAsync();
		Assert.False(audio.IsPlaying);
		Assert.Equal(PronunciationPlayback.Unavailable, player.State);
		Assert.All(buttons, button => Assert.False(button.IsVisible));
		window.Close();
	});

	[Fact]
	public Task LateAudioFromAnOldSelectionIsDiscarded() => Headless.Run(async () =>
	{
		using var services = Headless.Services();
		using var scope = services.CreateScope();
		var model = scope.ServiceProvider.GetRequiredService<WordsViewModel>();
		var client = new Client();
		var audio = new Audio();
		using var player = new PronunciationPlayer(client, audio);
		var view = new WordsView(model, player);
		var window = Headless.Show(view);
		await view.EnterAsync();
		client.DelayedWord = model.Items[0].Id;
		await model.SelectAsync(model.Items[0]);
		Assert.Equal(PronunciationPlayback.Loading, player.State);
		await model.SelectAsync(model.Items[1]);
		Assert.Equal(PronunciationPlayback.Ready, player.State);

		client.Delayed.SetResult(Result<byte[]>.Success([9]));
		await Headless.SettleAsync();
		player.Toggle();
		Assert.Equal(new byte[] { 1 }, audio.Played);
		window.Close();
	});

	private sealed class Client : IPronunciationClient
	{
		public int? UnavailableWord { get; set; }
		public int? DelayedWord { get; set; }
		public TaskCompletionSource<Result<byte[]>> Delayed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Task<Result<byte[]>> GetAsync(int wordId, CancellationToken cancellationToken = default)
		{
			if (wordId == DelayedWord) return Delayed.Task;
			if (wordId == UnavailableWord) return Task.FromResult(Result<byte[]>.Failure("unsupported", ResultErrorKind.Validation, "pronunciation.language_unsupported"));
			return Task.FromResult(Result<byte[]>.Success([1]));
		}
	}

	private sealed class Audio : IPronunciationAudio
	{
		public byte[]? Played { get; private set; }
		public bool IsPlaying { get; private set; }
		public int Starts { get; private set; }
		public void Play(byte[] audio) { Played = audio; IsPlaying = true; Starts++; }
		public void Pause() => IsPlaying = false;
		public void Resume() => IsPlaying = true;
		public void Stop() { Played = null; IsPlaying = false; }
		public void Finish() => IsPlaying = false;
	}
}
