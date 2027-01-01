using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>A single row of card choices with a smoothly moving viewport.</summary>
internal sealed class CardCarousel : UserControl
{
	private const double Step = 172;
	private readonly Animator _animator;
	private readonly ScrollViewer _scroll;
	private double _target;
	private int _motion;
	private IPointer? _pointer;
	private Point _press;
	private double _pressOffset;
	private bool _dragging;

	public CardCarousel(IEnumerable<Button> choices, Animator animator, int selected)
	{
		_animator = animator;
		var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
		foreach (var choice in choices)
		{
			row.Children.Add(choice);
		}

		_scroll = new ScrollViewer
		{
			Content = row,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
			VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
		};
		var previous = Widgets.Button("‹", () => Move(-1), ButtonKind.Secondary, Strings.PreviousCards);
		var next = Widgets.Button("›", () => Move(1), ButtonKind.Secondary, Strings.NextCards);
		previous.Padding = next.Padding = new Thickness(8, 4);
		previous.VerticalAlignment = next.VerticalAlignment = VerticalAlignment.Center;
		ToolTip.SetTip(previous, Strings.PreviousCards);
		ToolTip.SetTip(next, Strings.NextCards);
		Content = Widgets.Columns("Auto,*,Auto", 6, previous, _scroll, next);
		AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
		_scroll.AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
		_scroll.AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
		_scroll.AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
		_scroll.PointerCaptureLost += OnCaptureLost;
		AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => ShowSelected(selected), DispatcherPriority.Loaded);
	}

	private void ShowSelected(int selected)
	{
		var max = Math.Max(0, _scroll.Extent.Width - _scroll.Viewport.Width);
		_target = Math.Clamp(selected * Step - (_scroll.Viewport.Width - Step) / 2, 0, max);
		_scroll.Offset = new Vector(_target, 0);
	}

	private void OnWheel(object? sender, PointerWheelEventArgs e)
	{
		var delta = Math.Abs(e.Delta.Y) > 0 ? e.Delta.Y : e.Delta.X;
		if (delta == 0) return;
		Move(delta < 0 ? 1 : -1);
		e.Handled = true;
	}

	private void OnPressed(object? sender, PointerPressedEventArgs e)
	{
		if (!e.GetCurrentPoint(_scroll).Properties.IsLeftButtonPressed && e.Pointer.Type != PointerType.Touch) return;
		_pointer = e.Pointer;
		_press = e.GetPosition(_scroll);
		_pressOffset = _scroll.Offset.X;
		_dragging = false;
		_motion++;
		_target = _pressOffset;
	}

	private void OnMoved(object? sender, PointerEventArgs e)
	{
		if (_pointer != e.Pointer) return;
		var distance = e.GetPosition(_scroll) - _press;
		if (!_dragging)
		{
			if (Math.Abs(distance.X) < 8 || Math.Abs(distance.X) <= Math.Abs(distance.Y)) return;
			_dragging = true;
			e.Pointer.Capture(_scroll);
		}

		var max = Math.Max(0, _scroll.Extent.Width - _scroll.Viewport.Width);
		_target = Math.Clamp(_pressOffset - distance.X, 0, max);
		_scroll.Offset = new Vector(_target, 0);
		e.Handled = true;
	}

	private void OnReleased(object? sender, PointerReleasedEventArgs e)
	{
		if (_pointer != e.Pointer) return;
		var dragged = _dragging;
		_pointer = null;
		_dragging = false;
		if (!dragged) return;

		e.Handled = true;
		e.Pointer.Capture(null);
		AnimateTo(Math.Round(_scroll.Offset.X / Step) * Step);
	}

	private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
	{
		if (e.Source != _scroll || _pointer != e.Pointer) return;
		_pointer = null;
		_dragging = false;
	}

	internal bool Move(int direction)
	{
		return AnimateTo(_target + direction * Step);
	}

	private bool AnimateTo(double requested)
	{
		var max = Math.Max(0, _scroll.Extent.Width - _scroll.Viewport.Width);
		var target = Math.Clamp(requested, 0, max);
		if (Math.Abs(target - _target) < 0.1) return false;

		_target = target;
		var start = _scroll.Offset.X;
		var motion = ++_motion;
		_ = _animator.RunAsync(260, progress =>
		{
			if (motion != _motion) return;
			_scroll.Offset = new Vector(start + (target - start) * Animator.EaseOut(progress), 0);
		});
		return true;
	}
}
