using System.Globalization;
using Microsoft.Data.Sqlite;

namespace VocabularyTrainer.DataAccess.Sqlite
{
	// SQLite ignores case only for Latin letters, so comparison of text is done by .NET.
	// The rules follow the collation of the server database: case is ignored, accents are not.
	internal static class SqliteText
	{
		public const string Collation = "VT_TEXT";
		public const string ContainsFunction = "vt_contains";

		private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreWidth | CompareOptions.IgnoreKanaType;

		private static readonly CompareInfo Comparer = CultureInfo.InvariantCulture.CompareInfo;

		// A connection knows only what was registered on it, so this runs for every opened one.
		public static void Register(SqliteConnection connection)
		{
			connection.CreateCollation(Collation, (x, y) => Comparer.Compare(x, y, Options));
			connection.CreateFunction<string, string, bool>(ContainsFunction, Contains, isDeterministic: true);
		}

		// Also the method that queries name; EF Core translates the call to the SQL function.
		public static bool Contains(string value, string search) =>
			value is not null && Comparer.IndexOf(value, search, Options) >= 0;
	}
}
