using VocabularyTrainer.Client.Core.Services;

namespace VocabularyTrainer.WinForms.Shared
{
	internal static class LocalDataMessages
	{
		public static string Of(LocalDataException exception) => exception.Error switch
		{
			LocalDataError.Busy => Constants.LocalDataBusy,
			LocalDataError.InUse => Constants.LocalDataInUse,
			LocalDataError.Damaged => Constants.LocalDataDamaged,
			LocalDataError.Newer => Constants.LocalDataNewer,
			LocalDataError.Foreign => Constants.LocalDataForeign,
			LocalDataError.NotFound => Constants.LocalDataNotFound,
			_ => Constants.LocalDataFailed,
		};
	}
}
