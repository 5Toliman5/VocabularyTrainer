using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>Deals the editor face with the same card and flight as training.</summary>
internal sealed class DeckCardMotion : Viewbox
{
	private readonly Canvas _surface = new() { Width = 1440, Height = 900 };
	private readonly Animator _animator;
	private readonly Pose _deck;
	private readonly Pose _editor;
	private readonly Rect _flatCard;
	private readonly string _back;
	private readonly Action _done;
	private bool _finished;

	public DeckCardMotion(Animator animator, Size area, Rect card, Rect deck, string back, Action done)
	{
		_animator = animator;
		_back = back;
		_done = done;
		Child = _surface;
		Stretch = Stretch.Uniform;
		IsHitTestVisible = false;
		var scale = Math.Min(area.Width / 1440, area.Height / 900);
		var offset = new Point((area.Width - 1440 * scale) / 2, (area.Height - 900 * scale) / 2);
		_flatCard = new Rect((card.X - offset.X) / scale, (card.Y - offset.Y) / scale, card.Width / scale, card.Height / scale);
		Point TablePoint(Point point, double lift) => Projection.Table(new Point((point.X - offset.X) / scale, (point.Y - offset.Y) / scale), lift);
		var editorPoint = TablePoint(card.Center, 58);
		var deckPoint = TablePoint(deck.Center, 30);
		_editor = new Pose(editorPoint.X, editorPoint.Y, 0, card.Width / (CardControl.CardWidth * scale), TiltX: CardControl.ReadingTilt, Lift: 58);
		_deck = new Pose(deckPoint.X, deckPoint.Y, -6, deck.Width / (340 * scale) * 0.46, Spin: 180, Lift: 30);
	}

	public Task ExchangeAsync(RenderTargetBitmap snapshot) => FlyAsync(snapshot, incoming: true);

	public Task SendAsync(RenderTargetBitmap snapshot) => FlyAsync(snapshot, incoming: false);

	private async Task FlyAsync(RenderTargetBitmap snapshot, bool incoming)
	{
		try
		{
			var card = new CardControl { IsHitTestVisible = false };
			card.ShowEditor(snapshot, _back);
			card.Pose = incoming ? _deck : _editor;
			_surface.Children.Add(card);
			await _animator.FlyAsync(card, card.Pose, incoming ? _editor : _deck, 620, 100,
				incoming ? Animator.Settle : Animator.EaseInOut);
			if (incoming && !_finished)
			{
				var flat = new Image { Source = snapshot, Width = _flatCard.Width, Height = _flatCard.Height, Opacity = 0 };
				Canvas.SetLeft(flat, _flatCard.X);
				Canvas.SetTop(flat, _flatCard.Y);
				_surface.Children.Add(flat);
				await _animator.RunAsync(100, t =>
				{
					flat.Opacity = t;
					card.Opacity = 1 - t;
				});
			}
		}
		finally
		{
			Finish();
			snapshot.Dispose();
		}
	}

	public void Finish()
	{
		if (_finished) return;
		_finished = true;
		_done();
	}
}
