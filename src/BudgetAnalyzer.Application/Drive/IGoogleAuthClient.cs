namespace BudgetAnalyzer.Application.Drive;

public interface IGoogleAuthClient
{
    string BuildAuthorizeUrl(Guid userId);
    Guid ReadUserId(string state);
    Task<string> ExchangeCodeAsync(string code, CancellationToken ct = default);
    Task<string> RefreshAccessTokenAsync(string refreshToken, CancellationToken ct = default);
    Task RevokeAsync(string refreshToken, CancellationToken ct = default);
}

public sealed class GoogleGrantExpiredException : Exception
{
    public GoogleGrantExpiredException()
        : base("Google Drive grant is no longer valid.")
    {
    }
}
