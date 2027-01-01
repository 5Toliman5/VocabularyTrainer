using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Presentation.Settings;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The card and deck on the table, with deck details and selection at the right.</summary>
internal sealed class DecksView : ScreenView
{
	// The standard card and how many lines it holds.
	private const double CardWidth = 620;

	private readonly DecksViewModel _model;
	private readonly Animator _animator;
	private readonly DeckSelectionView _selection;
	private readonly ContentControl _preview = new() { HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
	private readonly TextBlock _title = Widgets.Heading("", 22);
	private readonly TextBlock _count = Widgets.Text("", 15);
	private readonly TextBlock _details = Widgets.Muted("", wrap: true);
	private bool _turning;
	private readonly Button _settings;
	private readonly CardEditorView _editor;
	private readonly Grid _card;
	private readonly Panel _stage = new();
	private readonly Control _side;
	private readonly ContentControl _languages = new();
	private readonly CardNavigationView _navigation;

	private readonly Panel _root = new();
	private readonly Panel _overlay = new();
	private DeckDraft? _shown;
	private DeckCardMotion? _flight;

	public DecksView(DecksViewModel model, Animator animator, CardFace face = CardFace.Medallions)
	{
		_model = model;
		_animator = animator;
		Watch(model, model.Runner, model.Cards, model.Editor);

		_selection = new DeckSelectionView(model);
		_editor = new CardEditorView(model, Art.FaceOnTable(face), TurnCardAsync, AddAsync);
		_card = _editor.Card;

		_navigation = new CardNavigationView(model, TurnCardAsync, ReturnToNewCardAsync);
		_stage.Children.AddRange([_preview, _card, _navigation]);
		_stage.SizeChanged += (_, _) =>
		{
			SizeCard();
			Avalonia.Threading.Dispatcher.UIThread.Post(SizeCard, Avalonia.Threading.DispatcherPriority.Loaded);
		};
		_card.Margin = new Thickness(0, 0, 0, 12);

		_settings = Widgets.Button($"⚙  {Strings.DeckSettings}", () => _ = model.EditDeckForCardsAsync());
		WrapButton(_settings);
		ToolTip.SetTip(_preview, Strings.CardBrowse);
		_preview.Transitions = [new Avalonia.Animation.TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(160) }];
		_preview.PointerEntered += (_, _) => _preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translate(0px, -8px)");
		_preview.PointerExited += (_, _) => _preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translate(0px, 0px)");
		_preview.AddHandler(PointerPressedEvent, (_, e) =>
		{
			if (_model.Selected is null) return;
			if (e.GetCurrentPoint(_preview).Properties.IsLeftButtonPressed)
			{
				e.Handled = true;
				_ = TurnCardAsync(1);
				return;
			}
			if (!e.GetCurrentPoint(_preview).Properties.IsRightButtonPressed) return;

			e.Handled = true;
			_ = _model.EditDeckForCardsAsync();
		}, Avalonia.Interactivity.RoutingStrategies.Tunnel);
		_title.TextWrapping = TextWrapping.Wrap;
		_title.TextAlignment = _count.TextAlignment = _details.TextAlignment = TextAlignment.Center;
		var chosen = Widgets.Column(10, _title, _count, _details, _settings, _languages);
		var right = Widgets.Panel(new ScrollViewer { Content = chosen }, 16);
		right.Name = "DeckDetailsPanel";
		_preview.Name = "DeckTableStack";
		right.VerticalAlignment = VerticalAlignment.Top;
		right.MaxHeight = 520;
		_side = Widgets.Columns("5*,7*", 10, right, _selection.Content);
		_side.HorizontalAlignment = HorizontalAlignment.Right;
		_side.VerticalAlignment = VerticalAlignment.Stretch;

		var header = Widgets.Column(2, Widgets.Heading(Strings.DecksPage), Widgets.Muted(Strings.DecksSubtitle, wrap: true));
		var plate = Art.Plate(header, new Thickness(18, 8));
		plate.HorizontalAlignment = HorizontalAlignment.Left;
		var table = new Panel { Children = { _stage } };
		var page = Widgets.Rows("Auto,*", plate, table);
		page.RowSpacing = 16;
		page.Margin = new Thickness(24, 20);
		_side.Margin = new Thickness(0, 0, 24, 0);
		_root.Children.AddRange([page, _side]);
		Content = new Panel { Children = { _root, _overlay } };

		model.DecksChanged += () => Render(nameof(DecksViewModel.Selected));
		model.Cards.CardSaved += Fly;
		// The size follows the lines; easing it only where things may move at all.
		if (!animator.Instant)
			_card.Transitions =
			[
				new Avalonia.Animation.DoubleTransition { Property = HeightProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new Avalonia.Animation.Easings.CubicEaseOut() },
			];
		SizeChanged += (_, _) => _flight?.Finish();
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_model.Cards.NewWord.Entries.CollectionChanged += OnLinesChanged;
		SizeCard();
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		_model.Cards.NewWord.Entries.CollectionChanged -= OnLinesChanged;
		base.OnDetachedFromVisualTree(e);
	}

	private void OnLinesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => SizeCard();

	private static void WrapButton(Button button)
	{
		if (button.Content is not TextBlock text) return;
		text.TextWrapping = TextWrapping.Wrap;
		text.TextTrimming = TextTrimming.None;
		text.TextAlignment = TextAlignment.Center;
	}

	private Task TurnCardAsync(int direction) => AnimateCardAsync(() => _model.Cards.BrowseAsync(direction));
	private Task ReturnToNewCardAsync() => AnimateCardAsync(_model.Cards.ReturnToNewAsync);

	private async Task AnimateCardAsync(Func<Task> action)
	{
		if (_turning || _flight is not null) return;
		_turning = true;
		_card.IsHitTestVisible = false;
		try
		{
			var previousId = _model.Cards.ViewedWord?.Id;
			await action();
			if (previousId == _model.Cards.ViewedWord?.Id || _animator.Instant || !IsEffectivelyVisible) return;
			var snapshot = Snapshot();
			if (CreateMotion() is not { } motion)
			{
				snapshot.Dispose();
				return;
			}
			await motion.ExchangeAsync(snapshot);
		}
		finally
		{
			_card.IsHitTestVisible = true;
			_turning = false;
		}
	}

	// The right-hand panels take space first; the card keeps its centre where that space permits.
	private void SizeCard()
	{
		// In the air the card keeps the size it was saved at.
		var room = _stage.Bounds.Size;
		if (_flight is not null || room.Width <= 0)
			return;

		_side.Width = Math.Clamp(room.Width * 0.34, 280, 450);
		var available = Math.Max(0, room.Width - _side.Width - 10);
		var deckWidth = Math.Clamp(available * 0.24, 90, 220);
		var window = TopLevel.GetTopLevel(this);
		var scale = window is null ? 1 : Math.Min(window.Bounds.Width / 1440, Math.Max(0, window.Bounds.Height - ShellView.BarSpace) / 900);
		_navigation.Width = 1440 * scale;
		_navigation.Height = 900 * scale;
		var origin = window is null ? default : _stage.TranslatePoint(default, window) ?? default;
		var tableLeft = window is null ? 0 : (window.Bounds.Width - _navigation.Width) / 2 - origin.X;
		var tableTop = window is null ? 0 : ShellView.BarSpace + (window.Bounds.Height - ShellView.BarSpace - _navigation.Height) / 2 - origin.Y;
		_navigation.Margin = new Thickness(tableLeft, tableTop, 0, 0);
		var navigationTop = tableTop + (Projection.Screen(560, 780).Y - 70) * scale;
		var heightWidth = Math.Max(0, navigationTop - 8) * CardControl.CardWidth / CardControl.CardHeight;
		var width = Math.Min(heightWidth, Math.Min(CardWidth, Math.Max(0, available - deckWidth - 10)));
		var desiredLeft = (room.Width - width) / 2;
		var left = Math.Clamp(desiredLeft, deckWidth + 10, Math.Max(deckWidth + 10, available - width));
		_card.HorizontalAlignment = HorizontalAlignment.Left;
		_card.Margin = new Thickness(left, 0, 0, 0);
		_card.Width = width;
		_card.Height = Math.Max(0, Math.Min(navigationTop - 8, width * CardControl.CardHeight / CardControl.CardWidth));
		_editor.Fit(_card.Height);
		PlaceDeck(left, room, deckWidth);
	}

	private void PlaceDeck(double cardLeft, Size room, double fallbackWidth)
	{
		if (TopLevel.GetTopLevel(this) is not { } window || _stage.TranslatePoint(default, window) is not { } origin)
		{
			_preview.Width = fallbackWidth;
			_preview.Height = fallbackWidth * 260 / 340;
			return;
		}

		var size = window.Bounds.Size;
		var scale = Math.Min(size.Width / 1440, (size.Height - ShellView.BarSpace) / 900);
		if (scale <= 0) return;
		var centre = Projection.Screen(270, Look.Current.Scene.PileY);
		var x = (size.Width - 1440 * scale) / 2 + centre.X * scale - origin.X;
		var y = ShellView.BarSpace + (size.Height - ShellView.BarSpace - 900 * scale) / 2 + centre.Y * scale - origin.Y;
		var width = Math.Min(340 * scale, Math.Max(0, cardLeft - 8));
		var height = width * 260 / 340;
		_preview.Width = width;
		_preview.Height = height;
		_preview.Margin = new Thickness(Math.Clamp(x - width / 2, 0, Math.Max(0, cardLeft - width - 8)),
			Math.Clamp(y - height / 2, 0, Math.Max(0, room.Height - height)), 0, 0);
	}

	protected override void Render(string? property)
	{
		if (property == nameof(CardEditorViewModel.ViewedWord)) _editor.ScrollToTop();
		// While the card is in the air the deck still shows what it held before it.
		if (property is null or nameof(DecksViewModel.Selected) && _flight is null)
			ShowDecks();

		_navigation.Refresh();
		_editor.Refresh();
		_settings.IsEnabled = _model.Selected is not null;

		if (_shown != _model.Editor.Editing)
			ShowEditor();
	}

	private void ShowDecks()
	{
		_editor.ShowFace();
		SizeCard();
		_selection.Refresh();

		var selected = _model.Selected;
		var back = selected is null ? "" : Art.BackPicture(_model.BackOf(selected.Id));
		var size = selected?.WordCount > 6 ? "full" : selected?.WordCount > 1 ? "half" : "last";
		_preview.Content = selected is null
			? null
			: new Image { Source = Art.Load(Art.DeckPicture(size, back)), Stretch = Stretch.Uniform };
		_title.Text = selected?.Name ?? Strings.ChooseDeck;
		_count.Text = selected is null ? "" : DeckTiles.Cards(selected.WordCount);
		_details.Text = selected is null
			? Strings.CreateDeckFirst
			: AlgorithmPresentation.Find(selected.AlgorithmCode)?.Name() ?? selected.AlgorithmCode;
		_languages.Content = selected is null ? null : DeckLanguages(selected);
	}

	private Control DeckLanguages(DeckDto deck)
	{
		var source = LanguageInput.Create(deck.LanguageCode, code => _ = _model.Editor.SetLanguageAsync(false, code));
		var target = LanguageInput.Create(deck.TranslationLanguageCode, code => _ = _model.Editor.SetLanguageAsync(true, code));
		Avalonia.Automation.AutomationProperties.SetName(source, Strings.LanguageLabel);
		Avalonia.Automation.AutomationProperties.SetName(target, Strings.TranslationLanguage);
		return Widgets.Column(8, Widgets.Field(Strings.LanguageLabel, source), Widgets.Field(Strings.TranslationLanguage, target));
	}

	private async Task AddAsync()
	{
		if (_flight is not null)
			return;

		await _model.Cards.AddAsync();
		if (_model.Cards.AddError.Length == 0 && _flight is null)
			_editor.FocusWord();
	}

	private void Fly(string word, string translation)
	{
		if (_animator.Instant || !IsEffectivelyVisible || _card.Bounds.Width <= 0 || _card.Bounds.Height <= 0) return;
		var snapshot = Snapshot();
		if (CreateMotion() is not { } motion)
		{
			snapshot.Dispose();
			return;
		}
		_ = motion.SendAsync(snapshot);
	}

	private RenderTargetBitmap Snapshot()
	{
		_card.UpdateLayout();
		var size = new PixelSize((int)Math.Ceiling(_card.Bounds.Width), (int)Math.Ceiling(_card.Bounds.Height));
		var snapshot = new RenderTargetBitmap(size);
		snapshot.Render(_card);
		return snapshot;
	}

	private DeckCardMotion? CreateMotion()
	{
		if (_card.TranslatePoint(default, _overlay) is not { } from || _preview.TranslatePoint(default, _overlay) is not { } to
			|| _overlay.Bounds.Width <= 0 || _overlay.Bounds.Height <= 0) return null;

		var back = _model.Selected is { } selected ? Art.BackPicture(_model.BackOf(selected.Id)) : Art.BackPicture(CardBack.Classic);
		var motion = new DeckCardMotion(_animator, _overlay.Bounds.Size, new Rect(from, _card.Bounds.Size), new Rect(to, _preview.Bounds.Size), back, MotionFinished);
		_flight = motion;
		_overlay.Children.Add(motion);
		Lock(true);
		return motion;
	}

	private void MotionFinished()
	{
		Bump();
		Landed();
	}

	private void Lock(bool locked)
	{
		_card.Opacity = locked ? 0 : 1;
		if (!locked) _card.RenderTransform = null;
		_card.IsEnabled = _side.IsEnabled = _navigation.IsEnabled = _preview.IsEnabled = !locked;
	}

	// The deck takes the card: it shows the new count and gives a little under it.
	private void Bump()
	{
		var flight = _flight;
		_flight = null;
		ShowDecks();
		_flight = flight;
		_preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scale(1.1)");
		_preview.Transitions = null;
		Avalonia.Threading.Dispatcher.UIThread.Post(() =>
		{
			_preview.Transitions = [new Avalonia.Animation.TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(260) }];
			_preview.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scale(1)");
		}, Avalonia.Threading.DispatcherPriority.Loaded);
	}

	private void Landed()
	{
		if (_flight is not { } flight)
			return;

		_flight = null;
		_overlay.Children.Remove(flight);
		Lock(false);
		SizeCard();
		Render(nameof(DecksViewModel.Selected));
		if (IsEffectivelyVisible)
			_editor.FocusWord();
	}

	private void ShowEditor()
	{
		_shown = _model.Editor.Editing;
		_overlay.Children.Clear();
		if (_shown is not { } draft)
			return;

		_overlay.Children.Add(new Modal(new DeckSettingsView(_model, _animator, _overlay).Create(draft), 820, () => _ = _model.Editor.CancelAsync(), () => _ = _model.Editor.SaveAsync(), dismissOnBackdrop: true));
	}
}
