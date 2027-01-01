using Avalonia.Controls;
using Avalonia;
using Avalonia.Media;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

internal static class FacePicker
{
	public static string Name(CardFace face) => face switch
	{
		CardFace.Silver => Strings.FaceSilver,
		CardFace.Blueprint => Strings.FaceBlueprint,
		CardFace.Royal => Strings.FaceRoyal,
		CardFace.Onyx => Strings.FaceOnyx,
		CardFace.Parchment => Strings.FaceParchment,
		_ => Strings.FaceMedallions,
	};

	public static Control Create(CardFace current, Action<CardFace> choose, Animator animator)
	{
		var faces = Enum.GetValues<CardFace>();
		var buttons = new Dictionary<CardFace, Button>();
		void Mark(CardFace selected)
		{
			foreach (var (face, button) in buttons)
			{
				var chosen = face == selected;
				button.BorderBrush = Look.Brush(chosen ? Look.Current.Accent : Look.Current.Edge);
				button.BorderThickness = new Thickness(chosen ? 3 : 1);
				button.Padding = new Thickness(chosen ? 4 : 6);
			}
		}

		foreach (var face in faces)
		{
			var name = Name(face);
			var picture = Art.Picture(Art.FacePicture(face), 136, 91);
			RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
			var label = Widgets.Text(name, 14, serif: true, wrap: true);
			label.TextAlignment = TextAlignment.Center;
			var button = Widgets.Button(Widgets.Column(8, picture, label), () =>
			{
				choose(face);
				Mark(face);
			}, ButtonKind.Secondary, name);
			button.Width = 164;
			button.Height = 148;
			button.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top;
			ToolTip.SetTip(button, name);
			Widgets.KeepPicturesSharp(button);
			buttons.Add(face, button);
		}

		Mark(current);
		return new CardCarousel(buttons.Values, animator, Array.IndexOf(faces, current));
	}
}
