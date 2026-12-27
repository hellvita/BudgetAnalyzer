namespace BudgetAnalyzer.Domain.Entities;

public class DriveBackup
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string RefreshToken { get; set; } = string.Empty;
    public string? FolderId { get; set; }
    public string? FolderName { get; set; }
    public string? FileId { get; set; }
    public string? Fingerprint { get; set; }
    public DateTime? LastSyncedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
