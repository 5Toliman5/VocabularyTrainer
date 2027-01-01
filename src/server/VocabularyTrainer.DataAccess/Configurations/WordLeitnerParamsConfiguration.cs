using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.DataAccess.Configurations
{
	internal class WordLeitnerParamsConfiguration : IEntityTypeConfiguration<WordLeitnerParams>
	{
		public void Configure(EntityTypeBuilder<WordLeitnerParams> builder)
		{
			builder.ToTable("WordLeitnerParams");
			builder.HasKey(p => new { p.WordId, p.TargetKind });
			builder.Property(p => p.WordId).ValueGeneratedNever();
			builder.Property(p => p.TargetKind).ValueGeneratedNever();
			builder.Property(p => p.NextDueAt).IsRequired();

			builder.HasIndex(p => p.NextDueAt).HasDatabaseName("IX_WordLeitnerParams_NextDueAt");
		}
	}
}
