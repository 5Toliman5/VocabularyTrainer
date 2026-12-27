using System.Drawing.Drawing2D;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	internal sealed class DeckInputFrame : Panel
	{
		private readonly TextBox _input;


		public DeckInputFrame(TextBox input)
		{
			_input = input;
			DoubleBuffered = true;
			BackColor = Color.Transparent;
			Controls.Add(input);
			input.BorderStyle = BorderStyle.None;
			input.GotFocus += OnFocusChanged;
			input.LostFocus += OnFocusChanged;
			Click += (_, _) => input.Focus();
		}

		private void OnFocusChanged(object sender, EventArgs args) => Invalidate();

		protected override void OnLayout(LayoutEventArgs e)
		{
			base.OnLayout(e);
			if (_input is null) return;

			_input.BorderStyle = BorderStyle.None;
			_input.BackColor = CardStyle.Palette.Field;
			var inset = 9 * DeviceDpi / 96;
			_input.SetBounds(inset, Math.Max(0, (Height - _input.PreferredHeight) / 2), Math.Max(1, Width - inset * 2), _input.PreferredHeight);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if (Width < 3 || Height < 3) return;

			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			var area = Rectangle.Inflate(ClientRectangle, -1, -1);
			using var path = DeckVisuals.Rounded(area, 8 * DeviceDpi / 96f);
			using var fill = new SolidBrush(CardStyle.Palette.Field);
			using var outline = new Pen(_input.Focused ? UiTheme.Accent : CardStyle.Palette.FieldBorder, 1.2f);
			e.Graphics.FillPath(fill, path);
			e.Graphics.DrawPath(outline, path);
		}
	}
}
