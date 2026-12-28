using Avalonia.Controls;
using Avalonia.Media;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>
/// What the cards of a deck are: playing cards, slips of paper or typed sheets; and for playing cards, their back.
/// Slips and sheets are stored as backs, but they replace the face too, so they are not offered among the backs.
/// </summary>
internal sealed class CardStyleChoice : UserControl
{
	private readonly Func<CardBack> _current;
	private readonly Action<CardBack> _choose;
	private readonly bool _large;
	private readonly List<(Func<CardBack, bool> Chosen, Button Button)> _rings = [];
	private readonly Control _backs;
	private readonly Panel _whole;
	// The back to return to when the deck becomes playing cards again.
	private CardBack _playing;

	/// <param name="large">Tiles the size of the table ones, each back with its name under it.</param>
	/// <param name="between">Shown between the kinds and the backs.</param>
	public CardStyleChoice(Func<CardBack> current, Action<CardBack> choose, bool large, Control? between = null)
	{
		(_current, _choose, _large) = (current, choose, large);
		_playing = IsPlaying(current()) ? current() : CardBack.Classic;

		var kinds = Widgets.Wrap(large ? 14 : 8,
			Kind(Strings.KindPlaying, () => _playing, IsPlaying),
			Kind(Strings.KindSlips, () => CardBack.Paper, back => back == CardBack.Paper),
			Kind(Strings.KindSheets, () => CardBack.Sheets, back => back == CardBack.Sheets));

		var spacing = large ? 14 : 8;
		var grid = new WrapPanel { ItemSpacing = spacing, LineSpacing = spacing };
		foreach (var back in Enum.GetValues<CardBack>().Where(IsPlaying))
			grid.Children.Add(Back(back));
		var heading = large
			? Widgets.Text(Strings.DeckBackHeading, 17, serif: true)
			: Widgets.Muted(Strings.BackHeading);
		_backs = Widgets.Column(8, heading, grid);

		_whole = between is null ? Widgets.Column(12, kinds, _backs) : Widgets.Column(12, kinds, between, _backs);
		Content = _whole;
		Mark();
	}

	/// <summary>Lets go of what was shown between, so that the choice for another deck can take it.</summary>
	public void Release(Control between) => _whole.Children.Remove(between);

	public static bool IsPlaying(CardBack back) => back is not (CardBack.Paper or CardBack.Sheets);

	private Button Kind(string name, Func<CardBack> back, Func<CardBack, bool> chosen)
	{
		var picture = Art.Picture(Art.BackPicture(back()), 45, 30);
		var label = Widgets.Text(name, 15);
		label.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
		return Choice(Widgets.Row(10, picture, label), name, () => back(), chosen);
	}

	private Button Back(CardBack back)
	{
		var picture = Art.Picture(Art.BackPicture(back), _large ? 136 : 60, _large ? 91 : 40);
		var name = NameOf(back);
		Control content = picture;
		if (_large)
		{
			var title = Widgets.Text(name, 14, serif: true);
			title.TextWrapping = TextWrapping.Wrap;
			title.TextAlignment = TextAlignment.Center;
			content = Widgets.Column(8, picture, title);
		}

		var button = Choice(content, name, () => back, current => current == back);
		if (_large)
		{
			// Seven of these end where the six table tiles above them do.
			button.Width = 164;
			// Room for a name of two lines, so that every tile is as tall as the next.
			button.Height = 148;
			button.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top;
		}

		return button;
	}

	private Button Choice(Control content, string name, Func<CardBack> pick, Func<CardBack, bool> chosen)
	{
		Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(content, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
		var button = Widgets.Button(content, () =>
		{
			_choose(pick());
			Mark();
		}, ButtonKind.Secondary, name);
		Widgets.KeepPicturesSharp(button);
		ToolTip.SetTip(button, name);
		_rings.Add((chosen, button));
		return button;
	}

	private void Mark()
	{
		var current = _current();
		if (IsPlaying(current))
			_playing = current;
		_backs.IsVisible = IsPlaying(current);
		foreach (var (chosen, button) in _rings)
		{
			var on = chosen(current);
			button.BorderBrush = Look.Brush(on ? Look.Current.Accent : Look.Current.Edge);
			button.BorderThickness = new Avalonia.Thickness(on ? 3 : 1);
			button.Padding = new Avalonia.Thickness(on ? 4 : 6);
		}
	}

	private static string NameOf(CardBack back) => back switch
	{
		CardBack.Midnight => Strings.BackMidnight,
		CardBack.Emerald => Strings.BackEmerald,
		CardBack.Chess => Strings.BackChess,
		CardBack.Wheels => Strings.BackWheels,
		CardBack.Rosette => Strings.BackRosette,
		CardBack.Diamonds => Strings.BackDiamonds,
		CardBack.Gold => Strings.BackGold,
		CardBack.Crown => Strings.BackCrown,
		CardBack.Compass => Strings.BackCompass,
		CardBack.Cube => Strings.BackCube,
		CardBack.Stairs => Strings.BackStairs,
		_ => Strings.BackClassic,
	};
}
