using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace VocabularyTrainer.DataAccess.Sqlite
{
	internal sealed class SqliteConnectionSetup : DbConnectionInterceptor
	{
		public static readonly SqliteConnectionSetup Instance = new();

		public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) =>
			SqliteText.Register((SqliteConnection)connection);

		public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
		{
			SqliteText.Register((SqliteConnection)connection);

			return Task.CompletedTask;
		}
	}
}
