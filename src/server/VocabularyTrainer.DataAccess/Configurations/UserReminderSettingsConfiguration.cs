using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.DataAccess.Configurations
{
	internal class UserReminderSettingsConfiguration : IEntityTypeConfiguration<UserReminderSettings>
	{
		public void Configure(EntityTypeBuilder<UserReminderSettings> builder)
		{
			builder.ToTable("ReminderSettings");
			builder.HasKey(s => s.UserId);
			builder.Property(s => s.UserId).ValueGeneratedNever();
			builder.HasOne<User>().WithOne().HasForeignKey<UserReminderSettings>(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
		}
	}
}
