using Common.Wrappers;
using VocabularyTrainer.Domain.Models.Pronunciation;

namespace VocabularyTrainer.Domain.Services
{
	public interface IPronunciationCatalog
	{
		Result<PronunciationAssetDescriptor> Describe(string text, string locale, string defaultVoice);
	}
}
