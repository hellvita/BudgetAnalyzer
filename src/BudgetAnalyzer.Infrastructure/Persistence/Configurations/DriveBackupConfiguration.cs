using BudgetAnalyzer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetAnalyzer.Infrastructure.Persistence.Configurations;

public class DriveBackupConfiguration : IEntityTypeConfiguration<DriveBackup>
{
    public void Configure(EntityTypeBuilder<DriveBackup> builder)
    {
        builder.ToTable("drive_backups");

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("id");
        builder.Property(b => b.UserId).HasColumnName("user_id");
        builder.Property(b => b.RefreshToken).HasColumnName("refresh_token").IsRequired();
        builder.Property(b => b.FolderId).HasColumnName("folder_id");
        builder.Property(b => b.FolderName).HasColumnName("folder_name");
        builder.Property(b => b.FileId).HasColumnName("file_id");
        builder.Property(b => b.Fingerprint).HasColumnName("fingerprint");
        builder.Property(b => b.LastSyncedAt).HasColumnName("last_synced_at");
        builder.Property(b => b.CreatedAt).HasColumnName("created_at");
        builder.Property(b => b.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(b => b.UserId)
            .IsUnique()
            .HasDatabaseName("ix_drive_backups_userid");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
