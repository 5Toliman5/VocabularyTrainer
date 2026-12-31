using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Ui.Views;

/// <summary>The panel of the settings pages that says when to be reminded. It reads the settings when shown.</summary>
internal sealed class RemindersCard : ScreenView
{
	private readonly RemindersViewModel _model;
	private readonly CheckBox _enabled = new() { Content = Widgets.Text(Strings.ReminderEnabled, wrap: true) };
	private readonly CheckBox _here = new() { Content = Widgets.Text(Strings.ReminderHere, wrap: true) };
	private readonly WrapPanel _days = new();
	private readonly Button _save;

	public RemindersCard(RemindersViewModel model)
	{
		_model = model;
		Watch(model);

		_enabled.IsCheckedChanged += (_, _) => model.Enabled = _enabled.IsChecked == true;
		_here.IsCheckedChanged += (_, _) => model.Here = _here.IsChecked == true;
		_here.IsVisible = model.CanRemindHere;
		var time = Widgets.Input(model, nameof(RemindersViewModel.Time), "19:00", 5);
		_save = Widgets.Tip(Widgets.Button(Strings.Save, () => _ = model.SaveAsync(), ButtonKind.Primary), Strings.ReminderSaveHint);

		Content = PageCards.Card(Strings.RemindersHeading,
			Widgets.Muted(Strings.RemindersDescription, wrap: true),
			_enabled,
			Widgets.Field(Strings.ReminderTime, Widgets.Tip(time, Strings.ReminderTimeHint)),
			_days,
			_here,
			PageCards.Right(_save));
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_ = _model.LoadAsync();
	}

	protected override void Render(string? property)
	{
		IsEnabled = _model.Loaded;
		_enabled.IsChecked = _model.Enabled;
		_here.IsChecked = _model.Here;

		if (property is not (null or nameof(RemindersViewModel.Days)))
			return;

		_days.Children.Clear();
		var names = CultureInfo.CurrentUICulture.DateTimeFormat;
		var first = (int)names.FirstDayOfWeek;
		foreach (var day in Enumerable.Range(0, 7).Select(offset => (DayOfWeek)((first + offset) % 7)))
		{
			var box = new CheckBox { Content = Widgets.Text(names.GetAbbreviatedDayName(day)), IsChecked = _model.Days[(int)day], MinWidth = 76 };
			box.IsCheckedChanged += (_, _) => _model.Days[(int)day] = box.IsChecked == true;
			_days.Children.Add(box);
		}
	}
}
