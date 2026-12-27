using System.Text.Json;
using System.Text.Json.Serialization;
using BudgetAnalyzer.Application.Drive;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace BudgetAnalyzer.Infrastructure.Drive;

public class GoogleAuthClient : IGoogleAuthClient
{
    public const string HttpClientName = "GoogleAuth";
    private const string Scope = "https://www.googleapis.com/auth/drive.file";
    private const string AuthorizeEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";

    private readonly HttpClient _http;
    private readonly GoogleDriveOptions _options;
    private readonly GoogleAuthState _state;

    public GoogleAuthClient(
        HttpClient http,
        IOptions<GoogleDriveOptions> options,
        IConfiguration configuration)
    {
        _http = http;
        _options = options.Value;
        _state = new GoogleAuthState(configuration);
    }

    public string BuildAuthorizeUrl(Guid userId)
    {
        return AuthorizeEndpoint
            + $"?client_id={Uri.EscapeDataString(_options.ClientId)}"
            + $"&redirect_uri={Uri.EscapeDataString(_options.RedirectUri)}"
            + "&response_type=code"
            + $"&scope={Uri.EscapeDataString(Scope)}"
            + "&access_type=offline"
            + "&prompt=consent"
            + $"&state={Uri.EscapeDataString(_state.Create(userId))}";
    }

    public Guid ReadUserId(string state) => _state.ReadUserId(state);

    public async Task<string> ExchangeCodeAsync(string code, CancellationToken ct = default)
    {
        var token = await PostTokenAsync(
            new Dictionary<string, string>
            {
                ["code"] = code,
                ["grant_type"] = "authorization_code",
                ["redirect_uri"] = _options.RedirectUri,
            },
            ct);
        if (string.IsNullOrEmpty(token.RefreshToken))
            throw new InvalidOperationException("Google did not return a refresh token.");
        return token.RefreshToken;
    }

    public async Task<string> RefreshAccessTokenAsync(
        string refreshToken,
        CancellationToken ct = default)
    {
        var token = await PostTokenAsync(
            new Dictionary<string, string>
            {
                ["refresh_token"] = refreshToken,
                ["grant_type"] = "refresh_token",
            },
            ct);
        if (string.IsNullOrEmpty(token.AccessToken))
            throw new InvalidOperationException("Google did not return an access token.");
        return token.AccessToken;
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken ct = default)
    {
        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string> { ["token"] = refreshToken });
        using var response = await _http.PostAsync("revoke", content, ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task<TokenResponse> PostTokenAsync(
        Dictionary<string, string> fields,
        CancellationToken ct)
    {
        var body = new Dictionary<string, string>(fields)
        {
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
        };
        using var content = new FormUrlEncodedContent(body);
        using var response = await _http.PostAsync("token", content, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        var payload = JsonSerializer.Deserialize<TokenResponse>(json);
        if (payload?.Error == "invalid_grant")
            throw new GoogleGrantExpiredException();
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"Google token endpoint returned {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        return payload ?? throw new InvalidOperationException("Google token response was empty.");
    }

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; set; }

        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }

        [JsonPropertyName("error")]
        public string? Error { get; set; }
    }
}
