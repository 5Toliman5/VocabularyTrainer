using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>The table and the card face, chosen apart. A card back belongs to a deck and is chosen there. A choice is applied at once.</summary>
internal sealed class AppearanceView : UserControl
{
	/// <param name="paperDecks">Decks in training that are cut paper: while there are any, the face cannot be chosen.</param>
	public AppearanceView(ShellViewModel shell, IReadOnlyList<string> paperDecks)
	{
		var tables = new WrapPanel { ItemSpacing = 16, LineSpacing = 16 };
		// The evening sits next to the night, wherever their saved numbers are.
		foreach (var theme in new[] { TableTheme.Day, TableTheme.Evening, TableTheme.Night, TableTheme.Chess, TableTheme.Casino })
		{
			var (name, hint) = theme switch
			{
				TableTheme.Evening => (Strings.TableEvening, Strings.TableEveningHint),
				TableTheme.Night => (Strings.TableNight, Strings.TableNightHint),
				TableTheme.Day => (Strings.TableDay, Strings.TableDayHint),
				TableTheme.Chess => (Strings.TableChess, Strings.TableChessHint),
				_ => (Strings.TableCasino, Strings.TableCasinoHint),
			};
			var picture = Art.Picture(Look.Of(theme).Table, 156, 100);
			picture.Stretch = Stretch.UniformToFill;
			RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
			var tile = Choice(picture, name, hint, shell.Settings.Theme == theme, () => shell.SetTheme(theme)).Button;
			tile.Width = 188;
			tables.Children.Add(tile);
		}

		var faces = new WrapPanel { ItemSpacing = 16, LineSpacing = 16 };
		var marks = new Dictionary<CardFace, Action<bool>>();
		var locked = paperDecks.Count > 0;
		// One more tile then, and all of them still in one row.
		var width = locked ? 156 : 188;
		Control FacePreview(string asset)
		{
			var picture = Art.Picture(asset, width - 32, (width - 32) * 350 / 520.0);
			RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
			return picture;
		}

		if (locked)
		{
			faces.ItemSpacing = 12;
			var (paper, _) = Choice(FacePreview("card-back-paper"), Strings.FacePaper, Strings.FacePaperHint, true, () => { });
			paper.Width = width;
			paper.IsEnabled = false;
			// It is the face in use: locked, but not faded like the ones that cannot be had.
			paper.Opacity = 1;
			faces.Children.Add(paper);
		}
		foreach (var face in Enum.GetValues<CardFace>())
		{
			var (name, hint) = face switch
			{
				CardFace.Silver => (Strings.FaceSilver, Strings.FaceSilverHint),
				CardFace.Blueprint => (Strings.FaceBlueprint, Strings.FaceBlueprintHint),
				CardFace.Royal => (Strings.FaceRoyal, Strings.FaceRoyalHint),
				CardFace.Medallions => (Strings.FaceMedallions, Strings.FaceMedallionsHint),
				_ => (Strings.FaceParchment, Strings.FaceParchmentHint),
			};
			// Only the mark moves, so the screen stays still while the faces are compared.
			var (button, mark) = Choice(FacePreview(Art.FacePicture(face)), name, hint, !locked && shell.Settings.Face == face, () =>
			{
				shell.SetFace(face);
				foreach (var (other, select) in marks)
					select(other == face);
			});
			marks[face] = mark;
			button.Width = width;
			button.IsEnabled = !locked;
			faces.Children.Add(button);
		}

		var faceNote = Ui.Muted(Strings.FaceNightNote, wrap: true);
		faceNote.IsVisible = Art.Night && !locked;
		var paperNote = Ui.Text(locked ? string.Format(Strings.FacePaperNote, string.Join(", ", paperDecks.Select(name => $"«{name}»"))) : "", 14, Look.Current.Accent, wrap: true);
		paperNote.IsVisible = locked;

		var page = Ui.Column(16,
			Ui.Heading(Strings.Appearance),
			Ui.Panel(Ui.Column(12, Ui.Heading(Strings.TableHeading, 20), tables), 18),
			Ui.Panel(Ui.Column(12, Ui.Heading(Strings.FaceHeading, 20), paperNote, faceNote, faces), 18));
		page.Margin = new Thickness(28, 24);
		page.MaxWidth = 1060;
		Content = new ScrollViewer { Content = page };
	}

	private static (Button Button, Action<bool> Mark) Choice(Control picture, string name, string hint, bool selected, Action choose)
	{
		picture.HorizontalAlignment = HorizontalAlignment.Center;
		var note = Ui.Muted(hint, 12, wrap: true);
		note.MaxWidth = 290;
		var title = Ui.Text(name, 16, serif: true);
		var content = Ui.Column(8, new Border { Child = picture, CornerRadius = new CornerRadius(8), ClipToBounds = true }, title, note);
		// Posted: a change of theme rebuilds this very screen.
		var button = Ui.Button(content, () => Dispatcher.UIThread.Post(choose), ButtonKind.Secondary, name);
		button.Width = 316;
		button.VerticalAlignment = VerticalAlignment.Top;
		Ui.KeepPicturesSharp(button);

		// Border and padding add up to the same, so that choosing moves nothing by a pixel.
		void Ring()
		{
			var ring = selected ? 3 : button.IsKeyboardFocusWithin ? 2 : 1;
			button.BorderThickness = new Thickness(ring);
			button.Padding = new Thickness(15 - ring);
		}
		void Mark(bool chosen)
		{
			selected = chosen;
			title.Text = chosen ? $"✓ {name}" : name;
			button.BorderBrush = Look.Brush(chosen ? Look.Current.Accent : Look.Current.Edge);
			Ring();
		}

		// The club's button redraws its border with the focus; the ring of the choice has to stay.
		button.PropertyChanged += (_, change) =>
		{
			if (change.Property == InputElement.IsKeyboardFocusWithinProperty)
				Ring();
		};
		Mark(selected);
		return (button, Mark);
	}
}
