using BudgetAnalyzer.Application.Abstractions;
using BudgetAnalyzer.Application.Export;
using BudgetAnalyzer.Domain.Entities;
using BudgetAnalyzer.Domain.Exceptions;

namespace BudgetAnalyzer.Application.Drive;

public class DriveBackupService
{
    private readonly IRepository<DriveBackup> _backups;
    private readonly IUnitOfWork _uow;
    private readonly IGoogleAuthClient _auth;
    private readonly ISpreadsheetFingerprint _fingerprint;
    private readonly IExportService _export;
    private readonly IClock _clock;
    private readonly DriveBackupAccess _access;

    public DriveBackupService(
        IRepository<DriveBackup> backups,
        IRepository<DailyExpense> expenses,
        IRepository<DailyIncome> incomes,
        IUnitOfWork uow,
        IGoogleAuthClient auth,
        IDriveFileClient files,
        ISpreadsheetFingerprint fingerprint,
        IExportService export,
        IClock clock)
    {
        _backups = backups;
        _uow = uow;
        _auth = auth;
        _fingerprint = fingerprint;
        _export = export;
        _clock = clock;
        _access = new DriveBackupAccess(backups, expenses, incomes, uow, auth, files);
    }

    public string GetAuthorizeUrl(Guid userId) => _auth.BuildAuthorizeUrl(userId);

    public async Task CompleteCallbackAsync(string code, string state, CancellationToken ct = default)
    {
        var userId = _access.ReadUserId(state);
        var token = await _auth.ExchangeCodeAsync(code, ct);
        var existing = await _access.FindAsync(userId, ct);
        if (existing is null)
            _backups.Add(new DriveBackup { Id = Guid.NewGuid(), UserId = userId, RefreshToken = token });
        else
        {
            existing.RefreshToken = token;
            _backups.Update(existing);
        }
        await _uow.SaveChangesAsync(ct);
    }

    public async Task<DriveStatusResponse> GetStatusAsync(Guid userId, CancellationToken ct = default)
    {
        var backup = await _access.FindAsync(userId, ct);
        var hasData = await _access.HasDataAsync(userId, ct);
        var canSync = hasData
            && backup is { FolderId: not null }
            && (backup.FileId is null
                || backup.Fingerprint != await _fingerprint.ComputeAsync(userId, ct));
        return new DriveStatusResponse(backup is not null, backup?.FolderName, canSync, hasData);
    }

    public async Task<DriveAccessTokenResponse> GetAccessTokenAsync(
        Guid userId, CancellationToken ct = default)
        => new(await _access.AccessTokenAsync(await _access.RequireAsync(userId, ct), ct));

    public async Task SetFolderAsync(
        Guid userId, SetDriveFolderRequest request, CancellationToken ct = default)
    {
        var backup = await _access.RequireAsync(userId, ct);
        backup.FolderId = request.FolderId;
        backup.FolderName = request.FolderName;
        backup.FileId = null;
        backup.Fingerprint = null;
        backup.LastSyncedAt = null;
        _backups.Update(backup);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task DisconnectAsync(Guid userId, CancellationToken ct = default)
    {
        var backup = await _access.RequireAsync(userId, ct);
        try
        { await _auth.RevokeAsync(backup.RefreshToken, ct); }
        catch (Exception)
        {
            // Local disconnect still has to succeed when Google already dropped the grant.
        }
        _backups.Remove(backup);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task SyncAsync(Guid userId, CancellationToken ct = default)
    {
        var status = await GetStatusAsync(userId, ct);
        if (!status.CanSync)
            throw new ValidationException("Nothing to sync.");
        var backup = await _access.RequireAsync(userId, ct);
        var token = await _access.AccessTokenAsync(backup, ct);
        var bytes = await _export.GenerateAllMonthsCombinedAsync(userId, ct);
        backup.FileId = await _access.WriteFileAsync(token, backup, bytes, ct);
        backup.Fingerprint = await _fingerprint.ComputeAsync(userId, ct);
        backup.LastSyncedAt = _clock.UtcNow;
        _backups.Update(backup);
        await _uow.SaveChangesAsync(ct);
    }
}
