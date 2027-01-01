using System.Runtime.InteropServices;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	internal sealed class TrainingTextBox : TextBox
	{
		private const int SetFormattingRectangle = 0xB3;
		private const int GetLineCount = 0xBA;
		private const int VerticalScrollBar = 1;
		private bool _formatting;

		public TrainingTextBox()
		{
			Multiline = true;
			ReadOnly = true;
			WordWrap = true;
			ScrollBars = ScrollBars.Vertical;
			TextAlign = HorizontalAlignment.Center;
			Font = UiTheme.CardText;
			BorderStyle = BorderStyle.None;
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			CenterText();
		}

		protected override void OnTextChanged(EventArgs e)
		{
			base.OnTextChanged(e);
			CenterText();
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			CenterText();
		}

		protected override void OnFontChanged(EventArgs e)
		{
			base.OnFontChanged(e);
			CenterText();
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			if (Visible) CenterText();
		}

		internal void CenterText()
		{
			if (!IsHandleCreated || _formatting || ClientSize.Height == 0) return;

			_formatting = true;
			try
			{
				// Reset the native multiline edit rectangle before measuring wrapped lines.
				ShowScrollBar(Handle, VerticalScrollBar, false);
				var area = new NativeRect { Right = ClientSize.Width, Bottom = ClientSize.Height };
				SendMessage(Handle, SetFormattingRectangle, IntPtr.Zero, ref area);

				using var graphics = CreateGraphics();
				var lineHeight = (int)Math.Ceiling(Font.GetHeight(graphics));
				var lines = SendMessage(Handle, GetLineCount, IntPtr.Zero, IntPtr.Zero).ToInt32();
				var textHeight = lineHeight * lines;

				if (textHeight <= ClientSize.Height)
				{
					area.Top = (ClientSize.Height - textHeight) / 2;
				}
				else
				{
					ShowScrollBar(Handle, VerticalScrollBar, true);
					area.Right = ClientSize.Width;
					area.Bottom = ClientSize.Height;
				}

				SendMessage(Handle, SetFormattingRectangle, IntPtr.Zero, ref area);
			}
			finally
			{
				_formatting = false;
			}
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct NativeRect
		{
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}

		[DllImport("user32.dll", EntryPoint = "SendMessageW")]
		private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll", EntryPoint = "SendMessageW")]
		private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, ref NativeRect rect);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool ShowScrollBar(IntPtr handle, int bar, [MarshalAs(UnmanagedType.Bool)] bool show);
	}
}
