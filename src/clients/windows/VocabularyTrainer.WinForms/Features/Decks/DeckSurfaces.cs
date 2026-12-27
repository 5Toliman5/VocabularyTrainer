using System.Drawing.Drawing2D;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Decks
{
	internal sealed class CardEditorSurface : Panel
	{
		private Bitmap _surface;

		public CardEditorSurface()
		{
			DoubleBuffered = true;
			BackColor = UiTheme.Canvas;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
		}

		public void ResetSurface()
		{
			_surface?.Dispose();
			_surface = null;
			Invalidate(true);
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			if (Width < 25 || Height < 29)
			{
				base.OnPaintBackground(e);
				return;
			}

			if (_surface is null || _surface.Size != ClientSize)
			{
				_surface?.Dispose();
				_surface = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
				using var graphics = Graphics.FromImage(_surface);
				graphics.Clear(BackColor);
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				var area = new RectangleF(8, 8, Width - 24, Height - 28);
				var shadow = area;
				shadow.Offset(7, 12);
				DeckArtwork.FillRounded(graphics, shadow, 14, Color.FromArgb(110, Color.Black));
				shadow.Offset(-4, -5);
				var scale = DeviceDpi / 96f;
				CardStyle.Draw(graphics, shadow, false, 14, scale);
				var rear = area;
				rear.Offset(-4, 4);
				CardStyle.Draw(graphics, rear, false, 14, scale);
				CardStyle.Draw(graphics, area, false, 13, scale);
			}

			e.Graphics.DrawImageUnscaled(_surface, 0, 0);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) _surface?.Dispose();
			base.Dispose(disposing);
		}
	}

	internal static class DeckIllustration
	{
		public static void Draw(Graphics graphics, RectangleF bounds, Color color, string name, int count)
		{
			if (bounds.Width < 30 || bounds.Height < 30) return;

			DeckVisuals.Stack(graphics, bounds, color, name, count);
		}
	}

	internal sealed class DeckPreview : Control
	{
		private int _count;
		private string _name = string.Empty;
		public Color DeckColor { get; private set; } = UiTheme.Primary;

		public DeckPreview() => DoubleBuffered = true;

		public void SetDeck(Color color, string name, int count)
		{
			var changed = DeckColor != color || _name != name || (_count == 0) != (count == 0);
			DeckColor = color;
			_name = name;
			_count = count;
			if (changed) Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (Width < 30 || Height < 30 || string.IsNullOrEmpty(_name)) return;

			DeckIllustration.Draw(e.Graphics, ClientRectangle, DeckColor, _name, _count);
		}
	}
}
