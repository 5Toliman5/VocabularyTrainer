using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using VocabularyTrainer.WinApp.Infrastructure;

namespace VocabularyTrainer.WinApp.View
{
	internal sealed class FlashcardDeck : Panel
	{
		private enum Side { Empty, Word, Translation, Message }
		private enum Motion { None, Draw, Flip, Tear, Discard, Recycle }

		private readonly TrainingTextBox _word;
		private readonly TrainingTextBox _translation;
		private readonly Panel _face;
		private readonly System.Windows.Forms.Timer _timer = new() { Interval = 8 };
		private readonly Stopwatch _clock = new();
		private readonly Dictionary<Side, CardTexture> _textures = [];

		private Side _side;
		private Side _previousSide;
		private Motion _motion;
		private Color _deckColor = UiTheme.Primary;
		private Color _cardColor = UiTheme.Primary;
		private bool _mixedDeck = true;
		private bool _canChooseDeck = true;
		private TaskCompletionSource _transitionCompletion;
		private string _deckName = Constants.AllDecks;
		private int _remaining;
		private int _discardCount;
		private readonly List<Color> _discardColors = [];
		private Bitmap _tableTexture;
		private Point _dragStart;
		private Point _dragPoint;
		private bool _dragPending;
		private bool _dragging;
		private bool _suppressClick;
		private long _lastCardClickTime;
		private Point _lastCardClickPoint;
		private DragCardWindow _dragWindow;

		public event EventHandler AnimationStateChanged;
		public event EventHandler DeckClicked;
		public event EventHandler DiscardDropped;
		public event EventHandler DeleteDropped;
		public event MouseEventHandler CardMouseClick;
		public event MouseEventHandler CardMouseDoubleClick;
		public bool IsAnimating => _motion != Motion.None;
		public bool ShowingTranslation => _side == Side.Translation;
		public bool HasDiscard => _discardCount > 0;

		public FlashcardDeck(TrainingTextBox word, TrainingTextBox translation)
		{
			_word = word;
			_translation = translation;
			DoubleBuffered = true;
			ResizeRedraw = true;
			BackColor = UiTheme.Canvas;
			Name = nameof(FlashcardDeck);
			SetStyle(ControlStyles.Selectable, true);
			TabStop = true;
			AccessibleName = Constants.ChooseDeck;

			_word.Dock = _translation.Dock = DockStyle.None;
			_word.Cursor = _translation.Cursor = Cursors.IBeam;
			_word.TextChanged += OnCardTextChanged;
			_translation.TextChanged += OnCardTextChanged;
			_face = new Panel { Visible = false, Cursor = Cursors.Hand };
			ApplyTheme();
			_face.Controls.AddRange([_word, _translation]);
			foreach (Control control in new Control[] { _face, _word, _translation })
			{
				control.MouseDown += OnCardMouseDown;
				control.MouseMove += OnCardMouseMove;
				control.MouseUp += OnCardMouseUp;
				control.MouseClick += ForwardCardClick;
			}
			Controls.Add(_face);
			_timer.Tick += OnAnimationTick;
		}

		public void ApplyTheme()
		{
			var palette = CardStyle.Palette;
			_word.BackColor = palette.WordPaper;
			_word.ForeColor = palette.WordInk;
			_translation.BackColor = palette.TranslationPaper;
			_translation.ForeColor = palette.TranslationInk;
			_face.BackColor = PaperFor(_side);
			ClearTextures();
			Invalidate();
		}

		public void SetDeckAppearance(string name, Color color, bool mixed)
		{
			_deckName = name;
			_deckColor = color;
			_mixedDeck = mixed;
			SetRemaining(_remaining);
		}

		public void SetRemaining(int count)
		{
			_remaining = Math.Max(0, count);
			AccessibleDescription = $"{_deckName}, {_remaining} more cards in the current batch. Press Enter to choose a deck.";
			Invalidate();
		}

		public void ResetTable()
		{
			FinishAnimation();
			_discardCount = 0;
			_discardColors.Clear();
			SetRemaining(0);
		}

		public void SetDeckSelectionEnabled(bool enabled)
		{
			_canChooseDeck = enabled;
			if (!enabled) Cursor = Cursors.Default;
		}

		public void SetCardColor(Color color)
		{
			_cardColor = color;
			ClearTextures();
			Invalidate();
		}

		public void Clear() => Present(Side.Empty, Motion.None);
		public void ShowMessage()
		{
			SetCardColor(_deckColor);
			Present(Side.Message, Motion.None);
		}

		public void DrawWord(bool animate)
		{
			Present(Side.Word, animate
				? Motion.Draw
				: Motion.None
			);
		}

		public void Reveal(bool animate)
		{
			Present(Side.Translation, animate
				? Motion.Flip
				: Motion.None
			);
		}

		public void Flip()
		{
			if (IsAnimating) return;

			var target = ShowingTranslation
				? Side.Word
				: Side.Translation;
			Present(target, Motion.Flip);
		}

		private MouseEventArgs CardCoordinates(object sender, MouseEventArgs e)
		{
			var source = (Control)sender;
			var point = PointToClient(source.PointToScreen(e.Location));
			return new MouseEventArgs(e.Button, e.Clicks, point.X, point.Y, e.Delta);
		}

		private void ForwardCardClick(object sender, MouseEventArgs e)
		{
			if (!_suppressClick) CardMouseClick?.Invoke(this, CardCoordinates(sender, e));
		}
		private void OnCardMouseDown(object sender, MouseEventArgs e)
		{
			_suppressClick = false;
			if (e.Button != MouseButtons.Left || IsAnimating || !_canChooseDeck || _side is not (Side.Word or Side.Translation)) return;

			_dragStart = CardCoordinates(sender, e).Location;
			_dragPoint = _dragStart;
			_dragPending = true;
		}

		private void OnCardMouseMove(object sender, MouseEventArgs e)
		{
			if (!_dragPending || e.Button != MouseButtons.Left) return;

			var point = CardCoordinates(sender, e).Location;
			var threshold = SystemInformation.DragSize;
			if (!_dragging && (Math.Abs(point.X - _dragStart.X) > threshold.Width / 2 || Math.Abs(point.Y - _dragStart.Y) > threshold.Height / 2))
			{
				if (sender is TrainingTextBox)
				{
					_dragPending = false;
					_suppressClick = true;
					_lastCardClickTime = 0;
					return;
				}

				_dragging = true;
				_lastCardClickTime = 0;
				_suppressClick = true;
				_face.Visible = false;
				Capture = true;
				ShowDragWindow();
			}

			if (!_dragging) return;

			_dragPoint = point;
			MoveDragWindow();
			Invalidate();
		}

		private void OnCardMouseUp(object sender, MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left || !_dragPending) return;

			var point = CardCoordinates(sender, e).Location;
			var dragged = _dragging;
			_dragPending = false;
			_dragging = false;
			CloseDragWindow();
			Capture = false;
			_face.Visible = !IsAnimating && _side is (Side.Word or Side.Translation);
			Invalidate();
			if (!dragged)
			{
				HandleCardDoubleClick(point, e);
				return;
			}

			var (deck, card, discard) = GetGeometry();
			if (DeleteHitArea().Contains(point))
			{
				DeleteDropped?.Invoke(this, EventArgs.Empty);
			}
			else if (point.X >= (card.Right + discard.Left) / 2 && point.Y >= card.Top - Pixels(30))
			{
				DiscardDropped?.Invoke(this, EventArgs.Empty);
			}
		}

		private void HandleCardDoubleClick(Point point, MouseEventArgs e)
		{
			if (IsRightHalf(point) || IsAnimating || !_canChooseDeck) return;

			var now = Environment.TickCount64;
			var size = SystemInformation.DoubleClickSize;
			var matches = _lastCardClickTime != 0 && now - _lastCardClickTime <= SystemInformation.DoubleClickTime
				&& Math.Abs(point.X - _lastCardClickPoint.X) <= size.Width / 2
				&& Math.Abs(point.Y - _lastCardClickPoint.Y) <= size.Height / 2;
			_lastCardClickTime = matches
				? 0
				: now;
			_lastCardClickPoint = point;
			if (matches) CardMouseDoubleClick?.Invoke(this, new MouseEventArgs(e.Button, 2, point.X, point.Y, e.Delta));
		}

		private void ShowDragWindow()
		{
			var card = GetGeometry().Card;
			_dragWindow = new DragCardWindow(Texture(_side, card).Image);
			MoveDragWindow();
			_dragWindow.Show(FindForm());
		}

		private void MoveDragWindow()
		{
			if (_dragWindow is null) return;

			var card = GetGeometry().Card;
			var location = new Point((int)card.X + _dragPoint.X - _dragStart.X, (int)card.Y + _dragPoint.Y - _dragStart.Y);
			_dragWindow.Location = PointToScreen(location);
		}

		private void CloseDragWindow()
		{
			_dragWindow?.Dispose();
			_dragWindow = null;
		}

		public bool IsRightHalf(Point point) => point.X >= GetGeometry().Card.Left + GetGeometry().Card.Width / 2;

		private void OnCardTextChanged(object sender, EventArgs e) => PositionTextBoxes();

		public Task RecycleAsync(bool animate)
		{
			FinishAnimation();
			if (_discardCount == 0) return Task.CompletedTask;

			var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			_transitionCompletion = completion;
			Present(Side.Empty, Motion.Recycle, animate);
			return completion.Task;
		}

		public Task TearAsync(bool animate) => AnimateDeparture(Motion.Tear, animate);
		public Task DiscardAsync(bool animate) => AnimateDeparture(Motion.Discard, animate);

		private Task AnimateDeparture(Motion motion, bool animate)
		{
			FinishAnimation();
			if (_side is Side.Empty or Side.Message) return Task.CompletedTask;

			var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			_transitionCompletion = completion;
			Present(Side.Empty, motion, animate);
			return completion.Task;
		}

		public void FinishAnimation()
		{
			if (IsAnimating) CompleteAnimation();
		}

		private void Present(Side side, Motion motion, bool animate = true)
		{
			if (IsAnimating) CompleteAnimation();

			ClearTextures();
			_previousSide = _side;
			_side = side;
			_motion = motion;
			if (motion == Motion.None || !animate || !AnimationsEnabled() || !Visible || !IsHandleCreated)
			{
				CompleteAnimation();
				return;
			}
			_face.Visible = false;
			_clock.Restart();
			_timer.Start();
			AnimationStateChanged?.Invoke(this, EventArgs.Empty);
			Invalidate();
		}

		private static bool AnimationsEnabled()
		{
			return !SystemParametersInfo(0x1042, 0, out var enabled, 0) || enabled;
		}

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool SystemParametersInfo(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);

		private void OnAnimationTick(object sender, EventArgs args)
		{
			if (Progress >= 1)
			{
				CompleteAnimation();
				return;
			}

			Invalidate();
		}

		private float Progress
		{
			get
			{
				var duration = _motion switch
				{
					Motion.Draw => 520f,
					Motion.Flip => 470f,
					Motion.Tear => 730f,
					Motion.Discard => 560f,
					Motion.Recycle => 850f,
					_ => 1f
				};

				return Math.Clamp((float)_clock.Elapsed.TotalMilliseconds / duration, 0, 1);
			}
		}

		private void CompleteAnimation()
		{
			_timer.Stop();
			_clock.Reset();
			if (_motion == Motion.Discard)
			{
				_discardCount++;
				_discardColors.Add(_cardColor);
				if (_discardColors.Count > 9) _discardColors.RemoveAt(0);
			}
			if (_motion == Motion.Recycle)
			{
				_discardCount = 0;
				_discardColors.Clear();
			}
			_motion = Motion.None;
			_face.BackColor = PaperFor(_side);
			_word.Visible = _side == Side.Word;
			_translation.Visible = _side is Side.Translation or Side.Message;
			PositionFace();
			_face.Visible = _side != Side.Empty;
			if (_face.Visible)
			{
				_face.PerformLayout();
				var textBox = _side == Side.Word
					? _word
					: _translation;
				textBox.CenterText();
			}

			ClearTextures();
			var completion = _transitionCompletion;
			_transitionCompletion = null;
			AnimationStateChanged?.Invoke(this, EventArgs.Empty);
			completion?.TrySetResult();
			Invalidate();
		}

		private static bool IsTranslationSide(Side side) => side is Side.Translation or Side.Message;

		private static Color PaperFor(Side side) => IsTranslationSide(side)
			? CardStyle.Palette.TranslationPaper
			: CardStyle.Palette.WordPaper;

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			if (_face is null) return;

			ClearTextures();
			_tableTexture?.Dispose();
			_tableTexture = null;
			PositionFace();
		}

		protected override void OnDpiChangedAfterParent(EventArgs e)
		{
			base.OnDpiChangedAfterParent(e);
			ClearTextures();
			_tableTexture?.Dispose();
			_tableTexture = null;
			PositionFace();
			Invalidate();
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			if (!Visible && IsAnimating) CompleteAnimation();
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			OnCardMouseMove(this, e);
			Cursor = _dragging || (!IsAnimating && ((_canChooseDeck && DeckHitArea().Contains(e.Location))
				|| (_side is Side.Word or Side.Translation && GetGeometry().Card.Contains(e.Location))))
				? Cursors.Hand
				: Cursors.Default;
		}

		protected override void OnMouseCaptureChanged(EventArgs e)
		{
			base.OnMouseCaptureChanged(e);
			if (Capture || !_dragging) return;

			_dragging = false;
			_dragPending = false;
			CloseDragWindow();
			_face.Visible = !IsAnimating && _side is (Side.Word or Side.Translation);
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (GetGeometry().Card.Contains(e.Location)) OnCardMouseDown(this, e);
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			OnCardMouseUp(this, e);
		}

		protected override void OnMouseClick(MouseEventArgs e)
		{
			base.OnMouseClick(e);
			if (!_suppressClick && !IsAnimating && GetGeometry().Card.Contains(e.Location)) CardMouseClick?.Invoke(this, e);
			if (_canChooseDeck && !IsAnimating && e.Button == MouseButtons.Left && DeckHitArea().Contains(e.Location))
			{
				Focus();
				DeckClicked?.Invoke(this, EventArgs.Empty);
			}
		}

		private void PositionFace()
		{
			var area = GetGeometry().Card;
			if (area.Width <= Pixels(36) || area.Height <= Pixels(28)) return;

			area.Inflate(-Pixels(17), -Pixels(12));
			_face.Bounds = Rectangle.Round(area);
			PositionTextBoxes();
		}

		private RectangleF DeleteHitArea()
		{
			var card = GetGeometry().Card;
			return new RectangleF(card.Left + card.Width / 2 - Pixels(42), Pixels(8), Pixels(84), Pixels(66));
		}

		private void PositionTextBoxes()
		{
			if (_face is null || _face.ClientSize.Width <= 0 || _face.ClientSize.Height <= 0) return;

			PositionTextBox(_word);
			PositionTextBox(_translation);
		}

		private void PositionTextBox(TrainingTextBox textBox)
		{
			var available = _face.ClientSize;
			var padding = (int)Math.Ceiling(Pixels(12));
			var maxWidth = Math.Max(1, available.Width - padding);
			var proposed = new Size(maxWidth, int.MaxValue);
			var measured = TextRenderer.MeasureText(textBox.Text, textBox.Font, proposed,
				TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
			var width = Math.Min(available.Width, Math.Max(padding * 2, measured.Width + padding));
			var height = Math.Min(available.Height, Math.Max(textBox.Font.Height + padding, measured.Height + padding));
			textBox.Bounds = new Rectangle((available.Width - width) / 2, (available.Height - height) / 2, width, height);
			textBox.CenterText();
		}

		private float Pixels(float logical) => logical * DeviceDpi / 96f;

		protected override bool IsInputKey(Keys keyData)
		{
			return (keyData & Keys.KeyCode) is Keys.Enter or Keys.Space || base.IsInputKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (_canChooseDeck && !IsAnimating && e.KeyCode is Keys.Space or Keys.Enter)
			{
				e.SuppressKeyPress = true;
				DeckClicked?.Invoke(this, EventArgs.Empty);
			}
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			Invalidate();
		}

		private RectangleF DeckHitArea()
		{
			var area = GetGeometry().Deck;
			area.Y -= Pixels(46);
			area.Height += Pixels(92);
			return area;
		}

		private (RectangleF Deck, RectangleF Card, RectangleF Discard) GetGeometry()
		{
			var margin = Math.Min(Pixels(26), ClientSize.Width * 0.04f);
			var gap = Math.Min(Pixels(18), ClientSize.Width * 0.025f);
			var top = Math.Min(Pixels(82), ClientSize.Height * 0.24f);
			var bottom = Math.Min(Pixels(58), ClientSize.Height * 0.17f);
			var availableHeight = Math.Max(1, ClientSize.Height - top - bottom);
			var deckWidth = Math.Min(Pixels(178), Math.Min(ClientSize.Width * 0.22f, availableHeight * 1.3f));
			var deckHeight = deckWidth * 0.62f;
			var width = Math.Max(1, Math.Min(Pixels(360), ClientSize.Width - 2 * (margin + deckWidth + gap)));
			var height = Math.Min(availableHeight, Math.Min(Pixels(215), width * 0.60f));
			width = Math.Min(width, height / 0.60f);
			var centerY = top + availableHeight / 2;
			var deck = new RectangleF(margin, centerY - deckHeight / 2, deckWidth, deckHeight);
			var discard = new RectangleF(ClientSize.Width - margin - deckWidth, centerY - deckHeight / 2, deckWidth, deckHeight);
			var card = new RectangleF((ClientSize.Width - width) / 2, centerY - height / 2, width, height);
			return (deck, card, discard);
		}

		private RectangleF StackTop(RectangleF area, int count)
		{
			area.Y -= DeckArtwork.StackDepth(count, Pixels(1));
			return area;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if (ClientSize.Width < Pixels(90) || ClientSize.Height < Pixels(65)) return;

			var graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			_tableTexture ??= TableArtwork.Create(ClientSize, Pixels(1));
			graphics.DrawImageUnscaled(_tableTexture, 0, 0);

			var (deck, card, discard) = GetGeometry();
			var visibleRemaining = _remaining;
			if (_motion == Motion.Draw && Progress < 0.14f) visibleRemaining++;
			DeckVisuals.Stack(graphics, deck, _deckColor, string.Empty, visibleRemaining);
			DrawScissors(graphics);
			DrawDiscardPile(graphics, discard, deck);
			DrawStationLabel(graphics, deck, _deckName + " ▾", $"{_remaining} in batch");
			if (_discardCount > 0)
			{
				DrawStationLabel(graphics, discard, Constants.DiscardPile, $"{_discardCount} in pile");
			}

			if (Focused && ShowFocusCues)
			{
				var focus = Rectangle.Round(DeckHitArea());
				ControlPaint.DrawFocusRectangle(graphics, focus);
			}
			if (_dragging) return;

			if (_motion == Motion.Tear)
			{
				DrawTear(graphics, card);
				return;
			}
			if (_motion == Motion.Discard)
			{
				DrawDiscard(graphics, card, discard);
				return;
			}

			if (_side == Side.Empty) return;
			if (_motion == Motion.Draw)
			{
				DrawIncoming(graphics, StackTop(deck, _remaining + 1), card);
			}
			else if (_motion == Motion.Flip)
			{
				DrawFlip(graphics, card);
			}
			else
			{
				DrawRestingCard(graphics, card);
			}
		}

		private void DrawScissors(Graphics graphics)
		{
			var area = DeleteHitArea();
			var center = new PointF(area.Left + area.Width / 2, area.Top + area.Height / 2);
			var hover = _dragging && area.Contains(_dragPoint);
			using var halo = new SolidBrush(hover
				? Color.FromArgb(95, 220, 102, 75)
				: Color.FromArgb(25, 255, 255, 255)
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

		private RectangleF DiscardCardArea(RectangleF area, int index)
		{
			area.Offset(Pixels((index % 3 - 1) * 5), Pixels((index % 4 - 1) * 3));
			return area;
		}

		private static float DiscardAngle(int index) => (index % 5 - 2) * 7;

		private void DrawDiscardPile(Graphics graphics, RectangleF discard, RectangleF deck)
		{
			for (var index = 0; index < _discardColors.Count; index++)
			{
				var pileIndex = _discardCount - _discardColors.Count + index;
				var area = DiscardCardArea(discard, pileIndex);
				var angle = DiscardAngle(pileIndex);
				if (_motion == Motion.Recycle)
				{
					var progress = Smooth((Progress - index * 0.035f) / 0.72f);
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
				DeckArtwork.DrawBack(graphics, area, _discardColors[index], Pixels(1));
				graphics.Restore(state);
			}
		}

		private void DrawStationLabel(Graphics graphics, RectangleF station, string name, string detail)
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

		private void DrawDiscard(Graphics graphics, RectangleF card, RectangleF discard)
		{
			var progress = Progress;
			var travel = Smooth(progress);
			var target = DiscardCardArea(discard, _discardCount);
			var area = new RectangleF(
				card.X + (target.X - card.X) * travel,
				card.Y + (target.Y - card.Y) * travel - Pixels(28) * MathF.Sin(MathF.PI * progress),
				card.Width + (target.Width - card.Width) * travel,
				card.Height + (target.Height - card.Height) * travel);
			var turn = MathF.PI * Smooth((progress - 0.12f) / 0.70f);
			var face = turn < MathF.PI / 2
				? _previousSide
				: Side.Empty;
			DrawProjected(graphics, area, FaceAngle(turn), DiscardAngle(_discardCount) * travel + 10 * MathF.Sin(MathF.PI * progress), Texture(face, card));
		}

		private void DrawRestingCard(Graphics graphics, RectangleF card)
		{
			var shadow = card;
			shadow.Offset(Pixels(2), Pixels(8));
			DeckArtwork.FillRounded(graphics, shadow, Pixels(11), Color.FromArgb(76, Color.Black));
			shadow.Offset(-Pixels(1), -Pixels(5));
			DeckArtwork.FillRounded(graphics, shadow, Pixels(9), CardStyle.Palette.Edge);
			CardStyle.Draw(graphics, card, IsTranslationSide(_side), Pixels(9), Pixels(1));
		}

		private void DrawIncoming(Graphics graphics, RectangleF deck, RectangleF card)
		{
			var progress = Progress;
			var travel = Smooth(progress);
			var lifted = new RectangleF(
				deck.X + (card.X - deck.X) * travel,
				deck.Y + (card.Y - deck.Y) * travel - Pixels(32) * MathF.Sin(MathF.PI * progress),
				deck.Width + (card.Width - deck.Width) * travel,
				deck.Height + (card.Height - deck.Height) * travel
			);

			var turn = MathF.PI * Smooth((progress - 0.12f) / 0.68f);
			var face = turn < MathF.PI / 2
				? Side.Empty
				: _side;
			var angle = FaceAngle(turn);
			DrawProjected(graphics, lifted, angle, -10 * MathF.Sin(MathF.PI * progress), Texture(face, card));
		}

		private void DrawFlip(Graphics graphics, RectangleF card)
		{
			var progress = Progress;
			var turn = MathF.PI * Smooth(progress);
			var face = turn < MathF.PI / 2
				? _previousSide
				: _side;
			var lifted = card;
			lifted.Offset(0, -Pixels(9) * MathF.Sin(MathF.PI * progress));
			DrawProjected(graphics, lifted, FaceAngle(turn), 2 * MathF.Sin(MathF.PI * progress), Texture(face, card));
		}

		private static float FaceAngle(float turn)
		{
			return turn <= MathF.PI / 2
				? turn
				: turn - MathF.PI;
		}

		private static float Smooth(float value)
		{
			var t = Math.Clamp(value, 0, 1);
			return t * t * (3 - 2 * t);
		}

		private void DrawProjected(Graphics graphics, RectangleF area, float angle, float tilt, CardTexture texture)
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

		private void DrawTear(Graphics graphics, RectangleF card)
		{
			var progress = Progress;
			var split = Smooth((progress - 0.10f) / 0.90f);
			var opacity = 1 - Smooth((progress - 0.66f) / 0.34f);
			var texture = Texture(_previousSide, card).Image;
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

		private CardTexture Texture(Side side, RectangleF card)
		{
			if (_textures.TryGetValue(side, out var existing)) return existing;

			var bitmap = new Bitmap(Math.Max(1, (int)card.Width), Math.Max(1, (int)card.Height), PixelFormat.Format32bppPArgb);
			bitmap.SetResolution(DeviceDpi, DeviceDpi);
			using var graphics = Graphics.FromImage(bitmap);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			var area = new RectangleF(0, 0, bitmap.Width - 1, bitmap.Height - 1);

			if (side == Side.Empty)
			{
				DeckArtwork.DrawBack(graphics, area, _cardColor, Pixels(1.4f));
			}
			else
			{
				CardStyle.Draw(graphics, area, IsTranslationSide(side), Pixels(9), Pixels(1));
				DrawPreview(graphics, area, side);
			}

			var texture = new CardTexture(bitmap);
			_textures.Add(side, texture);
			return texture;
		}

		private void DrawPreview(Graphics graphics, RectangleF card, Side side)
		{
			var body = card;
			body.Inflate(-Pixels(17), -Pixels(12));
			var text = side == Side.Word
				? _word.Text
				: _translation.Text;
			using var brush = new SolidBrush(side == Side.Word
				? CardStyle.Palette.WordInk
				: CardStyle.Palette.TranslationInk);
			using var format = new StringFormat
			{
				Alignment = StringAlignment.Center,
				LineAlignment = StringAlignment.Center,
				Trimming = StringTrimming.EllipsisCharacter,
				FormatFlags = StringFormatFlags.LineLimit
			};
			var font = side == Side.Word
				? _word.Font
				: _translation.Font;
			graphics.DrawString(text, font, brush, body, format);
		}

		private void ClearTextures()
		{
			foreach (var texture in _textures.Values)
			{
				texture.Dispose();
			}

			_textures.Clear();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_motion = Motion.None;
				_timer.Dispose();
				_tableTexture?.Dispose();
				ClearTextures();
				_transitionCompletion?.TrySetResult();
			}

			base.Dispose(disposing);
		}
	}
}
