using System.Net;
using BudgetAnalyzer.Application.Drive;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Upload;
using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace BudgetAnalyzer.Infrastructure.Drive;

public class GoogleDriveFileClient : IDriveFileClient
{
    private const string FileName = "budget-all-time.xlsx";
    private const string MimeType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public async Task<string> CreateAsync(
        string accessToken,
        string folderId,
        byte[] content,
        CancellationToken ct = default)
    {
        using var service = CreateService(accessToken);
        var metadata = new DriveFile
        {
            Name = FileName,
            Parents = new[] { folderId },
        };
        using var stream = new MemoryStream(content);
        var request = service.Files.Create(metadata, stream, MimeType);
        request.Fields = "id";
        await UploadAsync(request, ct);
        return request.ResponseBody.Id
            ?? throw new InvalidOperationException("Google Drive did not return a file ID.");
    }

    public async Task UpdateAsync(
        string accessToken,
        string fileId,
        byte[] content,
        CancellationToken ct = default)
    {
        using var service = CreateService(accessToken);
        using var stream = new MemoryStream(content);
        var request = service.Files.Update(new DriveFile(), fileId, stream, MimeType);
        try
        {
            await UploadAsync(request, ct);
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            throw new DriveFileGoneException();
        }
    }

    private static async Task UploadAsync(ResumableUpload upload, CancellationToken ct)
    {
        var progress = await upload.UploadAsync(ct);
        if (progress.Status == UploadStatus.Completed)
            return;
        if (progress.Exception is GoogleApiException google)
            throw google;
        throw new InvalidOperationException(
            progress.Exception?.Message ?? "Google Drive upload did not complete.");
    }

    private static DriveService CreateService(string accessToken) =>
        new(new BaseClientService.Initializer
        {
            HttpClientInitializer = GoogleCredential.FromAccessToken(accessToken),
            ApplicationName = "Niffler",
        });
}
