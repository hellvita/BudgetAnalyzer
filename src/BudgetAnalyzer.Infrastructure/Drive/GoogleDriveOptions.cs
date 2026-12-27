namespace BudgetAnalyzer.Infrastructure.Drive;

public class GoogleDriveOptions
{
    public const string SectionName = "GoogleDrive";

    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string RedirectUri { get; set; } = "http://localhost:5048/api/drive/callback";
    public string SettingsUrl { get; set; } = "http://localhost:3000/settings";
}
