using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	internal sealed class FlashcardDeck : Panel
	{
		private enum Side { Empty, Word, Translation }

		private readonly TrainingTextBox _word;
		private readonly TrainingTextBox _translation;
		private readonly Panel _face;
		private readonly Panel _messagePanel;
		private readonly TrainingTextBox _message;
		private readonly CardAnimation _animation = new();
		private readonly DiscardPile _discardPile = new();
		private readonly Dictionary<Side, CardTexture> _textures = [];

		private Side _side;
		private Side _previousSide;
		private bool _returnPending;
		private Color _deckColor = UiTheme.Primary;
		private Color _cardColor = UiTheme.Primary;
		private bool _mixedDeck = true;
		private bool _canChooseDeck = true;
		private TaskCompletionSource _transitionCompletion;
		private string _deckName = Constants.AllDecks;
		private int _remaining;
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
		public bool IsAnimating => _animation.IsRunning;
		public bool ShowingTranslation => _side == Side.Translation
			|| (_side == Side.Empty && IsAnimating && _previousSide == Side.Translation);
		public bool HasDiscard => _discardPile.Count > 0;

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
			_messagePanel = new Panel { Visible = false, BorderStyle = BorderStyle.FixedSingle };
			_message = new TrainingTextBox
			{
				Name = "TrainingMessage",
				Dock = DockStyle.Fill,
				Font = UiTheme.Body,
				TextAlign = HorizontalAlignment.Left,
				BorderStyle = BorderStyle.None
			};
			_messagePanel.Controls.Add(_message);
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
			Controls.Add(_messagePanel);
			_animation.Frame += (_, _) => Invalidate();
			_animation.Elapsed += (_, _) => CompleteAnimation();
		}

		public void ApplyTheme()
		{
			var palette = CardStyle.Palette;
			_word.BackColor = palette.WordPaper;
			_word.ForeColor = palette.WordInk;
			_translation.BackColor = palette.TranslationPaper;
			_translation.ForeColor = palette.TranslationInk;
			_face.BackColor = PaperFor(_side);
			_messagePanel.BackColor = UiTheme.Surface;
			_message.BackColor = UiTheme.Surface;
			_message.ForeColor = UiTheme.Ink;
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
			AccessibleDescription = string.Format(Constants.TableDescription, _deckName, _remaining);
			Invalidate();
		}

		public void ResetTable()
		{
			FinishAnimation();
			_discardPile.Clear();
			_returnPending = false;
			SetRemaining(0);
		}

		public void TakeBack()
		{
			FinishAnimation();
			// The next drawn word is this card, so it has to come back from the pile and not from the deck.
			_returnPending = _discardPile.Count > 0;
			_discardPile.RemoveLast();
			Invalidate();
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

		public void Clear() => Present(Side.Empty, CardMotion.None);
		public void ShowMessage(string message)
		{
			Present(Side.Empty, CardMotion.None);
			_message.Text = message;
			_message.AccessibleName = string.Format(Constants.StatusAccessibleName, message);
			PositionMessage();
			_messagePanel.Visible = true;
		}

		public void DrawWord(bool animate)
		{
			var motion = _returnPending
				? CardMotion.Return
				: CardMotion.Draw;
			_returnPending = false;
			Present(Side.Word, motion, animate);
		}

		public void Reveal(bool animate)
		{
			Present(Side.Translation, animate
				? CardMotion.Flip
				: CardMotion.None
			);
		}

		public void Flip()
		{
			if (IsAnimating) return;

			var target = ShowingTranslation
				? Side.Word
				: Side.Translation;
			Present(target, CardMotion.Flip);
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

			var table = Table();
			if (table.DeleteHitArea().Contains(point))
			{
				DeleteDropped?.Invoke(this, EventArgs.Empty);
			}
			else if (point.X >= (table.Card.Right + table.Discard.Left) / 2 && point.Y >= table.Card.Top - Pixels(30))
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
			var card = Table().Card;
			_dragWindow = new DragCardWindow(Texture(_side, card).Image);
			MoveDragWindow();
			_dragWindow.Show(FindForm());
		}

		private void MoveDragWindow()
		{
			if (_dragWindow is null) return;

			var card = Table().Card;
			var location = new Point((int)card.X + _dragPoint.X - _dragStart.X, (int)card.Y + _dragPoint.Y - _dragStart.Y);
			_dragWindow.Location = PointToScreen(location);
		}

		private void CloseDragWindow()
		{
			_dragWindow?.Dispose();
			_dragWindow = null;
		}

		public bool IsRightHalf(Point point) => point.X >= Table().Card.Left + Table().Card.Width / 2;

		private void OnCardTextChanged(object sender, EventArgs e) => PositionTextBoxes();

		public Task RecycleAsync(bool animate)
		{
			FinishAnimation();
			if (_discardPile.Count == 0) return Task.CompletedTask;

			var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			_transitionCompletion = completion;
			Present(Side.Empty, CardMotion.Recycle, animate);
			return completion.Task;
		}

		public Task TearAsync(bool animate) => AnimateDeparture(CardMotion.Tear, animate);
		public Task DiscardAsync(bool animate) => AnimateDeparture(CardMotion.Discard, animate);
		public Task WithdrawAsync(bool animate) => AnimateDeparture(CardMotion.Withdraw, animate);

		private Task AnimateDeparture(CardMotion motion, bool animate)
		{
			FinishAnimation();
			if (_side == Side.Empty) return Task.CompletedTask;

			var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			_transitionCompletion = completion;
			Present(Side.Empty, motion, animate);
			return completion.Task;
		}

		public void FinishAnimation()
		{
			if (IsAnimating) CompleteAnimation();
		}

		private void Present(Side side, CardMotion motion, bool animate = true)
		{
			if (IsAnimating) CompleteAnimation();

			_messagePanel.Visible = false;
			ClearTextures();
			_previousSide = _side;
			_side = side;
			_animation.Prepare(motion);
			if (motion == CardMotion.None || !animate || !CardAnimation.EnabledInSystem() || !Visible || !IsHandleCreated)
			{
				CompleteAnimation();
				return;
			}
			_face.Visible = false;
			_animation.Start();
			AnimationStateChanged?.Invoke(this, EventArgs.Empty);
			Invalidate();
		}

		private void CompleteAnimation()
		{
			var finished = _animation.Stop();
			if (finished == CardMotion.Discard) _discardPile.Add(_cardColor);
			if (finished == CardMotion.Recycle) _discardPile.Clear();
			_face.BackColor = PaperFor(_side);
			_word.Visible = _side == Side.Word;
			_translation.Visible = _side == Side.Translation;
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

		private static bool IsTranslationSide(Side side) => side == Side.Translation;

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
			PositionMessage();
		}

		protected override void OnDpiChangedAfterParent(EventArgs e)
		{
			base.OnDpiChangedAfterParent(e);
			ClearTextures();
			_tableTexture?.Dispose();
			_tableTexture = null;
			PositionFace();
			PositionMessage();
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
			Cursor = _dragging || (!IsAnimating && ((_canChooseDeck && Table().DeckHitArea().Contains(e.Location))
				|| (_side is Side.Word or Side.Translation && Table().Card.Contains(e.Location))))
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
			if (Table().Card.Contains(e.Location)) OnCardMouseDown(this, e);
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			OnCardMouseUp(this, e);
		}

		protected override void OnMouseClick(MouseEventArgs e)
		{
			base.OnMouseClick(e);
			if (!_suppressClick && !IsAnimating && Table().Card.Contains(e.Location)) CardMouseClick?.Invoke(this, e);
			if (_canChooseDeck && !IsAnimating && e.Button == MouseButtons.Left && Table().DeckHitArea().Contains(e.Location))
			{
				Focus();
				DeckClicked?.Invoke(this, EventArgs.Empty);
			}
		}

		private void PositionFace()
		{
			var area = Table().Card;
			if (area.Width <= Pixels(36) || area.Height <= Pixels(28)) return;

			area.Inflate(-Pixels(17), -Pixels(12));
			_face.Bounds = Rectangle.Round(area);
			PositionTextBoxes();
		}

		private void PositionMessage()
		{
			if (_messagePanel is null) return;

			var margin = (int)Math.Ceiling(Pixels(16));
			var table = Table();
			var availableWidth = (int)(table.Discard.Left - table.Deck.Right) - margin * 2;
			var width = Math.Max(1, Math.Min((int)Pixels(500), availableWidth));
			var height = Math.Max(1, Math.Min((int)Pixels(260), ClientSize.Height - margin * 2));
			_messagePanel.Padding = new Padding((int)Pixels(16));
			_messagePanel.Bounds = new Rectangle((ClientSize.Width - width) / 2, (ClientSize.Height - height) / 2, width, height);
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

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if (ClientSize.Width < Pixels(90) || ClientSize.Height < Pixels(65)) return;

			var graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			_tableTexture ??= TableArtwork.Create(ClientSize, Pixels(1));
			graphics.DrawImageUnscaled(_tableTexture, 0, 0);

			var table = Table();
			var painter = new TablePainter(DeviceDpi / 96f);
			DrawStations(graphics, painter, table);
			if (_dragging) return;

			DrawCurrentCard(graphics, painter, table);
		}

		private void DrawStations(Graphics graphics, TablePainter painter, TableGeometry table)
		{
			var motion = _animation.Motion;
			var visibleRemaining = _remaining;
			if (motion == CardMotion.Draw && _animation.Progress < 0.14f) visibleRemaining++;
			DeckVisuals.Stack(graphics, table.Deck, _deckColor, string.Empty, visibleRemaining);
			var scissors = table.DeleteHitArea();
			painter.DrawScissors(graphics, scissors, _dragging && scissors.Contains(_dragPoint));
			float? recycled = motion == CardMotion.Recycle ? _animation.Progress : null;
			_discardPile.Draw(graphics, table.Discard, table.Deck, DeviceDpi / 96f, recycled);
			painter.DrawStationLabel(graphics, table.Deck, _deckName + " ▾", string.Format(Constants.InBatch, _remaining));
			if (_discardPile.Count > 0)
			{
				painter.DrawStationLabel(graphics, table.Discard, Constants.DiscardPile, string.Format(Constants.InPile, _discardPile.Count));
			}

			if (Focused && ShowFocusCues)
			{
				var focus = Rectangle.Round(table.DeckHitArea());
				ControlPaint.DrawFocusRectangle(graphics, focus);
			}
		}

		private void DrawCurrentCard(Graphics graphics, TablePainter painter, TableGeometry table)
		{
			var card = table.Card;
			var motion = _animation.Motion;
			if (motion == CardMotion.Tear)
			{
				painter.DrawTear(graphics, card, Texture(_previousSide, card).Image, _animation.Progress);
				return;
			}
			if (motion == CardMotion.Discard)
			{
				DrawDiscard(graphics, painter, card, table.Discard);
				return;
			}
			if (motion == CardMotion.Return)
			{
				DrawReturn(graphics, painter, card, table.Discard);
				return;
			}

			if (motion == CardMotion.Withdraw)
			{
				// The draw played backwards.
				DrawIncoming(graphics, painter, table.StackTop(table.Deck, _remaining + 1), card, _previousSide, 1 - _animation.Progress);
				return;
			}

			if (_side == Side.Empty) return;
			if (motion == CardMotion.Draw)
			{
				DrawIncoming(graphics, painter, table.StackTop(table.Deck, _remaining + 1), card, _side, _animation.Progress);
			}
			else if (motion == CardMotion.Flip)
			{
				DrawFlip(graphics, painter, card);
			}
			else
			{
				painter.DrawRestingCard(graphics, card, IsTranslationSide(_side));
			}
		}

		private void DrawDiscard(Graphics graphics, TablePainter painter, RectangleF card, RectangleF discard)
		{
			var progress = _animation.Progress;
			var travel = Easing.Smooth(progress);
			var target = DiscardPile.CardArea(discard, _discardPile.Count, DeviceDpi / 96f);
			var area = new RectangleF(
				card.X + (target.X - card.X) * travel,
				card.Y + (target.Y - card.Y) * travel - Pixels(28) * MathF.Sin(MathF.PI * progress),
				card.Width + (target.Width - card.Width) * travel,
				card.Height + (target.Height - card.Height) * travel);
			var turn = MathF.PI * Easing.Smooth((progress - 0.12f) / 0.70f);
			var face = turn < MathF.PI / 2
				? _previousSide
				: Side.Empty;
			painter.DrawProjected(graphics, area, TablePainter.FaceAngle(turn), DiscardPile.Angle(_discardPile.Count) * travel + 10 * MathF.Sin(MathF.PI * progress), Texture(face, card));
		}

		// The way to the discard pile, played backwards.
		private void DrawReturn(Graphics graphics, TablePainter painter, RectangleF card, RectangleF discard)
		{
			var progress = _animation.Progress;
			var travel = Easing.Smooth(progress);
			var source = DiscardPile.CardArea(discard, _discardPile.Count, DeviceDpi / 96f);
			var area = new RectangleF(
				source.X + (card.X - source.X) * travel,
				source.Y + (card.Y - source.Y) * travel - Pixels(28) * MathF.Sin(MathF.PI * progress),
				source.Width + (card.Width - source.Width) * travel,
				source.Height + (card.Height - source.Height) * travel);
			var turn = MathF.PI * Easing.Smooth((progress - 0.18f) / 0.70f);
			var face = turn < MathF.PI / 2
				? Side.Empty
				: _side;
			painter.DrawProjected(graphics, area, TablePainter.FaceAngle(turn), DiscardPile.Angle(_discardPile.Count) * (1 - travel) + 10 * MathF.Sin(MathF.PI * progress), Texture(face, card));
		}

		private void DrawIncoming(Graphics graphics, TablePainter painter, RectangleF deck, RectangleF card, Side side, float progress)
		{
			var travel = Easing.Smooth(progress);
			var lifted = new RectangleF(
				deck.X + (card.X - deck.X) * travel,
				deck.Y + (card.Y - deck.Y) * travel - Pixels(32) * MathF.Sin(MathF.PI * progress),
				deck.Width + (card.Width - deck.Width) * travel,
				deck.Height + (card.Height - deck.Height) * travel
			);

			var turn = MathF.PI * Easing.Smooth((progress - 0.12f) / 0.68f);
			var face = turn < MathF.PI / 2
				? Side.Empty
				: side;
			var angle = TablePainter.FaceAngle(turn);
			painter.DrawProjected(graphics, lifted, angle, -10 * MathF.Sin(MathF.PI * progress), Texture(face, card));
		}

		private void DrawFlip(Graphics graphics, TablePainter painter, RectangleF card)
		{
			var progress = _animation.Progress;
			var turn = MathF.PI * Easing.Smooth(progress);
			var face = turn < MathF.PI / 2
				? _previousSide
				: _side;
			var lifted = card;
			lifted.Offset(0, -Pixels(9) * MathF.Sin(MathF.PI * progress));
			painter.DrawProjected(graphics, lifted, TablePainter.FaceAngle(turn), 2 * MathF.Sin(MathF.PI * progress), Texture(face, card));
		}

		private TableGeometry Table() => new(ClientSize, DeviceDpi / 96f);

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
				_animation.Dispose();
				_discardPile.Dispose();
				_tableTexture?.Dispose();
				ClearTextures();
				_transitionCompletion?.TrySetResult();
			}

			base.Dispose(disposing);
		}
	}
}
