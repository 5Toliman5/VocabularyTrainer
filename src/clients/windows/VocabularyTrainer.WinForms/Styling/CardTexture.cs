using System.Buffers;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VocabularyTrainer.WinForms.Styling
{
	internal sealed class CardTexture(Bitmap image) : IDisposable
	{
		private int[] _pixels;
		public Bitmap Image { get; } = image;

		public Bitmap Project(RectangleF card, Rectangle bounds, float cosine, float sine)
		{
			// Perspective is transient: rasterize fewer pixels and let GDI+ scale the frame smoothly.
			const float frameScale = 0.75f;
			card = new RectangleF(
				(card.X - bounds.X) * frameScale,
				(card.Y - bounds.Y) * frameScale,
				card.Width * frameScale,
				card.Height * frameScale
			);
			bounds = new Rectangle(0, 0, Math.Max(1, (int)Math.Ceiling(bounds.Width * frameScale)), Math.Max(1, (int)Math.Ceiling(bounds.Height * frameScale)));
			_pixels ??= ReadPixels(Image);
			var projected = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb);
			var length = bounds.Width * bounds.Height;
			var buffer = ArrayPool<int>.Shared.Rent(length);
			Array.Clear(buffer, 0, length);

			try
			{
				Rasterize(buffer, bounds, card, cosine, sine);
				var data = projected.LockBits(new Rectangle(Point.Empty, projected.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
				try
				{
					for (var row = 0; row < bounds.Height; row++)
					{
						Marshal.Copy(buffer, row * bounds.Width, data.Scan0 + row * data.Stride, bounds.Width);
					}
				}
				finally
				{
					projected.UnlockBits(data);
				}

				return projected;
			}
			catch
			{
				projected.Dispose();
				throw;
			}
			finally
			{
				ArrayPool<int>.Shared.Return(buffer);
			}
		}

		private void Rasterize(int[] buffer, Rectangle bounds, RectangleF card, float cosine, float sine)
		{
			var centerX = card.X + card.Width / 2;
			var centerY = card.Y + card.Height / 2;
			var focal = card.Width * 1.8f;
			var width = Image.Width;
			var height = Image.Height;

			// Inverse projection gives every destination pixel its source coordinate, avoiding seams between warped strips.
			for (var column = 0; column < bounds.Width; column++)
			{
				var screenX = bounds.Left + column + 0.5f - centerX;
				var worldX = screenX * focal / (cosine * focal - screenX * sine);
				var u = worldX / card.Width + 0.5f;
				if (!(u >= 0 && u < 1)) continue;

				var sourceX = Math.Clamp(u * width - 0.5f, 0, width - 1);
				var left = (int)sourceX;
				var right = Math.Min(left + 1, width - 1);
				var horizontalWeight = (int)((sourceX - left) * 256);
				var perspective = 1 + sine * worldX / focal;
				var increment = perspective * height / card.Height;
				var sourceY = (bounds.Top + 0.5f - centerY) * increment + height / 2f - 0.5f;
				var light = (int)(256 * Math.Clamp(1 - (1 - cosine) * 0.30f + (u - 0.5f) * sine * 0.12f, 0.58f, 1));

				for (var row = 0; row < bounds.Height; row++, sourceY += increment)
				{
					if (sourceY < -0.5f || sourceY >= height - 0.5f) continue;

					var y = Math.Clamp(sourceY, 0, height - 1);
					var top = (int)y;
					var bottom = Math.Min(top + 1, height - 1);
					var verticalWeight = (int)((y - top) * 256);
					var first = Interpolate(_pixels[top * width + left], _pixels[top * width + right], horizontalWeight);
					var second = Interpolate(_pixels[bottom * width + left], _pixels[bottom * width + right], horizontalWeight);
					buffer[row * bounds.Width + column] = Shade(Interpolate(first, second, verticalWeight), light);
				}
			}
		}

		private static int Interpolate(int from, int to, int weight)
		{
			var red = Channel(from, to, 16, weight);
			var green = Channel(from, to, 8, weight);
			var blue = Channel(from, to, 0, weight);
			var alpha = Channel(from, to, 24, weight);
			return alpha << 24 | red << 16 | green << 8 | blue;
		}

		private static int Channel(int from, int to, int shift, int weight)
		{
			var a = (from >> shift) & 255;
			var b = (to >> shift) & 255;
			return (a * (256 - weight) + b * weight) >> 8;
		}

		private static int Shade(int color, int light)
		{
			var red = ((color >> 16) & 255) * light >> 8;
			var green = ((color >> 8) & 255) * light >> 8;
			var blue = (color & 255) * light >> 8;
			return (color & unchecked((int)0xFF000000)) | red << 16 | green << 8 | blue;
		}

		private static int[] ReadPixels(Bitmap bitmap)
		{
			var pixels = new int[bitmap.Width * bitmap.Height];
			var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
			try
			{
				for (var row = 0; row < bitmap.Height; row++)
				{
					Marshal.Copy(data.Scan0 + row * data.Stride, pixels, row * bitmap.Width, bitmap.Width);
				}
			}
			finally
			{
				bitmap.UnlockBits(data);
			}

			return pixels;
		}

		public void Dispose() => Image.Dispose();
	}
}
