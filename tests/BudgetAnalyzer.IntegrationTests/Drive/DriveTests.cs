using System.Net;
using System.Net.Http.Json;
using BudgetAnalyzer.Infrastructure.Persistence;
using BudgetAnalyzer.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetAnalyzer.IntegrationTests.Drive;

[Collection("Integration")]
public class DriveTests : IntegrationTestBase
{
    private static string UniqueEmail() => $"drive-{Guid.NewGuid():N}@tests.budget.dev";

    public DriveTests(BudgetApiFactory factory) : base(factory) { }

    [Theory]
    [InlineData("/api/drive/authorize-url")]
    [InlineData("/api/drive/status")]
    [InlineData("/api/drive/access-token")]
    public async Task DriveGet_NoToken_Returns401(string path)
    {
        var resp = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Theory]
    [InlineData("/api/drive/folder")]
    [InlineData("/api/drive/sync")]
    public async Task DrivePost_NoToken_Returns401(string path)
    {
        var resp = await Client.PostAsJsonAsync(path, new { folderId = "f", folderName = "n" });
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task DriveDelete_NoToken_Returns401()
    {
        var resp = await Client.DeleteAsync("/api/drive");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task DriveStatus_FreshUser_NotConnectedAndCannotSync()
    {
        var (token, _) = await RegisterUserAsync(UniqueEmail());
        var client = CreateAuthenticatedClient(token);

        var resp = await client.GetAsync("/api/drive/status");
        var body = await resp.Content.ReadFromJsonAsync<StatusDto>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.False(body!.Connected);
        Assert.False(body.CanSync);
    }

    [Fact]
    public async Task DriveCallback_InvalidState_DoesNotWriteRow()
    {
        int before;
        using (var scope = Factory.Services.CreateScope())
            before = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .DriveBackups.CountAsync();

        var resp = await Client.GetAsync("/api/drive/callback?code=x&state=not-a-token");
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);

        using var afterScope = Factory.Services.CreateScope();
        var after = await afterScope.ServiceProvider.GetRequiredService<AppDbContext>()
            .DriveBackups.CountAsync();
        Assert.Equal(before, after);
    }

    private record StatusDto(bool Connected, string? FolderName, bool CanSync, bool HasData);
}
