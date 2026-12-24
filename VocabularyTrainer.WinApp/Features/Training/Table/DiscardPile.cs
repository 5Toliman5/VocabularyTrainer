using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Training.Table
{
	// The cards already reviewed; only the top few are drawn.
	internal sealed class DiscardPile
	{
		private const int VisibleCards = 9;
		private readonly List<Color> _colors = [];

		public int Count { get; private set; }

		public void Add(Color color)
		{
			Count++;
			_colors.Add(color);
			if (_colors.Count > VisibleCards) _colors.RemoveAt(0);
		}

		public void RemoveLast()
		{
			if (Count == 0) return;

			Count--;
			if (_colors.Count > 0) _colors.RemoveAt(_colors.Count - 1);
		}

		public void Clear()
		{
			Count = 0;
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
			float Pixels(float logical) => logical * scale;

			for (var index = 0; index < _colors.Count; index++)
			{
				var pileIndex = Count - _colors.Count + index;
				var area = CardArea(discard, pileIndex, scale);
				var angle = Angle(pileIndex);
				if (recycleProgress is { } recycled)
				{
					var progress = Easing.Smooth((recycled - index * 0.035f) / 0.72f);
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
	}
}
