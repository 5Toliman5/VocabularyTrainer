using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>A deck as a small stack of cards in its colour.</summary>
internal static class DeckTiles
{
	public static Color ColourOf(int? rgb) => Color.FromUInt32(0xff000000 | (uint)(rgb ?? DecksViewModel.Palette[0]));

	public static Control Stack(Color colour, long count, double width = 96, string mark = "♠")
	{
		var height = width * 0.64;
		if (Art.Night)
			colour = Grey(colour);
		var paper = Color.Parse(Art.Night ? "#6c6c6c" : "#f4ecd8");
		var canvas = new Canvas { Width = width + 12, Height = height + 14 };
		var layers = (int)Math.Clamp((count + 9) / 10, count > 0 ? 2 : 1, 6);
		for (var i = 0; i < layers; i++)
		{
			var top = i == layers - 1;
			var card = new Border
			{
				Width = width,
				Height = height,
				CornerRadius = new CornerRadius(7),
				Background = Look.Brush(paper),
				BorderBrush = Look.Brush(Color.Parse("#60000000")),
				BorderThickness = new Thickness(1),
				Padding = new Thickness(5),
				BoxShadow = BoxShadows.Parse("1 2 4 0 #60000000"),
			};
			if (top)
				card.Child = new Border
				{
					CornerRadius = new CornerRadius(4),
					Background = new LinearGradientBrush
					{
						StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
						EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
						GradientStops = [new GradientStop(Lighten(colour, 1.25), 0), new GradientStop(Lighten(colour, 0.7), 1)],
					},
					BorderBrush = Look.Brush(Color.Parse(Art.Night ? "#40b0b0b0" : "#b0f4e6c0")),
					BorderThickness = new Thickness(1),
					Child = new Border
					{
						Width = height * 0.52,
						Height = height * 0.52,
						CornerRadius = new CornerRadius(height),
						Background = Look.Brush(paper),
						BorderBrush = Look.Brush(Color.Parse(Art.Night ? "#4a4a4a" : "#c29a45")),
						BorderThickness = new Thickness(2),
						HorizontalAlignment = HorizontalAlignment.Center,
						VerticalAlignment = VerticalAlignment.Center,
						Child = new TextBlock
						{
							Text = mark,
							FontSize = height * 0.2,
							FontFamily = Look.Serif,
							Foreground = Look.Brush(Lighten(colour, 0.8)),
							HorizontalAlignment = HorizontalAlignment.Center,
							VerticalAlignment = VerticalAlignment.Center,
						},
					},
				};
			Canvas.SetLeft(card, 4 + (layers - 1 - i) * 1.2);
			Canvas.SetTop(card, (layers - 1 - i) * 2.4);
			canvas.Children.Add(card);
		}

		return canvas;
	}

	/// <summary>One choice of a deck: the stack, the name and a line of details.</summary>
	public static Button Tile(string name, string details, Color colour, long count, bool selected, Action click, string mark = "♠")
	{
		var title = Widgets.Text(selected ? $"✓ {name}" : name, 15, serif: true);
		var note = Widgets.Muted(details, 12);
		title.HorizontalAlignment = note.HorizontalAlignment = HorizontalAlignment.Center;
		var stack = Stack(colour, count, mark: mark);
		stack.HorizontalAlignment = HorizontalAlignment.Center;
		var button = Widgets.Button(Widgets.Column(8, stack, title, note), click, ButtonKind.Secondary, $"{name}, {details}");
		button.Width = 180;
		button.Padding = new Thickness(10, 14);
		if (selected)
		{
			button.BorderBrush = Look.Brush(Look.Current.Accent);
			button.BorderThickness = new Thickness(3);
		}

		return button;
	}

	/// <summary>The letters on a deck's medallion.</summary>
	public static string Mark(DeckDto deck) => string.IsNullOrEmpty(deck.LanguageCode) ? "♠" : deck.LanguageCode[..Math.Min(2, deck.LanguageCode.Length)].ToUpperInvariant();

	public static string Cards(long count)
	{
		// Only Russian counts by the last digit: 21 takes the form of 1 there and nowhere else.
		if (System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "ru")
			return string.Format(count == 1 ? Strings.Cards_One : Strings.Cards_Many, count);

		return string.Format((count % 10, count % 100) switch
		{
			(1, not 11) => Strings.Cards_One,
			(>= 2 and <= 4, < 10 or >= 20) => Strings.Cards_Few,
			_ => Strings.Cards_Many,
		}, count);
	}

	private static Color Grey(Color colour)
	{
		var shade = (byte)(colour.R * 0.24 + colour.G * 0.47 + colour.B * 0.09);
		return Color.FromRgb(shade, shade, shade);
	}

	private static Color Lighten(Color colour, double by) => Color.FromRgb(
		(byte)Math.Min(255, colour.R * by), (byte)Math.Min(255, colour.G * by), (byte)Math.Min(255, colour.B * by));
}

/// <summary>The window that chooses what to train.</summary>
internal static class DeckPicker
{
	public static Control Create(IReadOnlyList<DeckDto> decks, int? selected, Action<int?> choose, Action close)
	{
		var tiles = new List<Control>
		{
			DeckTiles.Tile(Strings.AllDecks, DeckTiles.Cards(decks.Sum(deck => (long)deck.WordCount)), Color.Parse("#3c3c46"),
				decks.Sum(deck => (long)deck.WordCount), selected is null, () => choose(null)),
		};
		tiles.AddRange(decks.Select(deck => DeckTiles.Tile(
			deck.Name,
			$"{AlgorithmPresentation.Find(deck.AlgorithmCode)?.Name() ?? deck.AlgorithmCode} · {DeckTiles.Cards(deck.WordCount)}",
			DeckTiles.ColourOf(deck.ColorRgb), deck.WordCount, selected == deck.Id, () => choose(deck.Id), DeckTiles.Mark(deck))));

		var grid = Widgets.Wrap(12, [.. tiles]);
		grid.SizeChanged += (_, e) =>
		{
			var columns = Math.Clamp((int)((e.NewSize.Width + 12) / 192), 1, 4);
			var tileWidth = Math.Max(0, Math.Floor((e.NewSize.Width - (columns - 1) * 12) / columns) - 1);
			foreach (var tile in tiles)
			{
				tile.Width = tileWidth;
			}
		};

		var cancel = Widgets.Button(Strings.Cancel, close);
		cancel.HorizontalAlignment = HorizontalAlignment.Right;
		return Widgets.Column(18,
			Widgets.Heading(Strings.ChooseDeck, 24),
			new ScrollViewer { Content = grid, MaxHeight = 440, HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled },
			cancel);
	}
}

/// <summary>What the current algorithm does and how the table is worked.</summary>
internal static class TrainingHelp
{
	public static Control Create(TrainingViewModel model, Action close)
	{
		var body = new StackPanel { Spacing = 8 };
		void Section(string title, string text)
		{
			var heading = Widgets.Text(title, 18, Look.Current.Accent, serif: true);
			heading.Margin = new Thickness(0, body.Children.Count == 0 ? 0 : 14, 0, 0);
			body.Children.Add(heading);
			body.Children.Add(Widgets.Text(text, 15, wrap: true));
		}

		if (model.HelpIsMixed)
		{
			Section(Strings.TrainingHelpAllAlgorithmsTitle, Strings.TrainingHelpMixed);
			foreach (var item in AlgorithmPresentation.All)
				Section(item.HelpTitle(), item.HelpText());
		}
		else if (AlgorithmPresentation.Find(model.HelpAlgorithm) is { } current)
			Section(current.HelpTitle(), current.HelpText());
		else
			Section(Strings.TrainingHelpAlgorithmTitle, Strings.TrainingHelpUnknown);

		Section(Strings.TrainingHelpControlsTitle, Strings.TrainingHelpControls);

		var understood = Widgets.Button(Strings.TrainingHelpClose, close, ButtonKind.Primary);
		understood.HorizontalAlignment = HorizontalAlignment.Right;
		return Widgets.Column(16,
			Widgets.Heading(Strings.TrainingHelpTitle, 24),
			Widgets.Muted(string.Format(Strings.TrainingHelpCurrentDeck, model.DeckName)),
			new ScrollViewer { Content = body, MaxHeight = 420 },
			understood);
	}
}
