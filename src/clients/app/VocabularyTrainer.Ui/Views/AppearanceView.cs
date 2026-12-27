using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The language, the table and the card face, chosen apart. A card back belongs to a deck, which is picked first. A choice is applied at once.</summary>
internal sealed class AppearanceView : UserControl
{
	// Wide enough for the names and notes in every language; six tables still make one row in a 1360 window.
	private const double TileWidth = 194;
	// One height for tables and faces: the longest of them, a face with a name and a note of two lines each.
	private const double TileHeight = 244;

	public AppearanceView(ShellViewModel shell, TrainingViewModel training, BackChoice backs)
	{
		var tables = new WrapPanel { ItemSpacing = 14, LineSpacing = 14 };
		foreach (var look in Look.All)
		{
			var theme = look.Theme;
			var (name, hint) = look.Describe();
			// Twice the size of the tile, for a scaled screen.
			var picture = new Image { Source = Art.Thumbnail(look.Table, 324), Width = TileWidth - 32, Height = 105, Stretch = Stretch.UniformToFill };
			RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
			var tile = Choice(picture, name, hint, shell.Settings.Theme == theme, () => shell.SetTheme(theme)).Button;
			tile.Width = TileWidth;
			tables.Children.Add(tile);
		}

		// Filled again when a back is changed: some backs decide the face.
		var faceColumn = Widgets.Column(12);
		void Faces()
		{
			faceColumn.Children.Clear();
			faceColumn.Children.Add(Widgets.Heading(Strings.FaceHeading, 20));
			faceColumn.Children.AddRange(FaceChoices(shell, training));
		}
		Faces();

		var page = Widgets.Column(16,
			Widgets.Heading(Strings.Appearance),
			Widgets.Panel(Widgets.Column(12, Widgets.Heading(Strings.LanguageHeading, 20), Language(shell)), 18),
			Widgets.Panel(Widgets.Column(12, Widgets.Heading(Strings.TableHeading, 20), tables), 18),
			Widgets.Panel(faceColumn, 18));
		if (training.Decks.Count > 0)
			page.Children.Add(Widgets.Panel(Widgets.Column(12, Widgets.Heading(Strings.BackHeading, 20), BackChoices(training, backs, Faces)), 18));
		page.Margin = new Thickness(28, 24);
		page.MaxWidth = 1280;
		Content = new ScrollViewer { Content = page };
	}

	// Each language is listed under its own name, whatever the current one is.
	private static ComboBox Language(ShellViewModel shell)
	{
		var language = new ComboBox
		{
			ItemsSource = Enum.GetValues<AppLanguage>(),
			ItemTemplate = new FuncDataTemplate<AppLanguage>((value, _) => Widgets.Text(value switch
			{
				AppLanguage.Russian => "Русский",
				AppLanguage.German => "Deutsch",
				AppLanguage.Spanish => "Español",
				_ => "English",
			})),
			SelectedItem = ShellViewModel.CurrentLanguage(shell.Settings),
			MinWidth = 260,
			MinHeight = 38,
		};
		Avalonia.Automation.AutomationProperties.SetName(language, Strings.LanguageHeading);
		language.SelectionChanged += (_, _) =>
		{
			// Posted: changing the language rebuilds this very screen.
			if (language.SelectedItem is AppLanguage chosen)
				Dispatcher.UIThread.Post(() => shell.SetLanguage(chosen));
		};
		return language;
	}

	// The back is kept per deck, so the deck is picked first.
	private static Control BackChoices(TrainingViewModel training, BackChoice backs, Action changed)
	{
		var decks = training.Decks;
		var shown = training.SelectedDeckId ?? training.TopDeckId;
		var choice = new ComboBox
		{
			ItemsSource = decks.Select(deck => deck.Name).ToList(),
			SelectedIndex = Math.Max(0, decks.ToList().FindIndex(deck => deck.Id == shown)),
			MinWidth = 260,
		};
		Avalonia.Automation.AutomationProperties.SetName(choice, Strings.ChooseDeck);
		var holder = new ContentControl();
		void Show()
		{
			var deck = decks[Math.Max(0, choice.SelectedIndex)].Id;
			holder.Content = DecksView.Backs(() => backs.Of(deck), back =>
			{
				_ = backs.ChooseAsync(deck, back);
				changed();
			}, large: true);
		}
		choice.SelectionChanged += (_, _) => Show();
		Show();
		var label = Widgets.Text($"{Strings.DeckLabel}:", 15);
		label.VerticalAlignment = VerticalAlignment.Center;
		return Widgets.Column(12, Widgets.Row(10, label, choice), holder);
	}

	private static Control[] FaceChoices(ShellViewModel shell, TrainingViewModel training)
	{
		var faces = new WrapPanel { ItemSpacing = 14, LineSpacing = 14 };
		var marks = new Dictionary<CardFace, Action<bool>>();
		// Some decks bring their own face with their back: cut paper and typed sheets.
		(IReadOnlyList<string> Decks, string Picture, string Name, string Note)[] fixedFaces =
		[
			(training.PaperDecks, "card-back-paper", Strings.FacePaper, Strings.FacePaperNote),
			(training.SheetDecks, Art.Toned("card-face-typewriter"), Strings.FaceSheet, Strings.FaceSheetNote),
		];
		var inUse = fixedFaces.Where(face => face.Decks.Count > 0).ToList();
		var locked = inUse.Count > 0;
		Control FacePreview(string asset)
		{
			var picture = Art.Picture(asset, TileWidth - 32, (TileWidth - 32) * 350 / 520.0);
			RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
			return picture;
		}

		if (locked)
		{
			foreach (var fixedFace in inUse)
			{
				var (tile, _) = Choice(FacePreview(fixedFace.Picture), fixedFace.Name, Strings.FacePaperHint, true, () => { });
				tile.Width = TileWidth;
				tile.IsEnabled = false;
				// It is a face in use: locked, but not faded like the ones that cannot be had.
				tile.Opacity = 1;
				faces.Children.Add(tile);
			}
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
			button.Width = TileWidth;
			button.IsEnabled = !locked;
			faces.Children.Add(button);
		}

		var faceNote = Widgets.Muted(Strings.FaceNightNote, wrap: true);
		faceNote.IsVisible = Art.Night && !locked;
		var paperNote = Widgets.Text(string.Join("\n", inUse.Select(face => string.Format(face.Note, string.Join(", ", face.Decks.Select(name => $"«{name}»"))))), 14, Look.Current.Accent, wrap: true);
		paperNote.IsVisible = locked;

		return [paperNote, faceNote, faces];
	}

	private static (Button Button, Action<bool> Mark) Choice(Control picture, string name, string hint, bool selected, Action choose)
	{
		picture.HorizontalAlignment = HorizontalAlignment.Center;
		var note = Widgets.Muted(hint, 12, wrap: true);
		note.MaxWidth = 290;
		var title = Widgets.Text(name, 16, serif: true, wrap: true);
		var content = Widgets.Column(8, new Border { Child = picture, CornerRadius = new CornerRadius(8), ClipToBounds = true }, title, note);
		// Posted: a change of theme rebuilds this very screen.
		var button = Widgets.Button(content, () => Dispatcher.UIThread.Post(choose), ButtonKind.Secondary, name);
		button.Height = TileHeight;
		button.VerticalContentAlignment = VerticalAlignment.Top;
		Widgets.KeepPicturesSharp(button);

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
