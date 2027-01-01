using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	// Stateless drawing of the things lying on the training table, at the given DPI scale.
	internal sealed class TablePainter(float scale)
	{
		private float Pixels(float logical) => logical * scale;

		public void DrawScissors(Graphics graphics, RectangleF area, bool hover)
		{
			var center = new PointF(area.Left + area.Width / 2, area.Top + area.Height / 2);
			using var halo = new SolidBrush(hover
				? Color.FromArgb(95, 220, 102, 75)
				: Color.FromArgb(25, UiTheme.Palette.TableInk)
			);
			graphics.FillEllipse(halo, area.X + Pixels(10), area.Y, area.Width - Pixels(20), area.Height);

			var state = graphics.Save();
			graphics.TranslateTransform(center.X, center.Y);
			graphics.RotateTransform(-12);
			graphics.ScaleTransform(Pixels(1), Pixels(1));
			using var shadow = new Pen(Color.FromArgb(90, Color.Black), 7) { StartCap = LineCap.Round, EndCap = LineCap.Round };
			graphics.DrawLine(shadow, -9, -9, 28, 2);
			graphics.DrawLine(shadow, -9, 13, 28, 2);

			using var blade = new LinearGradientBrush(new RectangleF(-4, -26, 36, 52), Color.FromArgb(247, 248, 246), Color.FromArgb(91, 104, 115), 30);
			using var edge = new Pen(Color.FromArgb(90, 95, 99), 0.8f);
			PointF[] upperBlade = [new(-4, 0), new(3, -4), new(30, 0), new(22, 2), new(4, 4)];
			PointF[] lowerBlade = [new(-4, 0), new(3, 4), new(30, 0), new(22, -2), new(4, -4)];
			graphics.FillPolygon(blade, upperBlade);
			graphics.DrawPolygon(edge, upperBlade);
			graphics.FillPolygon(blade, lowerBlade);
			graphics.DrawPolygon(edge, lowerBlade);

			using var gripShadow = new Pen(Color.FromArgb(60, 26, 28), 6);
			using var grip = new Pen(Color.FromArgb(151, 54, 53), 4);
			graphics.DrawEllipse(gripShadow, -27, -20, 19, 15);
			graphics.DrawEllipse(gripShadow, -27, 5, 19, 15);
			graphics.DrawEllipse(grip, -27, -20, 19, 15);
			graphics.DrawEllipse(grip, -27, 5, 19, 15);
			using var shank = new Pen(Color.FromArgb(166, 172, 173), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
			graphics.DrawLine(shank, -9, -12, 1, 0);
			graphics.DrawLine(shank, -9, 12, 1, 0);
			using var pivot = new SolidBrush(Color.FromArgb(55, 62, 65));
			using var glint = new SolidBrush(Color.FromArgb(242, 241, 228));
			graphics.FillEllipse(pivot, -3, -3, 6, 6);
			graphics.FillEllipse(glint, -1, -1, 2, 2);
			graphics.Restore(state);
		}

		public void DrawStationLabel(Graphics graphics, RectangleF station, string name, string detail)
		{
			using var titleFont = new Font("Georgia", 10f, FontStyle.Bold, GraphicsUnit.Point);
			using var numberFont = new Font("Georgia", 12f, FontStyle.Regular, GraphicsUnit.Point);
			using var title = new SolidBrush(UiTheme.Palette.TableInk);
			using var number = new SolidBrush(UiTheme.Palette.TableDetail);
			using var format = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
			var label = new RectangleF(station.X, station.Bottom + Pixels(13), station.Width, Pixels(23));
			graphics.DrawString(name, titleFont, title, label, format);
			label.Y += Pixels(22);
			graphics.DrawString(detail, numberFont, number, label, format);
		}

		public void DrawRestingCard(Graphics graphics, RectangleF card, bool translationSide)
		{
			var shadow = card;
			shadow.Offset(Pixels(2), Pixels(8));
			DeckArtwork.FillRounded(graphics, shadow, Pixels(11), Color.FromArgb(76, Color.Black));
			shadow.Offset(-Pixels(1), -Pixels(5));
			DeckArtwork.FillRounded(graphics, shadow, Pixels(9), CardStyle.Palette.Edge);
			CardStyle.Draw(graphics, card, translationSide, Pixels(9), Pixels(1));
		}

		public static float FaceAngle(float turn)
		{
			return turn <= MathF.PI / 2
				? turn
				: turn - MathF.PI;
		}

		public void DrawProjected(Graphics graphics, RectangleF area, float angle, float tilt, CardTexture texture)
		{
			var state = graphics.Save();
			var center = new PointF(area.X + area.Width / 2, area.Y + area.Height / 2);
			graphics.TranslateTransform(center.X, center.Y);
			graphics.RotateTransform(tilt);
			graphics.TranslateTransform(-center.X, -center.Y);

			var cosine = Math.Max(0.012f, MathF.Cos(angle));
			var sine = MathF.Sin(angle);
			var corners = new PointF[] { Project(0, 0), Project(1, 0), Project(1, 1), Project(0, 1) };
			var shadow = corners.Select(point => new PointF(point.X + Pixels(3), point.Y + Pixels(7))).ToArray();
			using var shadowBrush = new SolidBrush(Color.FromArgb(85, Color.Black));
			graphics.FillPolygon(shadowBrush, shadow);

			DrawThickness(graphics, corners, sine);
			if (cosine > 0.025f)
			{
				var bounds = Rectangle.FromLTRB(
					(int)MathF.Floor(corners.Min(point => point.X)),
					(int)MathF.Floor(corners.Min(point => point.Y)),
					(int)MathF.Ceiling(corners.Max(point => point.X)),
					(int)MathF.Ceiling(corners.Max(point => point.Y))
				);
				using var projected = texture.Project(area, bounds, cosine, sine);
				graphics.DrawImage(projected, bounds);
			}

			graphics.Restore(state);

			PointF Project(float u, float v)
			{
				var x = (u - 0.5f) * area.Width;
				var y = (v - 0.5f) * area.Height;
				var focal = area.Width * 1.8f;
				var perspective = focal / (focal + sine * x);
				return new PointF(center.X + x * cosine * perspective, center.Y + y * perspective);
			}
		}

		private void DrawThickness(Graphics graphics, PointF[] corners, float sine)
		{
			var offset = -Pixels(3.2f) * sine;
			if (Math.Abs(offset) < 0.15f) return;

			var top = sine > 0
				? corners[0]
				: corners[1];
			var bottom = sine > 0
				? corners[3]
				: corners[2];
			using var edge = new SolidBrush(CardStyle.Palette.Edge);
			graphics.FillPolygon(edge, [top, new(top.X + offset, top.Y), new(bottom.X + offset, bottom.Y), bottom]);
		}

		public void DrawTear(Graphics graphics, RectangleF card, Bitmap texture, float progress)
		{
			var split = Easing.Smooth((progress - 0.10f) / 0.90f);
			var opacity = 1 - Easing.Smooth((progress - 0.66f) / 0.34f);
			var seam = TearSeam(card);

			DrawHalf(graphics, card, texture, seam, -1, split, opacity);
			DrawHalf(graphics, card, texture, seam, 1, split, opacity);
		}

		private PointF[] TearSeam(RectangleF card)
		{
			float[] offsets = [0, -3, 5, -4, 2, -6, 6, -2, 4, -5, 3, 0];
			var points = new PointF[offsets.Length];
			for (var index = 0; index < points.Length; index++)
			{
				points[index] = new PointF(card.X + card.Width / 2 + Pixels(offsets[index]), card.Top + card.Height * index / (points.Length - 1));
			}

			return points;
		}

		private void DrawHalf(Graphics graphics, RectangleF card, Bitmap texture, PointF[] seam, int direction, float split, float opacity)
		{
			var state = graphics.Save();
			var pivotOffset = direction < 0
				? 0.25f
				: 0.75f;
			var pivot = new PointF(card.X + card.Width * pivotOffset, card.Y + card.Height / 2);
			graphics.TranslateTransform(direction * Pixels(58) * split, Pixels(100) * split * split);
			graphics.TranslateTransform(pivot.X, pivot.Y);
			graphics.RotateTransform(direction * 19 * split);
			graphics.TranslateTransform(-pivot.X, -pivot.Y);

			var half = new List<PointF>(seam.Length + 2);
			half.AddRange(seam);
			var outer = direction < 0
				? card.Left
				: card.Right;
			half.Add(new PointF(outer, card.Bottom));
			half.Add(new PointF(outer, card.Top));
			using var clip = new GraphicsPath();
			clip.AddPolygon(half.ToArray());
			graphics.SetClip(clip, CombineMode.Intersect);

			using var attributes = new ImageAttributes();
			attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
			graphics.DrawImage(texture, Rectangle.Round(card), 0, 0, texture.Width, texture.Height, GraphicsUnit.Pixel, attributes);
			using var tornEdge = new Pen(Color.FromArgb((int)(215 * opacity), DeckArtwork.Blend(CardStyle.Palette.WordPaper, Color.White, 0.7f)), Pixels(1.7f));
			graphics.DrawLines(tornEdge, seam);
			graphics.Restore(state);
		}
	}
}
