using System.ComponentModel;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	// Content of one tab of the main window.
	internal abstract class PageControl : UserControl
	{
		protected readonly IContainer components = new System.ComponentModel.Container();
		protected readonly ToolTip _toolTip;

		protected PageControl()
		{
			Dock = DockStyle.Fill;
			Margin = Padding.Empty;
			_toolTip = new ToolTip(components)
			{
				AutoPopDelay = 15000,
				InitialDelay = 500,
				ReshowDelay = 200,
				ShowAlways = true,
			};
			UiTheme.StyleToolTip(_toolTip);
		}

		public bool IsActive => Parent is TabPage page && page.Parent is TabControl tabs && tabs.SelectedTab == page;

		public virtual IReadOnlyList<Button> PrimaryButtons => [];
		public virtual IReadOnlyList<Button> DangerButtons => [];

		// Colours that differ from the window-wide styling.
		public virtual void ApplyStyles()
		{
		}

		public virtual void OnPageActivated()
		{
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) components.Dispose();
			base.Dispose(disposing);
		}

		protected TableLayoutPanel PageLayout(string pageTitle)
		{
			BackColor = UiTheme.Canvas;
			var layout = Stack(new RowStyle(SizeType.Absolute, 55), new RowStyle(SizeType.Percent, 100));
			layout.Padding = new Padding(28, 22, 28, 22);
			var title = new Label { Text = pageTitle, Font = UiTheme.Heading, ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft };
			Put(layout, title, 0, 0, new Padding(0, 0, 0, 9));
			Controls.Add(layout);
			return layout;
		}

		internal static TableLayoutPanel Grid(int columns, int rows)
		{
			return new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = columns,
				RowCount = rows,
				Margin = Padding.Empty,
				GrowStyle = TableLayoutPanelGrowStyle.FixedSize
			};
		}

		internal static TableLayoutPanel Stack(params RowStyle[] rows)
		{
			var layout = Grid(1, rows.Length);
			layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			foreach (var row in rows)
			{
				layout.RowStyles.Add(row);
			}

			return layout;
		}

		internal static void Put(TableLayoutPanel layout, Control control, int column, int row, Padding margin = default)
		{
			control.Dock = DockStyle.Fill;
			control.Margin = margin;
			layout.Controls.Add(control, column, row);
		}

		internal static void FieldLabel(Label label)
		{
			label.Font = UiTheme.Small;
			label.ForeColor = UiTheme.Muted;
			label.TextAlign = ContentAlignment.MiddleLeft;
			label.AutoSize = true;
		}

		internal static void PutField(TableLayoutPanel layout, Label label, Control input, int row)
		{
			FieldLabel(label);
			input.AccessibleName = label.Text;
			Put(layout, label, 0, row);
			Put(layout, input, 0, row + 1, new Padding(0, 4, 0, 8));
		}

		internal static void SetRowHeight(TableLayoutPanel panel, int index, float height)
		{
			if (Math.Abs(panel.RowStyles[index].Height - height) >= 1) panel.RowStyles[index].Height = height;
		}
	}
}
