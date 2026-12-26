using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Common;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;

namespace VocabularyTrainer.Desktop.Views;

/// <summary>The lines of a word: translations, explanations and mnemonics.</summary>
internal sealed class EntryRows : UserControl
{
	private readonly WordDraft _draft;
	private readonly StackPanel _rows = new() { Spacing = 8 };
	private bool _focusLast;

	public EntryRows(WordDraft draft)
	{
		_draft = draft;
		var add = Ui.Button(Strings.AddEntry, () =>
		{
			_focusLast = true;
			// A second line is usually an explanation or a mnemonic, but the kind is the user's choice.
			_draft.AddEntry();
		});
		add.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
		Content = Ui.Column(10, _rows, add);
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

	private void Render()
	{
		_rows.Children.Clear();
		foreach (var entry in _draft.Entries)
		{
			var kind = new ComboBox
			{
				ItemsSource = Enum.GetValues<TranslationKind>(),
				ItemTemplate = new FuncDataTemplate<TranslationKind>((value, _) => Ui.Text(KindName(value))),
				Width = 160,
				MinHeight = 38,
			};
			Avalonia.Automation.AutomationProperties.SetName(kind, Strings.EntryKind);
			Ui.TwoWay(kind, ComboBox.SelectedItemProperty, entry, nameof(EntryDraft.Kind));

			var text = Ui.Input(entry, nameof(EntryDraft.Text), Strings.EntryText, ValidationLimits.TranslationLength);
			text.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
			text.MaxHeight = 96;

			var remove = Ui.Button("✕", () => _draft.Entries.Remove(entry), ButtonKind.Quiet, Strings.RemoveEntry);
			remove.IsEnabled = _draft.Entries.Count > 1;
			remove.Padding = new Thickness(10, 6);
			ToolTip.SetTip(remove, Strings.RemoveEntry);

			_rows.Children.Add(Ui.Columns("Auto,*,Auto", 8, kind, text, remove));
			if (_focusLast && entry == _draft.Entries[^1])
			{
				_focusLast = false;
				Avalonia.Threading.Dispatcher.UIThread.Post(() => text.Focus());
			}
		}
	}
}
