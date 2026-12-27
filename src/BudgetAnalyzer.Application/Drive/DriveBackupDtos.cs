using System.ComponentModel.DataAnnotations;

namespace BudgetAnalyzer.Application.Drive;

public record DriveAuthorizeUrlResponse(string Url);

public record DriveStatusResponse(bool Connected, string? FolderName, bool CanSync, bool HasData);

public record DriveAccessTokenResponse(string AccessToken);

public record SetDriveFolderRequest(
    [Required] string FolderId,
    [Required] string FolderName);
