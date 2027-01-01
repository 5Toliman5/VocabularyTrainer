using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Ui.Training;

internal sealed class PronunciationControls : StackPanel
{
	private readonly Button _speaker = new() { IsVisible = false, CornerRadius = new CornerRadius(30), Padding = new Thickness(6), MinWidth = 0 };
	private readonly Button _replay = new() { IsVisible = false, CornerRadius = new CornerRadius(30), Padding = new Thickness(6), MinWidth = 0 };

	public PronunciationControls()
	{
		Orientation = Orientation.Horizontal;
		Spacing = 2;
		_speaker.Content = Icon("M3 9 L7 9 L12 5 L12 19 L7 15 L3 15 Z M15 9 C18 11 18 13 15 15 M17 6 C22 9 22 15 17 18");
		_replay.Content = Icon("M19 8 A8 8 0 1 0 20 14 M19 3 L19 8 L14 8");
		_speaker.Click += (_, _) => SpeakerClicked?.Invoke();
		_replay.Click += (_, _) => ReplayClicked?.Invoke();
		Children.Add(_speaker);
		Children.Add(_replay);
	}

	public event Action? SpeakerClicked;
	public event Action? ReplayClicked;

	public void SetInk(IBrush ink)
	{
		((Avalonia.Controls.Shapes.Path)_speaker.Content!).Stroke = ink;
		((Avalonia.Controls.Shapes.Path)_replay.Content!).Stroke = ink;
	}

	public void ShowState(PronunciationPlayback state)
	{
		_speaker.IsVisible = state is PronunciationPlayback.Ready or PronunciationPlayback.Playing or PronunciationPlayback.Paused;
		_replay.IsVisible = state == PronunciationPlayback.Paused;
		var label = state switch
		{
			PronunciationPlayback.Playing => Strings.PronunciationPause,
			PronunciationPlayback.Paused => Strings.PronunciationResume,
			_ => Strings.PronunciationPlay,
		};
		ToolTip.SetTip(_speaker, label);
		Avalonia.Automation.AutomationProperties.SetName(_speaker, label);
		ToolTip.SetTip(_replay, Strings.PronunciationReplay);
		Avalonia.Automation.AutomationProperties.SetName(_replay, Strings.PronunciationReplay);
	}

	private static Avalonia.Controls.Shapes.Path Icon(string geometry) => new()
	{
		Data = Geometry.Parse(geometry), Stroke = Brushes.Black, StrokeThickness = 1.8,
		Width = 22, Height = 22, Stretch = Stretch.Uniform, IsHitTestVisible = false,
	};
}
