using Avalonia.Controls;
using Avalonia.Layout;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Presentation.Resources;
using VocabularyTrainer.Ui.Training;

namespace VocabularyTrainer.Ui.Views;

/// <summary>A card of a deck as the table draws it: its back, its word and its translation.</summary>
internal sealed class CardPreview : UserControl
{
	private const double CardShownWidth = 270;

	private readonly CardControl[] _cards = [new(), new(), new()];

	public CardPreview()
	{
		string[] captions = [Strings.PreviewBack, Strings.PreviewWord, Strings.Translation];
		var row = Widgets.Wrap(14);
		for (var i = 0; i < _cards.Length; i++)
		{
			var box = new Viewbox { Child = _cards[i], Width = CardShownWidth, IsHitTestVisible = false };
			var caption = Widgets.Muted(captions[i]);
			caption.HorizontalAlignment = HorizontalAlignment.Center;
			row.Children.Add(Widgets.Column(4, box, caption));
		}

		Content = row;
	}

	/// <summary>Stands in for a deck without words.</summary>
	public static WordDto Sample(int deck) => new()
	{
		DictionaryId = deck,
		Value = Strings.PreviewSampleWord,
		LanguageCode = "en",
		Translations = [new WordTranslationDto(Strings.PreviewSampleTranslation)],
	};

	public void Show(WordDto word)
	{
		for (var i = 0; i < _cards.Length; i++)
		{
			_cards[i].Show(word, answer: i == 2);
			_cards[i].LieFlat(backUp: i == 0);
		}
	}
}
