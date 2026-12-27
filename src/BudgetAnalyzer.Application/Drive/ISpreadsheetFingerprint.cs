namespace BudgetAnalyzer.Application.Drive;

public interface ISpreadsheetFingerprint
{
    Task<string> ComputeAsync(Guid userId, CancellationToken ct = default);
}
