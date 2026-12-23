using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VocabularyTrainer.WinApp.View
{
	internal static class DeckVisuals
	{
		public static readonly Font IconFont = new("Segoe MDL2 Assets", 15);
		public static readonly Color EditorPaper = Color.FromArgb(50, 56, 68);
		private static readonly Bitmap PaperTexture = Load("paper");
		private static readonly Bitmap DeckSprite = Load("deck");
		private static readonly Bitmap PenSprite = Load("pen");
		private static readonly Rectangle DeckBounds = AlphaBounds(DeckSprite);
		private static readonly Rectangle PenBounds = AlphaBounds(PenSprite);
		private static readonly Bitmap AnimationPen = ScalePen();
		private static readonly Dictionary<(Font Font, float Factor), Font> ScaledFonts = new();
		private static readonly Dictionary<(Size Size, Color Color, string Name, bool Empty), Bitmap> StackCache = new();

		public static float LayoutFactor(int width, int baseline, int dpi)
		{
			var ratio = width * 96f / Math.Max(1, dpi) / baseline;
			return Math.Clamp(MathF.Floor(ratio * 10) / 10, 1f, 1.65f);
		}

		public static Font ScaledFont(Font font, float factor)
		{
			if (factor <= 1) return font;
			var key = (font, factor);
			if (!ScaledFonts.TryGetValue(key, out var scaled))
			{
				scaled = new Font(font.FontFamily, font.Size * factor, font.Style, font.Unit);
				ScaledFonts.Add(key, scaled);
			}

			return scaled;
		}

		private static Bitmap Load(string name)
		{
			using var stream = typeof(DeckVisuals).Assembly.GetManifestResourceStream($"VocabularyTrainer.WinApp.Assets.Decks.{name}.png");
			using var bitmap = new Bitmap(stream!);
			return new Bitmap(bitmap);
		}

		private static Rectangle AlphaBounds(Bitmap bitmap)
		{
			var left = bitmap.Width;
			var right = 0;
			var top = bitmap.Height;
			var bottom = 0;
			var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			try
			{
				var row = new byte[bitmap.Width * 4];
				for (var y = 0; y < bitmap.Height; y++)
				{
					Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
					for (var x = 0; x < bitmap.Width; x++)
					{
						if (row[x * 4 + 3] < 24) continue;
						left = Math.Min(left, x);
						right = Math.Max(right, x);
						top = Math.Min(top, y);
						bottom = Math.Max(bottom, y);
					}
				}
			}
			finally
			{
				bitmap.UnlockBits(data);
			}

			return right > left && bottom > top
				? Rectangle.FromLTRB(left, top, right + 1, bottom + 1)
				: new Rectangle(Point.Empty, bitmap.Size);
		}

		private static Bitmap ScalePen()
		{
			const int height = 300;
			var width = Math.Max(1, height * PenBounds.Width / PenBounds.Height);
			var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
			using var graphics = Graphics.FromImage(bitmap);
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.DrawImage(PenSprite, new Rectangle(0, 0, width, height), PenBounds, GraphicsUnit.Pixel);
			return bitmap;
		}

		public static RectangleF StackBounds(RectangleF bounds)
		{
			var ratio = DeckBounds.Width / (float)DeckBounds.Height;
			var width = Math.Min(bounds.Width * .95f, bounds.Height * .92f * ratio);
			var height = width / ratio;
			return new RectangleF(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
		}

		public static void Stack(Graphics graphics, RectangleF bounds, Color color, string name, int count)
		{
			var size = Rectangle.Round(bounds).Size;
			if (size.Width < 30 || size.Height < 30) return;

			var key = (size, color, name, count == 0);
			if (!StackCache.TryGetValue(key, out var bitmap))
			{
				if (StackCache.Count >= 64)
				{
					var oldest = StackCache.First();
					StackCache.Remove(oldest.Key);
					oldest.Value.Dispose();
				}

				bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
				using var target = Graphics.FromImage(bitmap);
				target.SmoothingMode = SmoothingMode.AntiAlias;
				RenderStack(target, new Rectangle(Point.Empty, size), color, name, count);
				StackCache.Add(key, bitmap);
			}

			graphics.DrawImageUnscaled(bitmap, (int)bounds.X, (int)bounds.Y);
		}

		private static void RenderStack(Graphics graphics, RectangleF bounds, Color color, string name, int count)
		{
			var area = StackBounds(bounds);
			if (area.Width < 12 || area.Height < 12) return;

			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			using var tint = new ImageAttributes();
			var red = Math.Clamp(color.R / 58f, .65f, 1.65f);
			var green = Math.Clamp(color.G / 83f, .65f, 1.6f);
			var blue = Math.Clamp(color.B / 145f, .55f, 1.3f);
			tint.SetColorMatrix(new ColorMatrix([[red, 0, 0, 0, 0], [0, green, 0, 0, 0], [0, 0, blue, 0, 0], [0, 0, 0, 1, 0], [0, 0, 0, 0, 1]]));
			if (count > 0)
			{
				graphics.DrawImage(DeckSprite, Rectangle.Round(area), DeckBounds.X, DeckBounds.Y, DeckBounds.Width, DeckBounds.Height, GraphicsUnit.Pixel, tint);
			}
			else
			{
				Paper(graphics, RectangleF.Inflate(area, -area.Width * .08f, -area.Height * .14f), color, 9);
			}

			var state = graphics.Save();
			graphics.TranslateTransform(area.X + area.Width * .53f, area.Y + area.Height * .43f);
			graphics.RotateTransform(-8);
			using var font = new Font("Segoe UI Semibold", Math.Clamp(area.Width / 11, 11, 42), GraphicsUnit.Pixel);
			using var ink = new SolidBrush(Color.FromArgb(224, 230, 239));
			using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
			graphics.DrawString(name, font, ink, new RectangleF(-area.Width * .35f, -area.Height * .18f, area.Width * .70f, area.Height * .36f), format);
			graphics.Restore(state);
		}

		public static GraphicsPath Rounded(RectangleF rectangle, float radius)
		{
			var path = new GraphicsPath();
			var size = Math.Min(radius * 2, Math.Min(rectangle.Width, rectangle.Height));
			if (size <= 0) return path;

			path.AddArc(rectangle.Left, rectangle.Top, size, size, 180, 90);
			path.AddArc(rectangle.Right - size, rectangle.Top, size, size, 270, 90);
			path.AddArc(rectangle.Right - size, rectangle.Bottom - size, size, size, 0, 90);
			path.AddArc(rectangle.Left, rectangle.Bottom - size, size, size, 90, 90);
			path.CloseFigure();
			return path;
		}

		public static void Paper(Graphics graphics, RectangleF area, Color color, float radius)
		{
			if (area.Width < 2 || area.Height < 2) return;

			using var path = Rounded(area, radius);
			var state = graphics.Save();
			graphics.SetClip(path, CombineMode.Intersect);
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.DrawImage(PaperTexture, area);
			using (var light = new SolidBrush(Color.FromArgb(20, Color.White))) graphics.FillPath(light, path);
			if (color != EditorPaper)
			{
				using var tint = new SolidBrush(Color.FromArgb(95, color));
				graphics.FillPath(tint, path);
			}

			graphics.Restore(state);
			using var rim = new Pen(Color.FromArgb(155, DeckArtwork.Blend(color, Color.White, .32f)), 1.2f);
			graphics.DrawPath(rim, path);
		}

		public static string AlgorithmName(string code) => code == "Sm2" ? "Spaced repetition" : code == "WeightBased" ? "Weighted practice" : code;

		public static void Pen(Graphics graphics, PointF tip, float size)
		{
			var state = graphics.Save();
			graphics.TranslateTransform(tip.X, tip.Y);
			graphics.RotateTransform(35);
			var width = size * PenBounds.Width / PenBounds.Height;
			graphics.InterpolationMode = InterpolationMode.Bilinear;
			graphics.DrawImage(AnimationPen, new RectangleF(-width / 2, -size, width, size));
			graphics.Restore(state);
		}
	}

	internal sealed class CardSavedAnimation : Control
	{
		private readonly string _word;
		private readonly Bitmap _backdrop;
		private readonly Bitmap _editor;
		private readonly Bitmap _blankCard;
		private readonly Bitmap _writtenCard;
		private readonly RectangleF _source;
		private readonly RectangleF _destination;
		private readonly RectangleF _wordBounds;
		private readonly Font _wordFont;
		private readonly System.Windows.Forms.Timer _timer = new() { Interval = 8 };
		private readonly System.Diagnostics.Stopwatch _clock = new();
		private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
		private Action _completed;
		private const int Duration = 2450;

		[DllImport("user32.dll", SetLastError = true)]
		private static extern bool SystemParametersInfo(uint action, uint parameter, out bool value, uint flags);

		public static bool AnimationsEnabled => !SystemParametersInfo(0x1042, 0, out var enabled, 0) || enabled;

		public CardSavedAnimation(string word, Bitmap backdrop, Bitmap editor, Rectangle source, Rectangle destination)
		{
			_word = word;
			_backdrop = backdrop;
			_editor = editor;
			_source = source;
			_destination = destination;
			DoubleBuffered = true;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
			_timer.Tick += OnTick;
			_blankCard = new Bitmap(editor.Width, editor.Height);
			var face = new RectangleF(8, 8, editor.Width - 24, editor.Height - 28);
			using (var paper = Graphics.FromImage(_blankCard))
			{
				paper.SmoothingMode = SmoothingMode.AntiAlias;
				CardStyle.Draw(paper, face, false, 13, paper.DpiX / 96f);
				(_wordFont, _wordBounds) = CenterWord(paper, word, face);
			}

			_writtenCard = (Bitmap)_blankCard.Clone();
			using var handwriting = Graphics.FromImage(_writtenCard);
			DrawLine(handwriting, _word, _wordBounds, _wordFont, CardStyle.Palette.WordInk, 1);
		}

		// Shrinks a long word until it fits, then centres its box on the card face.
		private static (Font Font, RectangleF Bounds) CenterWord(Graphics graphics, string word, RectangleF face)
		{
			var maxWidth = face.Width * .84f;
			var size = Math.Clamp(face.Height * .18f, 14, 48);
			var font = new Font("Segoe Print", size, GraphicsUnit.Pixel);
			var measured = graphics.MeasureString(word, font);
			if (measured.Width > maxWidth)
			{
				font.Dispose();
				font = new Font("Segoe Print", Math.Max(12, size * maxWidth / measured.Width), GraphicsUnit.Pixel);
				measured = graphics.MeasureString(word, font);
			}

			var width = Math.Min(maxWidth, measured.Width + 2);
			var bounds = new RectangleF(face.X + (face.Width - width) / 2, face.Y + (face.Height - measured.Height) / 2, width, measured.Height);
			return (font, bounds);
		}

		public Task StartAsync(Action completed)
		{
			_completed = completed;
			_clock.Start();
			_timer.Start();
			return _completion.Task;
		}

		private void OnTick(object sender, EventArgs args)
		{
			if (_clock.ElapsedMilliseconds >= Duration || !Visible)
			{
				_timer.Stop();
				_completed?.Invoke();
				return;
			}

			Invalidate();
		}

		private static float Ease(float value)
		{
			var t = Math.Clamp(value, 0, 1);
			return t * t * (3 - 2 * t);
		}

		private static RectangleF Travel(RectangleF from, RectangleF to, float progress, float arc)
		{
			var t = Ease(progress);
			return new RectangleF(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t - MathF.Sin(t * MathF.PI) * arc, from.Width + (to.Width - from.Width) * t, from.Height + (to.Height - from.Height) * t);
		}

		protected override void OnPaint(PaintEventArgs e) => DrawFrame(e.Graphics, (float)_clock.ElapsedMilliseconds / Duration);

		internal void DrawFrame(Graphics graphics, float progress)
		{
			progress = Math.Clamp(progress, 0, 1);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.InterpolationMode = InterpolationMode.Bilinear;
			graphics.DrawImageUnscaled(_backdrop, 0, 0);
			using var canvas = new SolidBrush(UiTheme.Canvas);
			graphics.FillRectangle(canvas, _source);
			if (progress < .54f)
			{
				DrawWriting(graphics, progress / .54f);
				return;
			}

			if (progress < .78f)
			{
				var t = (progress - .54f) / .24f;
				var stack = DeckVisuals.StackBounds(_destination);
				var width = stack.Width * .74f;
				var height = width * _source.Height / _source.Width;
				var target = new RectangleF(stack.X + (stack.Width - width) / 2, stack.Y + (stack.Height - height) * .28f, width, height);
				var position = Travel(_source, target, t, _source.Height * .13f);
				var opacity = 1 - Ease((t - .72f) / .28f);
				DrawFlyingEditor(graphics, _writtenCard, position, opacity);
				return;
			}

			var arrival = (progress - .78f) / .22f;
			var fresh = new RectangleF(_source.X, Math.Min(Height + 8, _source.Bottom + 28), _source.Width, _source.Height);
			var arriving = Travel(fresh, _source, arrival, 0);
			var opacityIn = Ease(arrival / .22f);
			var editorIn = Ease((arrival - .58f) / .42f);
			DrawFlyingEditor(graphics, _blankCard, arriving, opacityIn);
			if (editorIn > 0) DrawFlyingEditor(graphics, _editor, arriving, editorIn);
			if (arrival >= .999f) graphics.DrawImageUnscaled(_editor, (int)_source.X, (int)_source.Y);
		}

		private void DrawFlyingEditor(Graphics graphics, Bitmap image, RectangleF position, float opacity)
		{
			var state = graphics.Save();
			var scale = position.Width / _source.Width;
			var face = new RectangleF(position.X + 4 * scale, position.Y + 4 * scale, position.Width - 9 * scale, position.Height - 10 * scale);
			using var path = DeckVisuals.Rounded(face, 12 * scale);
			graphics.SetClip(path, CombineMode.Intersect);
			using var alpha = new ImageAttributes();
			alpha.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(opacity, 0, 1) });
			graphics.DrawImage(image, Rectangle.Round(position), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, alpha);
			graphics.Restore(state);
		}

		private void DrawWriting(Graphics graphics, float progress)
		{
			graphics.DrawImageUnscaled(_blankCard, (int)_source.X, (int)_source.Y);
			var editorFade = 1 - Ease(progress / .10f);
			if (editorFade > 0) DrawFlyingEditor(graphics, _editor, _source, editorFade);
			var state = graphics.Save();
			graphics.TranslateTransform(_source.X, _source.Y);
			var writing = Math.Clamp((progress - .12f) / .76f, 0, 1);
			var tip = DrawLine(graphics, _word, _wordBounds, _wordFont, CardStyle.Palette.WordInk, writing);
			var lift = (1 - Ease(progress / .10f)) * 55 + Ease((progress - .94f) / .06f) * 55;
			DeckVisuals.Pen(graphics, new PointF(tip.X, tip.Y - lift), Math.Min(130, _source.Width * .36f));
			graphics.Restore(state);
		}

		private static PointF DrawLine(Graphics graphics, string text, RectangleF bounds, Font font, Color color, float progress)
		{
			using var ink = new SolidBrush(color);
			using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center };
			var width = Math.Min(graphics.MeasureString(text, font).Width, bounds.Width) * progress;
			var state = graphics.Save();
			if (width > 0)
			{
				graphics.SetClip(new RectangleF(bounds.X, bounds.Y, width, bounds.Height), CombineMode.Intersect);
				graphics.DrawString(text, font, ink, bounds, format);
			}

			graphics.Restore(state);
			return new PointF(bounds.X + width, bounds.Y + bounds.Height * .76f);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_timer.Dispose();
				_backdrop.Dispose();
				_editor.Dispose();
				_blankCard.Dispose();
				_writtenCard.Dispose();
				_wordFont?.Dispose();
				_completion.TrySetResult();
			}

			base.Dispose(disposing);
		}
	}
}
