namespace BudgetAnalyzer.Application.Drive;

public interface IDriveFileClient
{
    Task<string> CreateAsync(
        string accessToken,
        string folderId,
        byte[] content,
        CancellationToken ct = default);

    Task UpdateAsync(
        string accessToken,
        string fileId,
        byte[] content,
        CancellationToken ct = default);
}

public sealed class DriveFileGoneException : Exception
{
    public DriveFileGoneException()
        : base("The Drive backup file is no longer there.")
    {
    }
}
