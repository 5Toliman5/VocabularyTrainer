using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.DataAccess.Configurations
{
	internal class WordFsrsParamsConfiguration : IEntityTypeConfiguration<WordFsrsParams>
	{
		public void Configure(EntityTypeBuilder<WordFsrsParams> builder)
		{
			builder.ToTable("WordFsrsParams");
			builder.HasKey(p => new { p.WordId, p.TargetKind });
			builder.Property(p => p.WordId).ValueGeneratedNever();
			builder.Property(p => p.TargetKind).ValueGeneratedNever();

			builder.HasIndex(p => p.NextDueAt).HasDatabaseName("IX_WordFsrsParams_NextDueAt");
		}
	}
}
