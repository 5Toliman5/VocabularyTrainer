using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

internal sealed class DeckSettingsView(DecksViewModel model, Animator animator, Panel overlay)
{
	private readonly DecksViewModel _model = model;
	private readonly Animator _animator = animator;
	private readonly Panel _overlay = overlay;

	public Control Create(DeckDraft draft)
	{
		var name = Widgets.Input(draft, nameof(DeckDraft.Name), null, ValidationLimits.DeckNameLength);
		ToolTip.SetTip(name, Strings.DeckNameHint);

		var language = LanguageInput.Create(draft.Language, code => draft.Language = code ?? "");
		var translationLanguage = LanguageInput.Create(draft.TranslationLanguage, code => draft.TranslationLanguage = code ?? "");

		var scheduled = Widgets.Field(Strings.NewWordsPerDay, NewWords(draft));
		var algorithm = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
		void ShowAlgorithm()
		{
			algorithm.Content = AlgorithmChoice(_model.Algorithms.FirstOrDefault(item => item.Code == draft.Algorithm), false, () => PickAlgorithm(draft, ShowAlgorithm));
			scheduled.IsVisible = _model.Algorithms.FirstOrDefault(item => item.Code == draft.Algorithm)?.HasSchedule == true;
		}

		ToolTip.SetTip(language, Strings.DeckLanguageHint);
		ToolTip.SetTip(algorithm, Strings.DeckAlgorithmHint);
		ToolTip.SetTip(scheduled, Strings.NewWordsPerDayHint);
		ShowAlgorithm();

		var error = Widgets.Text("", 14, Look.Current.Danger, wrap: true);
		var save = Widgets.Button(draft.Id is null ? Strings.Add : Strings.Save, () => _ = _model.Editor.SaveAsync(), ButtonKind.Primary);
		var cancel = Widgets.Button(Strings.Cancel, () => _ = _model.Editor.CancelAsync());
		var actions = Widgets.Row(10, cancel, save);
		actions.HorizontalAlignment = HorizontalAlignment.Right;
		var footer = new Panel { Children = { actions } };
		if (draft.Id is not null)
		{
			var delete = Widgets.Button(Strings.Delete, () => _ = _model.Editor.DeleteAsync(), ButtonKind.Danger);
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

		var body = Widgets.Column(12,
			Widgets.Field(Strings.NameLabel, name),
			Widgets.Field(Strings.LanguageLabel, language),
			Widgets.Field(Strings.TranslationLanguage, translationLanguage),
			Widgets.Field(Strings.AlgorithmLabel, algorithm),
			scheduled,
			Widgets.Field(Strings.CardKindHeading, new CardStyleChoice(() => draft.Back, back => draft.Back = back, large: false, animator: _animator)),
			Widgets.Field(Strings.FaceForPlayingCards, FacePicker.Create(draft.Face, face => draft.Face = face, _animator)),
			Widgets.Field(Strings.DeckColor, Colours(draft)),
			error);
		var close = Widgets.Button("×", () => _ = _model.Editor.CancelAsync(), ButtonKind.Danger, Strings.TrainingHelpClose);
		close.Width = close.Height = 40;
		close.Padding = default;
		close.CornerRadius = new CornerRadius(20);
		close.HorizontalAlignment = HorizontalAlignment.Right;
		var heading = new Grid { Children = { Widgets.Heading(draft.Id is null ? Strings.AddDeckDialogTitle : Strings.DeckSettings, 24), close } };
		return Widgets.Column(18,
			heading,
			EditorScroll(body),
			footer);
	}

	private static ScrollViewer EditorScroll(Control body)
	{
		var scroll = new ScrollViewer { Content = body, MaxHeight = 700, Padding = new Thickness(0, 0, 8, 0) };
		TopLevel? top = null;
		void Resize(object? sender, SizeChangedEventArgs e)
		{
			if (top is not null) scroll.MaxHeight = Math.Clamp(top.Bounds.Height - 300, 160, 700);
		}

		scroll.AttachedToVisualTree += (_, _) =>
		{
			top = TopLevel.GetTopLevel(scroll);
			if (top is null) return;
			top.SizeChanged += Resize;
			scroll.MaxHeight = Math.Clamp(top.Bounds.Height - 300, 160, 700);
		};
		scroll.DetachedFromVisualTree += (_, _) =>
		{
			if (top is not null) top.SizeChanged -= Resize;
			top = null;
		};
		return scroll;
	}

	// Lies over the editor; closing it leaves the rest of the draft as it was.
	private void PickAlgorithm(DeckDraft draft, Action chosen)
	{
		Modal? picker = null;
		void Close() => _overlay.Children.Remove(picker!);

		var choices = Widgets.Column(10, [.. _model.Algorithms.Select(item => AlgorithmChoice(item, item.Code == draft.Algorithm, () =>
		{
			draft.Algorithm = item.Code;
			Close();
			chosen();
		}))]);
		var cancel = Widgets.Button(Strings.Cancel, Close);
		cancel.HorizontalAlignment = HorizontalAlignment.Right;
		picker = new Modal(Widgets.Column(18,
			Widgets.Heading(Strings.AlgorithmPickTitle, 24),
			new ScrollViewer { Content = choices, MaxHeight = 480 },
			cancel), 520, Close);
		_overlay.Children.Add(picker);
	}

	/// <summary>An algorithm with what it does, as one button.</summary>
	private static Button AlgorithmChoice(AlgorithmInfo? item, bool selected, Action click)
	{
		var wording = AlgorithmPresentation.Find(item?.Code);
		var name = wording?.Name() ?? item?.DisplayName ?? "";
		var kind = selected ? ButtonKind.Primary : ButtonKind.Secondary;
		var ink = Widgets.Foreground(kind);
		var button = Widgets.Button(Widgets.Column(4,
			Widgets.Text(name, 16, ink, serif: true),
			Widgets.Text(wording?.Summary() ?? item?.Description ?? "", 13, ink, wrap: true)), click, kind, name);
		button.HorizontalAlignment = HorizontalAlignment.Stretch;
		button.HorizontalContentAlignment = HorizontalAlignment.Left;
		button.Padding = new Thickness(16, 12);
		return button;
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

	private static Control Colours(DeckDraft draft)
	{
		var swatches = Swatches(draft, out var redraw);
		return Widgets.Column(12, swatches, CustomColour(draft, redraw));
	}

	private static Control Swatches(DeckDraft draft, out Action redraw)
	{
		var panel = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
		void Draw()
		{
			panel.Children.Clear();
			// A colour chosen elsewhere stays among the choices.
			var colours = DecksViewModel.Palette.Contains(draft.Color) ? DecksViewModel.Palette : [.. DecksViewModel.Palette, draft.Color];
			foreach (var colour in colours)
			{
				var mark = Widgets.Text(colour == draft.Color ? "✓" : " ", 16, Avalonia.Media.Colors.White);
				var swatch = Widgets.Button(mark, () => { draft.Color = colour; Draw(); }, ButtonKind.Secondary, string.Format(Strings.ColorButton, $"#{colour:X6}"));
				swatch.Background = Look.Brush(DeckTiles.ColourOf(colour));
				swatch.Width = swatch.MinHeight = 40;
				swatch.Padding = default;
				panel.Children.Add(swatch);
			}
		}

		Draw();
		redraw = Draw;
		return panel;
	}

	/// <summary>Any colour at all: a slide along the hues, or its code typed in.</summary>
	private static Control CustomColour(DeckDraft draft, Action chosen)
	{
		var sample = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), BorderBrush = Look.Brush(Look.Current.Edge) };
		var hue = new Slider { Minimum = 0, Maximum = 359, Width = 220, VerticalAlignment = VerticalAlignment.Center };
		var code = new TextBox { Width = 110, MaxLength = 7, MinHeight = 38, VerticalAlignment = VerticalAlignment.Center };
		Avalonia.Automation.AutomationProperties.SetName(hue, Strings.CustomColor);
		Avalonia.Automation.AutomationProperties.SetName(code, Strings.CustomColor);

		var showing = false;
		void ShowColour()
		{
			showing = true;
			var colour = DeckTiles.ColourOf(draft.Color);
			sample.Background = Look.Brush(colour);
			hue.Value = colour.ToHsv().H;
			code.Text = $"#{draft.Color:X6}";
			showing = false;
		}

		hue.ValueChanged += (_, _) =>
		{
			if (showing)
				return;

			// Deep enough for the pale writing on the band to read.
			var colour = new HsvColor(1, hue.Value, 0.72, 0.56).ToRgb();
			draft.Color = (colour.R << 16) | (colour.G << 8) | colour.B;
			showing = true;
			sample.Background = Look.Brush(colour);
			code.Text = $"#{draft.Color:X6}";
			showing = false;
			chosen();
		};
		code.TextChanged += (_, _) =>
		{
			if (showing || code.Text is not ['#', .. var digits] || digits.Length != 6
				|| !int.TryParse(digits, System.Globalization.NumberStyles.HexNumber, null, out var value))
				return;

			draft.Color = value;
			ShowColour();
			chosen();
		};
		draft.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(DeckDraft.Color) && !showing)
				ShowColour();
		};

		ShowColour();
		return Widgets.Column(5, Widgets.Muted(Strings.CustomColor), Widgets.Row(10, sample, hue, code));
	}
}
