using System.Collections.Specialized;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Ui.Views;

/// <summary>
/// The lines of a word: translations, explanations and mnemonics. On a new card the number of each kind
/// is limited and a lone translation shows neither its kind nor a way to remove it.
/// </summary>
internal sealed class EntryRows : UserControl
{
	private readonly WordDraft _draft;
	private readonly bool _newCard;
	private readonly StackPanel _rows = new() { Spacing = 8 };
	private readonly List<(EntryDraft Entry, ComboBox Kind, Button Remove)> _controls = [];
	private readonly Button _add;
	private EntryDraft? _added;
	private bool _offering;
	public event Action<EntryDraft>? EntryFocused;

	/// <param name="add">The button that adds a line, when the screen places it itself.</param>
	public EntryRows(WordDraft draft, bool newCard = false, Button? add = null)
	{
		_draft = draft;
		_newCard = newCard;
		_add = add ?? Widgets.Button(Strings.AddEntry, () => { });
		_add.Click += (_, _) => Add();
		ToolTip.SetTip(_add, Strings.AddRowHint);
		if (add is null)
		{
			_add.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
			Content = Widgets.Column(10, _rows, _add);
		}
		else
			Content = _rows;
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_draft.Entries.CollectionChanged += OnEntriesChanged;
		Render();
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		_draft.Entries.CollectionChanged -= OnEntriesChanged;
		base.OnDetachedFromVisualTree(e);
	}

	private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e) => Render();

	public static string KindName(TranslationKind kind) => kind switch
	{
		TranslationKind.Explanation => Strings.ExplanationLabel,
		TranslationKind.Mnemonic => Strings.MnemonicLabel,
		_ => Strings.TranslationHeading,
	};

	private void Add()
	{
		var kind = _newCard ? _draft.NextKind : TranslationKind.Translation;
		if (kind is not { } next)
			return;

		_draft.AddEntry(next);
		_added = _draft.Entries[^1];
		Render();
	}

	private void Render()
	{
		_rows.Children.Clear();
		_controls.Clear();
		foreach (var entry in _draft.Entries)
		{
			var kind = new ComboBox
			{
				// No colour of its own: the writing takes that of the surface it lies on.
				ItemTemplate = new FuncDataTemplate<TranslationKind>((value, _) => new TextBlock { Text = KindName(value), FontSize = 14 }),
				Width = 136,
				MinHeight = 38,
			};
			Avalonia.Automation.AutomationProperties.SetName(kind, Strings.EntryKind);
			ToolTip.SetTip(kind, Strings.RowKindHint);
			kind.SelectionChanged += (_, _) =>
			{
				if (_offering || kind.SelectedItem is not TranslationKind chosen)
					return;

				entry.Kind = chosen;
				OfferKinds();
			};

			var text = Widgets.Input(entry, nameof(EntryDraft.Text), Strings.EntryText, ValidationLimits.TranslationLength);
			text.GotFocus += (_, _) => EntryFocused?.Invoke(entry);
			text.TextWrapping = TextWrapping.Wrap;
			text.MaxHeight = 96;
			ToolTip.SetTip(text, Strings.RowTextHint);

			var remove = Widgets.Button("✕", () => _draft.Entries.Remove(entry), ButtonKind.Quiet, Strings.RemoveEntry);
			if (_newCard)
				((TextBlock)remove.Content!).ClearValue(TextBlock.ForegroundProperty);
			remove.Padding = new Thickness(10, 6);
			ToolTip.SetTip(remove, Strings.RemoveRowHint);

			var row = Widgets.Columns("*,Auto,Auto", 8, text, kind, remove);
			_rows.Children.Add(row);
			_controls.Add((entry, kind, remove));
			if (entry == _added)
			{
				_added = null;
				SlideIn(row);
				Avalonia.Threading.Dispatcher.UIThread.Post(() => text.Focus());
			}
		}

		OfferKinds();
	}

	private void OfferKinds()
	{
		_offering = true;
		var alone = _draft.Entries.Count <= 1;
		foreach (var (entry, kind, remove) in _controls)
		{
			kind.ItemsSource = _newCard ? _draft.KindsFor(entry) : Enum.GetValues<TranslationKind>();
			kind.SelectedItem = entry.Kind;
			kind.IsVisible = !_newCard || !alone || entry.Kind != TranslationKind.Translation;
			remove.IsVisible = !_newCard || !alone;
			remove.IsEnabled = !alone;
		}

		_add.IsEnabled = !_newCard || _draft.NextKind is not null;
		_offering = false;
	}

	private static void SlideIn(Control row)
	{
		row.Opacity = 0;
		row.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translate(0px, -10px)");
		row.Transitions =
		[
			new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(180) },
			new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(180) },
		];
		Avalonia.Threading.Dispatcher.UIThread.Post(() =>
		{
			row.Opacity = 1;
			row.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translate(0px, 0px)");
		}, Avalonia.Threading.DispatcherPriority.Loaded);
	}
}
