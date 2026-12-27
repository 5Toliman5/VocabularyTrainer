using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Training.Table
{
	// Where the deck, the current card, the discard pile and the scissors sit on the table.
	internal sealed class TableGeometry
	{
		private readonly float _scale;

		public TableGeometry(Size clientSize, float scale)
		{
			_scale = scale;
			(Deck, Card, Discard) = Arrange(clientSize, scale);
		}

		public RectangleF Deck { get; }
		public RectangleF Card { get; }
		public RectangleF Discard { get; }

		private float Pixels(float logical) => logical * _scale;

		public RectangleF DeleteHitArea()
		{
			var card = Card;
			return new RectangleF(card.Left + card.Width / 2 - Pixels(42), Pixels(8), Pixels(84), Pixels(66));
		}

		public RectangleF DeckHitArea()
		{
			var area = Deck;
			area.Y -= Pixels(46);
			area.Height += Pixels(92);
			return area;
		}

		private static (RectangleF Deck, RectangleF Card, RectangleF Discard) Arrange(Size ClientSize, float scale)
		{
			float Pixels(float logical) => logical * scale;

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

		public RectangleF StackTop(RectangleF area, int count)
		{
			area.Y -= DeckArtwork.StackDepth(count, Pixels(1));
			return area;
		}
	}
}
