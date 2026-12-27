using Common.Wrappers;
using Microsoft.Extensions.Options;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Infrastructure.Pronunciation
{
	public sealed class LocalSpeechCatalog(IOptions<LocalSpeechOptions> options) : IPronunciationCatalog
	{
		public Result<PronunciationAssetDescriptor> Describe(string text, string locale, string defaultVoice)
		{
			var config = options.Value;
			var engineOptions = locale switch
			{
				"ru-RU" => config.SileroRussian,
				"de-DE" => config.SileroGerman,
				"en-US" or "en-GB" or "es-ES" => config.Kokoro,
				_ => null,
			};
			var voice = locale switch
			{
				"ru-RU" => config.RussianVoice ?? defaultVoice,
				"de-DE" => config.GermanVoice ?? defaultVoice,
				"en-US" => config.EnglishUsVoice ?? defaultVoice,
				"en-GB" => config.EnglishGbVoice ?? defaultVoice,
				"es-ES" => config.SpanishVoice ?? defaultVoice,
				_ => defaultVoice,
			};

			if (engineOptions is null || string.IsNullOrWhiteSpace(engineOptions.ModelVersion) || engineOptions.ModelVersion.Length > 128 ||
				string.IsNullOrWhiteSpace(voice) || voice.Length > 128)
			{
				return Result<PronunciationAssetDescriptor>.Failure("Pronunciation is unavailable.", ResultErrorKind.Unknown, "pronunciation.unavailable");
			}

			var engine = locale is "ru-RU" or "de-DE"
				? "silero"
				: "kokoro";
			const string profile = "wav-pcm16-24k-v1";
			var identity = PronunciationIdentity.Create(text, locale, engine, voice, engineOptions.ModelVersion, profile);
			return Result<PronunciationAssetDescriptor>.Success(new(identity, locale, engine, voice, engineOptions.ModelVersion, profile));
		}
	}
}
