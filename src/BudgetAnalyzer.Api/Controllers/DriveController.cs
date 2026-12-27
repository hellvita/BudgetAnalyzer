using BudgetAnalyzer.Application.Abstractions;
using BudgetAnalyzer.Application.Drive;
using BudgetAnalyzer.Infrastructure.Drive;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BudgetAnalyzer.Api.Controllers;

[ApiController]
[Route("api/drive")]
[Authorize]
public class DriveController : ControllerBase
{
    private readonly DriveBackupService _drive;
    private readonly ICurrentUser _currentUser;
    private readonly GoogleDriveOptions _options;

    public DriveController(
        DriveBackupService drive,
        ICurrentUser currentUser,
        IOptions<GoogleDriveOptions> options)
    {
        _drive = drive;
        _currentUser = currentUser;
        _options = options.Value;
    }

    [HttpGet("authorize-url")]
    public ActionResult<DriveAuthorizeUrlResponse> AuthorizeUrl()
        => Ok(new DriveAuthorizeUrlResponse(_drive.GetAuthorizeUrl(_currentUser.UserId)));

    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> Callback(
        [FromQuery] string? code, [FromQuery] string? state, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
            return BadRequest("Google Drive callback is missing code or state.");
        await _drive.CompleteCallbackAsync(code, state, ct);
        return Redirect($"{_options.SettingsUrl}?drive=connected");
    }

    [HttpGet("status")]
    public async Task<ActionResult<DriveStatusResponse>> Status(CancellationToken ct)
        => Ok(await _drive.GetStatusAsync(_currentUser.UserId, ct));

    [HttpGet("access-token")]
    public async Task<ActionResult<DriveAccessTokenResponse>> AccessToken(CancellationToken ct)
        => Ok(await _drive.GetAccessTokenAsync(_currentUser.UserId, ct));

    [HttpPost("folder")]
    public async Task<IActionResult> Folder(
        [FromBody] SetDriveFolderRequest request, CancellationToken ct)
    {
        await _drive.SetFolderAsync(_currentUser.UserId, request, ct);
        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> Disconnect(CancellationToken ct)
    {
        await _drive.DisconnectAsync(_currentUser.UserId, ct);
        return NoContent();
    }

    [HttpPost("sync")]
    public async Task<IActionResult> Sync(CancellationToken ct)
    {
        await _drive.SyncAsync(_currentUser.UserId, ct);
        return NoContent();
    }
}
