using System.Drawing.Drawing2D;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	internal sealed class DragCardWindow : Form
	{
		private readonly Bitmap _image;

		public DragCardWindow(Bitmap image)
		{
			_image = new Bitmap(image);
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			ClientSize = image.Size;
			DoubleBuffered = true;
		}

		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				var parameters = base.CreateParams;
				parameters.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020;
				return parameters;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			e.Graphics.DrawImageUnscaled(_image, 0, 0);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) _image.Dispose();
			base.Dispose(disposing);
		}
	}
}
