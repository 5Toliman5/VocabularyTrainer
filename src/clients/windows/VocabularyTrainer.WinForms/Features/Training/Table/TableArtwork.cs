using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	internal static class TableArtwork
	{
		public static Bitmap Create(Size size, float scale)
		{
			var bitmap = new Bitmap(size.Width, size.Height);
			using var graphics = Graphics.FromImage(bitmap);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			using var baseBrush = new LinearGradientBrush(new Rectangle(Point.Empty, size),
				UiTheme.Palette.TableTop, UiTheme.Palette.TableBottom, 85f);
			graphics.FillRectangle(baseBrush, new Rectangle(Point.Empty, size));

			switch (UiTheme.Palette.Table)
			{
				case TableMaterial.Wood:
					DrawWood(graphics, size, scale);
					break;
				case TableMaterial.Velvet:
					ApplyVelvet(bitmap, scale);
					break;
				case TableMaterial.Marble:
					ApplyMarble(bitmap, scale);
					break;
			}

			return bitmap;
		}

		private static void DrawWood(Graphics graphics, Size size, float scale)
		{
			var random = new Random(742);
			var step = Math.Max(2, 3 * scale);
			for (var y = -step; y < size.Height + step; y += step)
			{
				var offset = random.NextSingle() * 5 * scale;
				var amplitude = (random.NextSingle() - 0.5f) * 7 * scale;
				var alpha = random.Next(5, 23);
				using var pen = new Pen(Color.FromArgb(alpha, random.Next(2) == 0 ? Color.Black : UiTheme.Palette.TableGrain), Math.Max(0.65f, scale * 0.65f));
				graphics.DrawBezier(pen, new PointF(-10, y + offset),
					new PointF(size.Width * 0.30f, y + amplitude),
					new PointF(size.Width * 0.70f, y - amplitude),
					new PointF(size.Width + 10, y + offset));
			}

			using var seam = new Pen(Color.FromArgb(45, Color.Black), scale);
			using var highlight = new Pen(Color.FromArgb(18, UiTheme.Palette.TableGrain), scale);
			for (var y = 62 * scale; y < size.Height; y += 86 * scale)
			{
				graphics.DrawLine(seam, 0, y, size.Width, y);
				graphics.DrawLine(highlight, 0, y + scale, size.Width, y + scale);
			}
		}

		// Velvet reads as cloth through its light: broad patches where the nap lies differently, and a fine pile on top.
		private static void ApplyVelvet(Bitmap bitmap, float scale) => ApplyLight(bitmap, (x, y) =>
		{
			var logicalX = x / scale;
			var logicalY = y / scale;
			var u = 2f * x / bitmap.Width - 1;
			var v = 2f * y / bitmap.Height - 1;
			var nap = Noise(logicalX / 170, logicalY / 110, 1) * 0.30f
				+ Noise(logicalX / 48, logicalY / 34, 2) * 0.12f;
			var pile = Noise(logicalX / 1.4f, logicalY / 2.2f, 3) * 0.16f
				+ Noise(logicalX / 4, logicalY / 6, 4) * 0.07f;
			var vignette = 0.16f * (u * u + v * v);
			return 1 + nap + pile - vignette;
		});

		// Marble veins run diagonally along the zero lines of noise whose coordinates are bent by more noise.
		private static void ApplyMarble(Bitmap bitmap, float scale) => ApplyLight(bitmap, (x, y) =>
		{
			var along = (x * 0.87f + y * 0.50f) / scale;
			var across = (y * 0.87f - x * 0.50f) / scale;
			var bendX = Noise(along / 90, across / 90, 5) * 75 + Noise(along / 24, across / 24, 6) * 20;
			var bendY = Noise(along / 90, across / 90, 7) * 75 + Noise(along / 24, across / 24, 8) * 20;

			var strength = Math.Clamp(0.65f + Noise(along / 160, across / 160, 9) * 1.6f, 0, 1);
			var vein = Vein(Noise((along + bendX) / 520, (across + bendY) / 100, 10), 11) * strength;
			var hairline = Vein(Noise((along + bendY) / 150, (across + bendX) / 55, 11), 18) * (1 - strength * 0.5f);
			var cloud = Noise((along + bendX) / 200, (across + bendY) / 120, 12);

			return 1 - vein * 0.27f - hairline * 0.10f + cloud * 0.07f;
		});

		// 1 on the zero line of the noise, fading out quickly on both sides.
		private static float Vein(float noise, float sharpness)
		{
			var closeness = Math.Max(0, 1 - Math.Abs(noise) * sharpness);
			return closeness * closeness;
		}

		// Multiplies every pixel by the brightness the material has at that point.
		private static void ApplyLight(Bitmap bitmap, Func<int, int, float> brightness)
		{
			var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
			try
			{
				var row = new int[bitmap.Width];
				for (var y = 0; y < bitmap.Height; y++)
				{
					var address = data.Scan0 + y * data.Stride;
					Marshal.Copy(address, row, 0, row.Length);
					for (var x = 0; x < row.Length; x++)
					{
						row[x] = Light(row[x], brightness(x, y));
					}

					Marshal.Copy(row, 0, address, row.Length);
				}
			}
			finally
			{
				bitmap.UnlockBits(data);
			}
		}

		private static int Light(int color, float factor)
		{
			var red = Math.Clamp((int)(((color >> 16) & 255) * factor), 0, 255);
			var green = Math.Clamp((int)(((color >> 8) & 255) * factor), 0, 255);
			var blue = Math.Clamp((int)((color & 255) * factor), 0, 255);
			return (color & unchecked((int)0xFF000000)) | red << 16 | green << 8 | blue;
		}

		// Smooth value noise in -0.5..0.5, stable across repaints and resizes.
		private static float Noise(float x, float y, int seed)
		{
			var left = (int)MathF.Floor(x);
			var top = (int)MathF.Floor(y);
			var horizontal = Easing.Smooth(x - left);
			var vertical = Easing.Smooth(y - top);
			var upper = float.Lerp(Lattice(left, top, seed), Lattice(left + 1, top, seed), horizontal);
			var lower = float.Lerp(Lattice(left, top + 1, seed), Lattice(left + 1, top + 1, seed), horizontal);
			return float.Lerp(upper, lower, vertical) - 0.5f;
		}

		private static float Lattice(int x, int y, int seed)
		{
			unchecked
			{
				var hash = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
				hash = (hash ^ (hash >> 13)) * 1274126177;
				return ((hash ^ (hash >> 16)) & 1023) / 1023f;
			}
		}
	}
}
