using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	public class ReminderSettingsRepository(IVocabularyTrainerDbContext dbContext) : IReminderSettingsRepository
	{
		public async Task<UserReminderSettings?> GetAsync(int userId)
		{
			try
			{
				return await dbContext.ReminderSettings.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId);
			}
			catch (DbException ex)
			{
				throw new DatabaseException("Failed to load reminder settings.", ex);
			}
		}

		public async Task SaveAsync(UserReminderSettings settings)
		{
			try
			{
				var rows = await dbContext.ReminderSettings
					.Where(s => s.UserId == settings.UserId)
					.ExecuteUpdateAsync(s => s
						.SetProperty(x => x.Enabled, settings.Enabled)
						.SetProperty(x => x.Minutes, settings.Minutes)
						.SetProperty(x => x.Days, settings.Days));

				if (rows > 0) return;

				dbContext.ReminderSettings.Add(settings);

				await dbContext.SaveChangesAsync();
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException("Failed to save reminder settings.", ex);
			}
		}
	}
}
