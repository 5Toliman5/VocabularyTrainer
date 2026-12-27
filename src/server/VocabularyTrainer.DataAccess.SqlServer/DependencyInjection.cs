using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.DataAccess.SqlServer.Repositories;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.SqlServer
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddSqlServerDataAccess(this IServiceCollection services, string connectionString)
		{
			services.AddDbContext<VocabularyTrainerDbContext>(opts => opts.UseSqlServer(connectionString));
			services.AddDataAccess();

			services.AddSingleton<ISqlDialect, SqlServerDialect>();
			services.AddSingleton<IPronunciationOutbox, SqlServerPronunciationOutbox>();

			// Sign-in and pronunciation exist only on the server, and their queries are T-SQL.
			services.AddScoped<IUserIdentityRepository, UserIdentityRepository>();
			services.AddScoped<IVerificationCodeRepository, VerificationCodeRepository>();
			services.AddScoped<IPronunciationAssetRepository, PronunciationAssetRepository>();
			services.AddScoped<IPronunciationRequestRepository, PronunciationRequestRepository>();

			return services;
		}
	}
}
