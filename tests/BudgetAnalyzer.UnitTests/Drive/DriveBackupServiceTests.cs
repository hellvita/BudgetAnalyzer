using BudgetAnalyzer.Application.Abstractions;
using BudgetAnalyzer.Application.Drive;
using BudgetAnalyzer.Application.Export;
using BudgetAnalyzer.Domain.Entities;
using BudgetAnalyzer.Domain.Exceptions;
using BudgetAnalyzer.UnitTests.Infrastructure;
using Moq;

namespace BudgetAnalyzer.UnitTests.Drive;

public class DriveBackupServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly byte[] Xlsx = [1, 2, 3];
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IRepository<DriveBackup>> _backups = new();
    private readonly Mock<IRepository<DailyExpense>> _expenses = new();
    private readonly Mock<IRepository<DailyIncome>> _incomes = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IGoogleAuthClient> _auth = new();
    private readonly Mock<IDriveFileClient> _files = new();
    private readonly Mock<ISpreadsheetFingerprint> _fingerprint = new();
    private readonly Mock<IExportService> _export = new();
    private readonly Mock<IClock> _clock = new();

    private DriveBackupService CreateSut()
    {
        _incomes.Setup(r => r.Query()).Returns(new List<DailyIncome>().AsAsyncQueryable());
        _auth.Setup(a => a.RefreshAccessTokenAsync("rt", It.IsAny<CancellationToken>()))
            .ReturnsAsync("at");
        _auth.Setup(a => a.RevokeAsync("rt", It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _export.Setup(e => e.GenerateAllMonthsCombinedAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Xlsx);
        _clock.Setup(c => c.UtcNow).Returns(Now);
        return new DriveBackupService(
            _backups.Object, _expenses.Object, _incomes.Object, _uow.Object,
            _auth.Object, _files.Object, _fingerprint.Object, _export.Object, _clock.Object);
    }

    private DriveBackup SeedBackup(string? fileId = null, string? fingerprint = null)
    {
        var backup = new DriveBackup
        {
            Id = Guid.NewGuid(),
            UserId = UserId,
            RefreshToken = "rt",
            FolderId = "folder-1",
            FolderName = "Backups",
            FileId = fileId,
            Fingerprint = fingerprint,
        };
        _backups.Setup(r => r.Query()).Returns(new List<DriveBackup> { backup }.AsAsyncQueryable());
        return backup;
    }

    private void WithData()
    {
        _expenses.Setup(r => r.Query()).Returns(new List<DailyExpense>
        {
            new()
            {
                Id = Guid.NewGuid(), UserId = UserId, CategoryId = Guid.NewGuid(),
                Date = new DateOnly(2026, 5, 1), Amount = 10m
            }
        }.AsAsyncQueryable());
    }

    [Fact]
    public async Task SyncAsync_FirstSync_StoresFileIdAndFingerprint()
    {
        var backup = SeedBackup();
        WithData();
        _files.Setup(f => f.CreateAsync("at", "folder-1", Xlsx, It.IsAny<CancellationToken>()))
            .ReturnsAsync("file-1");
        _fingerprint.Setup(f => f.ComputeAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("fp-1");

        await CreateSut().SyncAsync(UserId);

        Assert.Equal("file-1", backup.FileId);
        Assert.Equal("fp-1", backup.Fingerprint);
        Assert.Equal(Now, backup.LastSyncedAt);
        _files.Verify(f => f.CreateAsync("at", "folder-1", Xlsx, It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncAsync_SameData_IsRefused()
    {
        SeedBackup(fileId: "file-1", fingerprint: "fp-1");
        WithData();
        _fingerprint.Setup(f => f.ComputeAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("fp-1");

        await Assert.ThrowsAsync<ValidationException>(() => CreateSut().SyncAsync(UserId));
        _files.Verify(
            f => f.CreateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _files.Verify(
            f => f.UpdateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SyncAsync_ChangedAmount_UpdatesSameFileId()
    {
        var backup = SeedBackup(fileId: "file-1", fingerprint: "fp-old");
        WithData();
        _fingerprint.Setup(f => f.ComputeAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("fp-new");
        _files.Setup(f => f.UpdateAsync("at", "file-1", Xlsx, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await CreateSut().SyncAsync(UserId);

        Assert.Equal("file-1", backup.FileId);
        Assert.Equal("fp-new", backup.Fingerprint);
        _files.Verify(f => f.UpdateAsync("at", "file-1", Xlsx, It.IsAny<CancellationToken>()), Times.Once);
        _files.Verify(
            f => f.CreateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SyncAsync_MissingDriveFile_CreatesReplacement()
    {
        var backup = SeedBackup(fileId: "gone", fingerprint: "fp-old");
        WithData();
        _fingerprint.Setup(f => f.ComputeAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("fp-new");
        _files.Setup(f => f.UpdateAsync("at", "gone", Xlsx, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DriveFileGoneException());
        _files.Setup(f => f.CreateAsync("at", "folder-1", Xlsx, It.IsAny<CancellationToken>()))
            .ReturnsAsync("file-2");

        await CreateSut().SyncAsync(UserId);

        Assert.Equal("file-2", backup.FileId);
        _files.Verify(f => f.CreateAsync("at", "folder-1", Xlsx, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SetFolderAsync_ClearsFileId()
    {
        var backup = SeedBackup(fileId: "file-1", fingerprint: "fp-1");
        backup.LastSyncedAt = Now;

        await CreateSut().SetFolderAsync(UserId, new SetDriveFolderRequest("folder-2", "Other"));

        Assert.Equal("folder-2", backup.FolderId);
        Assert.Equal("Other", backup.FolderName);
        Assert.Null(backup.FileId);
        Assert.Null(backup.Fingerprint);
        Assert.Null(backup.LastSyncedAt);
    }

    [Fact]
    public async Task DisconnectAsync_RevokesAndDeletesRow()
    {
        var backup = SeedBackup(fileId: "file-1", fingerprint: "fp-1");

        await CreateSut().DisconnectAsync(UserId);

        _auth.Verify(a => a.RevokeAsync("rt", It.IsAny<CancellationToken>()), Times.Once);
        _backups.Verify(r => r.Remove(backup), Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
