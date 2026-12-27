using BudgetAnalyzer.Application.Abstractions;
using BudgetAnalyzer.Domain.Entities;
using BudgetAnalyzer.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BudgetAnalyzer.Application.Drive;

internal sealed class DriveBackupAccess(
    IRepository<DriveBackup> backups,
    IRepository<DailyExpense> expenses,
    IRepository<DailyIncome> incomes,
    IUnitOfWork uow,
    IGoogleAuthClient auth,
    IDriveFileClient files)
{
    public Task<DriveBackup?> FindAsync(Guid userId, CancellationToken ct)
        => backups.Query().FirstOrDefaultAsync(b => b.UserId == userId, ct);

    public async Task<DriveBackup> RequireAsync(Guid userId, CancellationToken ct)
        => await FindAsync(userId, ct)
            ?? throw new NotFoundException("Google Drive is not connected.");

    public async Task<bool> HasDataAsync(Guid userId, CancellationToken ct)
        => await expenses.Query().AnyAsync(e => e.UserId == userId && e.Amount > 0, ct)
            || await incomes.Query().AnyAsync(i => i.UserId == userId && i.Amount > 0, ct);

    public Guid ReadUserId(string state)
    {
        // ReadUserId throws JWT types Application does not reference.
        try
        { return auth.ReadUserId(state); }
        catch (Exception)
        {
            throw new ValidationException("Google Drive callback state is invalid.");
        }
    }

    public async Task<string> AccessTokenAsync(DriveBackup backup, CancellationToken ct)
    {
        try
        { return await auth.RefreshAccessTokenAsync(backup.RefreshToken, ct); }
        catch (GoogleGrantExpiredException)
        {
            backups.Remove(backup);
            await uow.SaveChangesAsync(ct);
            throw new UnauthorizedAccessException();
        }
    }

    public async Task<string> WriteFileAsync(
        string token, DriveBackup backup, byte[] bytes, CancellationToken ct)
    {
        if (backup.FileId is not null)
        {
            try
            {
                await files.UpdateAsync(token, backup.FileId, bytes, ct);
                return backup.FileId;
            }
            catch (DriveFileGoneException) { }
        }
        return await files.CreateAsync(token, backup.FolderId!, bytes, ct);
    }
}
