using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.SampleData;

/// <summary>Decks of both algorithms and an empty one, a few hundred words, every kind of line and the longest texts.</summary>
internal static class DemoData
{
	private const string English = """
		serendipity|счастливая случайность
		resilient|стойкий, жизнестойкий
		to procrastinate|откладывать на потом
		meticulous|дотошный
		wanderlust|тяга к путешествиям
		ubiquitous|вездесущий
		to take for granted|принимать как должное
		eloquent|красноречивый
		reluctant|неохотный
		to thrive|процветать
		candid|откровенный
		tedious|нудный
		to endure|выдерживать
		subtle|едва уловимый
		to pursue|добиваться
		thorough|основательный
		gratitude|благодарность
		to linger|задерживаться
		vivid|яркий, живой
		hindsight|взгляд задним числом
		to overlook|упускать из виду
		sturdy|крепкий
		to cherish|дорожить
		ambiguous|двусмысленный
		diligent|прилежный
		to yearn|тосковать
		humble|скромный
		to flourish|расцветать
		keen|увлечённый
		to squander|растрачивать
		""";

	private const string German = """
		die Sehnsucht|тоска
		der Feierabend|конец рабочего дня
		gemütlich|уютный
		das Fernweh|тяга в дальние края
		die Zuversicht|уверенность
		sich erinnern|вспоминать
		der Augenblick|мгновение
		vielleicht|возможно
		die Gelegenheit|возможность
		ausgezeichnet|превосходный
		der Schmetterling|бабочка
		die Entscheidung|решение
		sich freuen|радоваться
		das Vertrauen|доверие
		unterwegs|в пути
		die Ausnahme|исключение
		der Zufall|случайность
		nachdenken|размышлять
		die Erfahrung|опыт
		wunderbar|чудесный
		""";

	private const string Spanish = """
		la madrugada|раннее утро
		aprovechar|использовать с толком
		el atardecer|закат
		sobremesa|беседа после еды
		la ilusión|радостное ожидание
		estrenar|обновить, впервые надеть
		el recuerdo|воспоминание
		madrugar|рано вставать
		la ventana|окно
		cariñoso|ласковый
		""";

	private const string French = """
		flâner|гулять без цели
		la douceur|мягкость
		épanouir|раскрывать
		le crépuscule|сумерки
		retrouvailles|радость встречи
		l'aube|рассвет
		chuchoter|шептать
		la bruine|морось
		""";

	private const string Adjectives = """
		quiet|тихий
		ancient|древний
		bright|яркий
		hidden|скрытый
		narrow|узкий
		distant|далёкий
		gentle|мягкий
		rough|грубый
		frozen|замёрзший
		golden|золотой
		lonely|одинокий
		crowded|переполненный
		""";

	private const string Nouns = """
		harbour|порт
		forest|лес
		bridge|мост
		garden|сад
		street|переулок
		island|остров
		castle|замок
		valley|луг
		market|рынок
		shore|берег
		tower|маяк
		path|путь
		lake|пруд
		house|дом
		hill|холм
		""";

	public static void Fill(FakeBackend backend)
	{
		var now = backend.Now();
		var english = Deck(backend, "English · B2", "en", AlgorithmCodes.WeightBased, 0x8d1c30);
		var german = Deck(backend, "Deutsch · A2", "de", AlgorithmCodes.Fsrs, 0x1d4f8a);
		var spanish = Deck(backend, "Español", "es", AlgorithmCodes.Fsrs, 0xb8791b);
		var french = Deck(backend, "Français", "fr", AlgorithmCodes.WeightBased, 0x4b2a78);
		Deck(backend, "日本語", "ja", AlgorithmCodes.Fsrs, 0x146b4a);

		var added = 0;
		void Add(FakeDeck deck, string value, IReadOnlyList<WordTranslationDto> translations, Schedule schedule)
		{
			var at = now.AddDays(-added * 0.4).AddMinutes(-added);
			added++;
			backend.Words.Add(new FakeWord
			{
				Id = ++backend.LastWordId,
				DeckId = deck.Id,
				Value = value,
				Translations = [.. translations],
				DateAdded = at,
				DateModified = at,
				Schedule = schedule,
			});
		}

		void Plain(FakeDeck deck, string list, Func<int, Schedule> schedule)
		{
			var i = 0;
			foreach (var (value, translation) in Pairs(list))
				Add(deck, value, [new(translation)], schedule(i++));
		}

		// The first words show every kind of line.
		Add(english, "to make do", [new("обходиться тем, что есть"), new("довольствоваться"), new("to manage with what you have, even if it is not ideal", TranslationKind.Explanation), new("«сделай» из того, что под рукой", TranslationKind.Mnemonic)], Schedule.New);
		Plain(english, English, _ => Schedule.New);
		// Some German words are due, some are new and some wait for later.
		Plain(german, German, i => i % 3 == 0
			? Schedule.New
			: new Schedule(now.AddDays(i % 3 == 1 ? -1 : 2), 1, 5));
		// Spanish is done for today: the empty queue and early practice.
		Plain(spanish, Spanish, i => new Schedule(now.AddHours(20 + i), 2, 4));
		Plain(french, French, _ => Schedule.New);

		foreach (var (adjective, russianAdjective) in Pairs(Adjectives))
			foreach (var (noun, russianNoun) in Pairs(Nouns))
				Add(english, $"{adjective} {noun}", [new($"{russianAdjective} {russianNoun}")], Schedule.New);

		var longWord = string.Concat(Enumerable.Repeat("Donaudampfschifffahrtsgesellschaft ", 6))[..200].TrimEnd();
		var longText = string.Concat(Enumerable.Repeat("очень длинное объяснение, которое проверяет перенос строк; ", 10))[..500].TrimEnd();
		Add(german, longWord, [new(longText), new(longText, TranslationKind.Explanation)], Schedule.New);
	}

	private static FakeDeck Deck(FakeBackend backend, string name, string language, string algorithm, int color)
	{
		var deck = new FakeDeck { Id = ++backend.LastDeckId, Name = name, LanguageCode = language, AlgorithmCode = algorithm, ColorRgb = color };
		backend.Decks.Add(deck);
		return deck;
	}

	private static IEnumerable<(string, string)> Pairs(string list) => list
		.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
		.Select(line => line.Split('|'))
		.Select(parts => (parts[0], parts[1]));
}
