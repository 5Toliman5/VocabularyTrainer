using VocabularyTrainer.Ui.Training;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;

namespace VocabularyTrainer.Ui.Views;

/// <summary>A panel over a dimmed screen that keeps the keyboard to itself.</summary>
internal sealed class Modal : Border
{
	private readonly Action _cancel;
	private readonly Action? _accept;

	/// <param name="accept">What Enter does outside a multi-line field.</param>
	public Modal(Control content, double width, Action cancel, Action? accept = null, bool dismissOnBackdrop = false)
	{
		_cancel = cancel;
		_accept = accept;
		Background = new SolidColorBrush(Color.Parse("#99000000"));
		var panel = Widgets.Panel(content, 28);
		panel.MaxWidth = width;
		panel.Margin = new Thickness(24);
		panel.VerticalAlignment = VerticalAlignment.Center;
		panel.Background = Look.Brush(Color.FromRgb(Look.Current.Panel.R, Look.Current.Panel.G, Look.Current.Panel.B));
		panel.RenderTransform = TransformOperations.Parse("translate(0px, 24px) scale(0.96)");
		panel.Transitions = [new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new Avalonia.Animation.Easings.CubicEaseOut() }];
		Child = panel;
		if (dismissOnBackdrop)
			PointerPressed += (_, e) =>
			{
				if (ReferenceEquals(e.Source, this) && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) _cancel();
			};
		Opacity = 0;
		Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(160) }];
		KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
		Focusable = true;
		AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() =>
		{
			Opacity = 1;
			panel.RenderTransform = TransformOperations.Parse("translate(0px, 0px) scale(1)");
			if (!IsKeyboardFocusWithin)
				Focus();
		}, DispatcherPriority.Loaded);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if (e.Key == Key.Escape)
			_cancel();
		else if (e.Key == Key.Enter && !e.Handled && _accept is not null && e.Source is not Button)
			_accept();
		// Nothing below the dialog may hear the keyboard. A key typed into a field stays unhandled,
		// or Windows drops the character that follows it.
		if (e.Key is Key.Escape or Key.Enter || e.Source is not TextBox)
			e.Handled = true;
	}
}

/// <summary>Questions and short messages over whatever screen is open.</summary>
public sealed class DialogHost : Panel, IDialogs, IFilePicker
{
	public async Task<string?> SaveAsync(string title, string suggestedName)
	{
		if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
			return null;

		var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = title,
			SuggestedFileName = suggestedName,
			DefaultExtension = "db",
			FileTypeChoices = [Copies()],
		});
		return file?.TryGetLocalPath();
	}

	public async Task<string?> OpenAsync(string title)
	{
		if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
			return null;

		var chosen = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, FileTypeFilter = [Copies(), FilePickerFileTypes.All] });
		return chosen.Count > 0 ? chosen[0].TryGetLocalPath() : null;
	}

	private static FilePickerFileType Copies() => new(Strings.CopyFileType) { Patterns = ["*.db", "*.bak"] };

	private readonly StackPanel _toasts = new()
	{
		Spacing = 8,
		VerticalAlignment = VerticalAlignment.Bottom,
		HorizontalAlignment = HorizontalAlignment.Center,
		Margin = new Thickness(0, 0, 0, 24),
	};
	private readonly Panel _questions = new();

	public DialogHost() => Children.AddRange([_questions, _toasts]);

	public bool Asking => _questions.Children.Count > 0;

	public async Task<bool> ConfirmAsync(string title, string message, string action) =>
		(await AskAsync(title, message, action, null)).Confirmed;

	public Task<UnsavedChoice> UnsavedChangesAsync(string title, string message)
	{
		var answer = new TaskCompletionSource<UnsavedChoice>();
		Modal? modal = null;
		var previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
		void Close(UnsavedChoice choice)
		{
			if (!_questions.Children.Remove(modal!)) return;
			previousFocus?.Focus();
			answer.SetResult(choice);
		}

		var save = Widgets.Button(Strings.Save, () => Close(UnsavedChoice.Save), ButtonKind.Primary);
		var discard = Widgets.Button(Strings.Discard, () => Close(UnsavedChoice.Discard));
		var stay = Widgets.Button(Strings.Cancel, () => Close(UnsavedChoice.Stay));
		var buttons = Widgets.Row(8, save, discard, stay);
		var content = Widgets.Column(18, Widgets.Heading(title, 22), Widgets.Text(message, 15, wrap: true), buttons);
		modal = new Modal(content, 520, () => Close(UnsavedChoice.Stay), () => Close(UnsavedChoice.Save))
		{
			Tag = (Action)(() => Close(UnsavedChoice.Stay)),
		};
		_questions.Children.Add(modal);
		return answer.Task;
	}

	public Task<(bool Confirmed, bool Skip)> ConfirmSkippableAsync(string title, string message, string action) =>
		AskAsync(title, message, action, new CheckBox { Content = Widgets.Muted(Strings.DontAskForWordDeletion) });

	public void ShowError(string message) => Toast(message, Color.Parse(Art.Night ? "#332222" : "#7d1f28"), 7);

	public void ShowInfo(string message) => Toast(message, Color.Parse(Art.Night ? "#222c27" : "#1d5a43"), 4);

	/// <summary>Closes every question as refused, for a session that ends.</summary>
	public void Dismiss()
	{
		foreach (var modal in _questions.Children.OfType<Modal>().ToList())
			(modal.Tag as Action)?.Invoke();
	}

	private Task<(bool Confirmed, bool Skip)> AskAsync(string title, string message, string action, CheckBox? skip)
	{
		var answer = new TaskCompletionSource<(bool, bool)>();
		Modal? modal = null;
		var previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

		void Close(bool confirmed)
		{
			if (!_questions.Children.Remove(modal!))
				return;

			previousFocus?.Focus();
			answer.SetResult((confirmed, confirmed && skip?.IsChecked == true));
		}

		var yes = Widgets.Button(action, () => Close(true), ButtonKind.Danger);
		var no = Widgets.Button(Strings.Cancel, () => Close(false));
		yes.MinWidth = no.MinWidth = 140;
		var buttons = Widgets.Row(12, yes, no);
		buttons.HorizontalAlignment = HorizontalAlignment.Right;
		var body = new ScrollViewer { Content = Widgets.Text(message, 15, wrap: true), MaxHeight = 280 };
		var content = Widgets.Column(18, Widgets.Heading(title, 22), body);
		if (skip is not null)
			content.Children.Add(skip);
		content.Children.Add(buttons);

		modal = new Modal(content, 520, () => Close(false), () => Close(true)) { Tag = (Action)(() => Close(false)) };
		_questions.Children.Add(modal);
		return answer.Task;
	}

	private void Toast(string message, Color color, int seconds)
	{
		var toast = new Border
		{
			Background = new SolidColorBrush(color),
			BorderBrush = Look.Brush(Look.Current.Edge),
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(12),
			Padding = new Thickness(20, 12),
			MaxWidth = 640,
			BoxShadow = BoxShadows.Parse("0 8 22 0 #80000000"),
			Child = Widgets.Text(message, 15, Color.Parse(Art.Night ? "#c4c4c4" : "#fff6e8"), wrap: true),
		};
		toast.PointerPressed += (_, _) => _toasts.Children.Remove(toast);
		_toasts.Children.Add(toast);
		while (_toasts.Children.Count > 3)
			_toasts.Children.RemoveAt(0);
		DispatcherTimer.RunOnce(() => _toasts.Children.Remove(toast), TimeSpan.FromSeconds(seconds));
	}
}
