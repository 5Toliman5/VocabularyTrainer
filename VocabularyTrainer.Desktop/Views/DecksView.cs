using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Styling;
using VocabularyTrainer.Desktop.Training;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>The decks on the left, the card being written on the right, the settings of a deck in a window.</summary>
internal sealed class DecksView : ScreenView
{
	private readonly DecksViewModel _model;
	private readonly WrapPanel _decks = new() { ItemSpacing = 14, LineSpacing = 14 };
	private readonly TextBlock _title = Ui.Heading("", 22);
	private readonly TextBlock _details = Ui.Muted("");
	private readonly TextBlock _error = Ui.Text("", 14, Look.Current.Danger, wrap: true);
	private readonly TextBlock _added = Ui.Text("", 14, Look.Current.Accent, wrap: true);
	private readonly Button _settings;
	private readonly Button _add;
	private readonly TextBox _word;
	private readonly Panel _overlay = new();
	private DeckDraft? _shown;

	public DecksView(DecksViewModel model)
	{
		_model = model;
		Watch(model, model.Runner);

		var newDeck = Ui.Button($"+ {Strings.NewDeck}", model.NewDeck, ButtonKind.Primary);
		newDeck.HorizontalAlignment = HorizontalAlignment.Left;
		var left = Ui.Rows("Auto,Auto,*",
			Ui.Heading(Strings.MyDecks),
			Ui.Column(12, Ui.Muted(Strings.DecksSubtitle, wrap: true), newDeck),
			new ScrollViewer { Content = _decks, Padding = new Thickness(2, 6, 2, 12) });
		left.RowSpacing = 12;

		_settings = Ui.Button($"⚙  {Strings.DeckSettings}", model.EditDeck);
		_add = Ui.Button(Strings.AddCard, () => _ = AddAsync(), ButtonKind.Primary);
		_add.MinWidth = 180;
		_word = Ui.Input(model.NewWord, nameof(WordDraft.Value), Strings.WordHint, ValidationLimits.WordLength);
		_word.FontSize = 20;
		var pin = new CheckBox { Content = Ui.Text(Strings.Pin) };
		ToolTip.SetTip(pin, Strings.PinRowsHint);
		Ui.TwoWay(pin, CheckBox.IsCheckedProperty, model, nameof(DecksViewModel.PinEntries));

		var header = Ui.Columns("*,Auto", 12, Ui.Column(2, _title, _details), _settings);
		var footer = Ui.Column(8, _error, _added, Ui.Columns("*,Auto", 12, pin, _add));
		var form = Ui.Column(14, Ui.Field(Strings.WordLabel, _word), Ui.Muted(Strings.Translations), new EntryRows(model.NewWord));
		var card = Ui.Rows("Auto,*,Auto", header, new ScrollViewer { Content = form, Padding = new Thickness(0, 0, 8, 0) }, footer);
		card.RowSpacing = 16;

		// Ctrl+Enter adds the card from any field.
		card.AddHandler(KeyDownEvent, (_, e) =>
		{
			if (e.Key == Key.Enter && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Source == _word))
			{
				e.Handled = true;
				_ = AddAsync();
			}
		});

		var page = Ui.Columns("*,1.05*", 20, left, Ui.Panel(card));
		page.Margin = new Thickness(28, 24);
		Content = new Panel { Children = { page, _overlay } };

		model.DecksChanged += () => Render(nameof(DecksViewModel.Selected));
	}

	protected override void Render(string? property)
	{
		if (property is null or nameof(DecksViewModel.Selected))
		{
			_decks.Children.Clear();
			foreach (var deck in _model.Decks)
				_decks.Children.Add(DeckTiles.Tile(
					deck.Name,
					$"{LanguageChoice.NameOf(deck.LanguageCode)} · {DeckTiles.Cards(deck.WordCount)}",
					DeckTiles.ColourOf(deck.ColorRgb), deck.WordCount, _model.Selected?.Id == deck.Id,
					() => _model.Select(deck.Id), DeckTiles.Mark(deck)));

			var selected = _model.Selected;
			_title.Text = selected?.Name ?? Strings.ChooseDeck;
			_details.Text = selected is null
				? Strings.CreateDeckFirst
				: $"{AlgorithmPresentation.Find(selected.AlgorithmCode)?.Name() ?? selected.AlgorithmCode} · {DeckTiles.Cards(selected.WordCount)}";
		}

		_error.Text = _model.AddError;
		_error.IsVisible = _model.AddError.Length > 0;
		_added.Text = _model.AddedNote;
		_added.IsVisible = _model.AddedNote.Length > 0;
		_add.IsEnabled = _model.Selected is not null && !_model.Runner.IsBusy;
		_settings.IsEnabled = _model.Selected is not null;

		if (_shown != _model.Editing)
			ShowEditor();
	}

	private async Task AddAsync()
	{
		await _model.AddWordAsync();
		if (_model.AddError.Length == 0)
			_word.Focus();
	}

	private void ShowEditor()
	{
		_shown = _model.Editing;
		_overlay.Children.Clear();
		if (_shown is not { } draft)
			return;

		_overlay.Children.Add(new Modal(Editor(draft), 560, () => _ = _model.CancelEditAsync(), () => _ = _model.SaveDeckAsync()));
	}

	private Control Editor(DeckDraft draft)
	{
		var name = Ui.Input(draft, nameof(DeckDraft.Name), null, ValidationLimits.DictionaryNameLength);

		var languages = LanguageChoice.All();
		var language = new AutoCompleteBox
		{
			ItemsSource = languages,
			Text = languages.FirstOrDefault(choice => choice.Code == draft.Language)?.Name ?? "",
			FilterMode = AutoCompleteFilterMode.Contains,
			MinimumPrefixLength = 0,
			MaxDropDownHeight = 240,
			PlaceholderText = Strings.NoLanguage,
		};
		language.TextChanged += (_, _) => draft.Language = languages
			.FirstOrDefault(choice => string.Equals(choice.Name, language.Text, StringComparison.CurrentCultureIgnoreCase))?.Code ?? "";

		var scheduled = Ui.Field(Strings.NewWordsPerDay, NewWords(draft));
		var algorithm = new ComboBox
		{
			ItemsSource = _model.Algorithms,
			ItemTemplate = new FuncDataTemplate<AlgorithmInfo>((item, _) =>
				Ui.Text(item is null ? "" : AlgorithmPresentation.Find(item.Code)?.Name() ?? item.DisplayName)),
			SelectedItem = _model.Algorithms.FirstOrDefault(item => item.Code == draft.Algorithm),
			HorizontalAlignment = HorizontalAlignment.Stretch,
			MinHeight = 38,
		};
		algorithm.SelectionChanged += (_, _) =>
		{
			if (algorithm.SelectedItem is AlgorithmInfo item)
				draft.Algorithm = item.Code;
			scheduled.IsVisible = AlgorithmPresentation.Find(draft.Algorithm)?.HasSchedule == true;
		};
		scheduled.IsVisible = AlgorithmPresentation.Find(draft.Algorithm)?.HasSchedule == true;

		var error = Ui.Text("", 14, Look.Current.Danger, wrap: true);
		var save = Ui.Button(draft.Id is null ? Strings.Add : Strings.Save, () => _ = _model.SaveDeckAsync(), ButtonKind.Primary);
		var cancel = Ui.Button(Strings.Cancel, () => _ = _model.CancelEditAsync());
		var actions = Ui.Row(10, cancel, save);
		actions.HorizontalAlignment = HorizontalAlignment.Right;
		var footer = new Panel { Children = { actions } };
		if (draft.Id is not null)
		{
			var delete = Ui.Button(Strings.Delete, () => _ = _model.DeleteDeckAsync(), ButtonKind.Danger);
			delete.HorizontalAlignment = HorizontalAlignment.Left;
			footer.Children.Add(delete);
		}

		void ShowError(object? sender, PropertyChangedEventArgs? e)
		{
			error.Text = draft.Error;
			error.IsVisible = draft.Error.Length > 0;
		}

		draft.PropertyChanged += ShowError;
		ShowError(null, null);

		var body = Ui.Column(12,
			Ui.Field(Strings.NameLabel, name),
			Ui.Field(Strings.LanguageLabel, language),
			Ui.Field(Strings.AlgorithmLabel, algorithm),
			scheduled,
			Ui.Field(Strings.DeckColor, Swatches(draft)),
			Ui.Field(Strings.BackHeading, Backs(draft)),
			error);
		return Ui.Column(18,
			Ui.Heading(draft.Id is null ? Strings.AddDictionaryDialogTitle : Strings.DeckSettings, 24),
			new ScrollViewer { Content = body, MaxHeight = 520, Padding = new Thickness(0, 0, 8, 0) },
			footer);
	}

	private static NumericUpDown NewWords(DeckDraft draft)
	{
		var input = new NumericUpDown
		{
			Minimum = 0,
			Maximum = ValidationLimits.MaxNewWordsPerDay,
			Increment = 5,
			FormatString = "0",
			Value = draft.NewWordsPerDay,
		};
		input.ValueChanged += (_, _) => draft.NewWordsPerDay = (int)(input.Value ?? 0);
		return input;
	}

	private static Control Backs(DeckDraft draft)
	{
		var panel = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
		var rings = new List<(CardBack Back, Button Button)>();
		void Mark()
		{
			foreach (var (back, button) in rings)
			{
				var chosen = back == draft.Back;
				button.BorderBrush = Look.Brush(chosen ? Look.Current.Accent : Look.Current.Edge);
				button.BorderThickness = new Thickness(chosen ? 3 : 1);
				button.Padding = new Thickness(chosen ? 4 : 6);
			}
		}

		void Add(CardBack back, Control content, string name)
		{
			var button = Ui.Button(content, () => { draft.Back = back; Mark(); }, ButtonKind.Secondary, name);
			Ui.KeepPicturesSharp(button);
			ToolTip.SetTip(button, name);
			rings.Add((back, button));
			panel.Children.Add(button);
		}

		foreach (var back in Enum.GetValues<CardBack>())
		{
			var picture = Art.Picture(Art.BackPicture(back), 84, 56);
			Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
			Add(back, picture, back switch
			{
				CardBack.Midnight => Strings.BackMidnight,
				CardBack.Emerald => Strings.BackEmerald,
				CardBack.Chess => Strings.BackChess,
				_ => Strings.BackClassic,
			});
		}

		Mark();
		return panel;
	}

	private static Control Swatches(DeckDraft draft)
	{
		var panel = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
		void Draw()
		{
			panel.Children.Clear();
			// A colour chosen elsewhere stays among the choices.
			var colours = DecksViewModel.Palette.Contains(draft.Color) ? DecksViewModel.Palette : [.. DecksViewModel.Palette, draft.Color];
			foreach (var colour in colours)
			{
				var mark = Ui.Text(colour == draft.Color ? "✓" : " ", 16, Avalonia.Media.Colors.White);
				var swatch = Ui.Button(mark, () => { draft.Color = colour; Draw(); }, ButtonKind.Secondary, string.Format(Strings.ColorButton, $"#{colour:X6}"));
				swatch.Background = Look.Brush(DeckTiles.ColourOf(colour));
				swatch.Width = swatch.MinHeight = 40;
				swatch.Padding = default;
				panel.Children.Add(swatch);
			}
		}

		Draw();
		return panel;
	}
}
