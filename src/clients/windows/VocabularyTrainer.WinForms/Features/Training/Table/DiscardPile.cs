using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	// The cards already reviewed; only the top few are drawn.
	internal sealed class DiscardPile : IDisposable
	{
		private const int VisibleCards = 9;
		private readonly List<Color> _colors = [];
		private Bitmap _cachedPile;
		private RectangleF _cachedDiscard;
		private float _cachedScale;
		private Point _cachedLocation;

		public int Count => _colors.Count;

		public void Add(Color color)
		{
			ClearCache();
			_colors.Add(color);
		}

		public void RemoveLast()
		{
			if (Count == 0) return;

			ClearCache();
			_colors.RemoveAt(_colors.Count - 1);
		}

		public void Clear()
		{
			ClearCache();
			_colors.Clear();
		}

		public static RectangleF CardArea(RectangleF area, int index, float scale)
		{
			float Pixels(float logical) => logical * scale;

			area.Offset(Pixels((index % 3 - 1) * 5), Pixels((index % 4 - 1) * 3));
			return area;
		}

		public static float Angle(int index) => (index % 5 - 2) * 7;

		public void Draw(Graphics graphics, RectangleF discard, RectangleF deck, float scale, float? recycleProgress)
		{
			if (_colors.Count == 0) return;

			if (recycleProgress is null)
			{
				DrawCached(graphics, discard, deck, scale);
				return;
			}

			DrawCards(graphics, discard, deck, scale, recycleProgress);
		}

		private void DrawCached(Graphics graphics, RectangleF discard, RectangleF deck, float scale)
		{
			if (_cachedPile is null || _cachedDiscard != discard || _cachedScale != scale)
			{
				ClearCache();
				var margin = (discard.Width + discard.Height) * 0.3f + 12 * scale;
				var bounds = Rectangle.Ceiling(RectangleF.Inflate(discard, margin, margin));
				_cachedPile = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb);
				_cachedDiscard = discard;
				_cachedScale = scale;
				_cachedLocation = bounds.Location;
				using var target = Graphics.FromImage(_cachedPile);
				target.SmoothingMode = SmoothingMode.AntiAlias;
				target.InterpolationMode = InterpolationMode.HighQualityBicubic;
				target.TranslateTransform(-bounds.X, -bounds.Y);
				DrawCards(target, discard, deck, scale, null);
			}

			graphics.DrawImageUnscaled(_cachedPile, _cachedLocation);
		}

		private void DrawCards(Graphics graphics, RectangleF discard, RectangleF deck, float scale, float? recycleProgress)
		{
			float Pixels(float logical) => logical * scale;

			var firstVisible = Math.Max(0, _colors.Count - VisibleCards);
			for (var index = firstVisible; index < _colors.Count; index++)
			{
				var area = CardArea(discard, index, scale);
				var angle = Angle(index);
				if (recycleProgress is { } recycled)
				{
					var progress = Easing.Smooth((recycled - (index - firstVisible) * 0.035f) / 0.72f);
					area.X += (deck.X - area.X) * progress;
					area.Y += (deck.Y - area.Y) * progress - Pixels(35) * MathF.Sin(MathF.PI * progress);
					area.Width += (deck.Width - area.Width) * progress;
					area.Height += (deck.Height - area.Height) * progress;
					angle *= 1 - progress;
				}

				var state = graphics.Save();
				graphics.TranslateTransform(area.X + area.Width / 2, area.Y + area.Height / 2);
				graphics.RotateTransform(angle);
				graphics.TranslateTransform(-area.X - area.Width / 2, -area.Y - area.Height / 2);
				var shadow = area;
				shadow.Offset(Pixels(2), Pixels(4));
				DeckArtwork.FillRounded(graphics, shadow, Pixels(7), Color.FromArgb(70, Color.Black));
				DeckArtwork.DrawBack(graphics, area, _colors[index], Pixels(1));
				graphics.Restore(state);
			}
		}

		private void ClearCache()
		{
			_cachedPile?.Dispose();
			_cachedPile = null;
		}

		public void Dispose() => ClearCache();
	}
}
