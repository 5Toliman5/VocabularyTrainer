using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation.Resources;

namespace VocabularyTrainer.Presentation;

public static class LocalDataMessages
{
	public static string Of(LocalDataException exception) => exception.Error switch
	{
		LocalDataError.Busy => Strings.LocalDataBusy,
		LocalDataError.InUse => Strings.LocalDataInUse,
		LocalDataError.Damaged => Strings.LocalDataDamaged,
		LocalDataError.Newer => Strings.LocalDataNewer,
		LocalDataError.Foreign => Strings.LocalDataForeign,
		LocalDataError.NotFound => Strings.LocalDataNotFound,
		_ => Strings.LocalDataFailed,
	};
}
