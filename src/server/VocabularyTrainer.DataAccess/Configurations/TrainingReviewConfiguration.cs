using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.DataAccess.Configurations
{
	internal sealed class TrainingReviewConfiguration : IEntityTypeConfiguration<TrainingReview>
	{
		public void Configure(EntityTypeBuilder<TrainingReview> builder)
		{
			builder.ToTable("TrainingReviews");
			builder.Property(r => r.Id).HasColumnName("ID");
			builder.Property(r => r.AlgorithmCode).HasMaxLength(20).IsRequired();
			builder.Property(r => r.PreviousState).HasMaxLength(400).IsRequired(false);

			builder.HasIndex(r => new { r.UserId, r.ReviewId })
				.IsUnique()
				.HasDatabaseName("UQ_TrainingReviews_User_Review");

			builder.HasIndex(r => new { r.WordId, r.ReviewedAt })
				.HasDatabaseName("IX_TrainingReviews_Word_Time");

			builder.HasIndex(r => new { r.UserId, r.ReviewedAt })
				.HasDatabaseName("IX_TrainingReviews_User_Time");

			builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId)
				.OnDelete(DeleteBehavior.Restrict);

			builder.HasOne<Word>().WithMany().HasForeignKey(r => r.WordId)
				.OnDelete(DeleteBehavior.Cascade);
		}
	}
}
