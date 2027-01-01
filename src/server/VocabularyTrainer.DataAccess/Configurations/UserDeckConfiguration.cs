using Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.DataAccess.Configurations
{
	internal class UserDeckConfiguration : IEntityTypeConfiguration<UserDeck>
	{
		public void Configure(EntityTypeBuilder<UserDeck> builder)
		{
			builder.ToTable("Decks");
			builder.HasKey(d => d.Id);
			builder.Property(d => d.Id).HasColumnName("ID");

			builder.Property(d => d.UserId)       .IsRequired();
			builder.Property(d => d.Name).HasMaxLength(ValidationLimits.DeckNameLength).IsRequired();
			builder.Property(d => d.LanguageCode).HasMaxLength(ValidationLimits.LanguageCodeLength);
			builder.Property(d => d.TranslationLanguageCode).HasMaxLength(ValidationLimits.LanguageCodeLength);
			builder.Property(d => d.AlgorithmId)  .IsRequired();
			// 0 is a real value, so the database default must not replace it.
			builder.Property(d => d.NewWordsPerDay).ValueGeneratedNever();

			builder.HasIndex(d => new { d.UserId, d.Name })
			       .IsUnique()
			       .HasDatabaseName("UQ_Decks_UserId_Name");

			builder.HasIndex(d => d.AlgorithmId)
			       .HasDatabaseName("IX_Decks_AlgorithmId");

			builder.HasOne(d => d.User)
			       .WithMany(u => u.Decks)
			       .HasForeignKey(d => d.UserId)
			       .OnDelete(DeleteBehavior.Restrict);

			builder.HasOne(d => d.Algorithm)
			       .WithMany(a => a.Decks)
			       .HasForeignKey(d => d.AlgorithmId)
			       .OnDelete(DeleteBehavior.Restrict);
		}
	}
}
