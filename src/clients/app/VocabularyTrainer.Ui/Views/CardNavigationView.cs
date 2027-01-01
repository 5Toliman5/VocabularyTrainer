using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Styling;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

internal sealed class CardNavigationView : Viewbox
{
	private readonly DecksViewModel _model;
	private readonly ChipButton _previous;
	private readonly ChipButton _next;
	private readonly ChipButton _newCard;

	public CardNavigationView(DecksViewModel model, Func<int, Task> turn, Func<Task> newCard)
	{
		_model = model;
		var backPicture = $"{Look.Current.Buttons}-back";
		var nextPicture = backPicture;
		_previous = ChipButton.Create(backPicture, Strings.CardPrevious, "←", () => _ = turn(-1));
		_next = ChipButton.Create(nextPicture, Strings.CardNext, "→", () => _ = turn(1), mirror: true);
		ToolTip.SetTip(_previous, Strings.CardBrowsingHint);
		ToolTip.SetTip(_next, Strings.CardBrowsingHint);
		var newPicture = $"{Look.Current.Buttons}-new";
		_newCard = ChipButton.Create(newPicture, Strings.CardNew, "+", () => _ = newCard());
		_newCard.IsVisible = false;
		var newSlot = ChipWithShadow(_newCard, newPicture);
		newSlot.Opacity = 0;
		_newCard.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) newSlot.Opacity = _newCard.IsVisible ? 1 : 0; };

		var navigation = new Canvas { Width = 1440, Height = 900 };
		void Place(Control control, double x)
		{
			var point = Projection.Screen(x, 780);
			Canvas.SetLeft(control, point.X - 75);
			Canvas.SetTop(control, point.Y - 70);
			navigation.Children.Add(control);
		}

		Place(ChipWithShadow(_previous, backPicture), 560);
		Place(ChipWithShadow(_next, nextPicture), 720);
		Place(newSlot, 880);

		Child = navigation;
		HorizontalAlignment = HorizontalAlignment.Left;
		VerticalAlignment = VerticalAlignment.Top;
	}

	public void Refresh()
	{
		_newCard.IsVisible = _model.Cards.IsViewingCard;
		var nextName = _model.Cards.IsViewingCard ? Strings.CardNext : Strings.CardEdit;
		((TextBlock)_next.Tag!).Text = nextName;
		Avalonia.Automation.AutomationProperties.SetName(_next, nextName);
		_previous.IsEnabled = !_model.Runner.IsBusy && _model.Cards.CanBrowsePrevious;
		_next.IsEnabled = !_model.Runner.IsBusy && _model.Cards.CanBrowseNext;
	}

	private static Control ChipWithShadow(ChipButton button, string picture)
	{
		var canvas = new Canvas { Width = 150, Height = 196 };
		var shadow = ChipButton.Shadow(picture);
		Canvas.SetLeft(shadow, -30);
		Canvas.SetTop(shadow, -30);
		canvas.Children.AddRange([shadow, button]);
		return canvas;
	}
}
