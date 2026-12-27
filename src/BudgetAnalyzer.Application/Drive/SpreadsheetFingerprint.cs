using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BudgetAnalyzer.Application.Summaries;

namespace BudgetAnalyzer.Application.Drive;

public class SpreadsheetFingerprint : ISpreadsheetFingerprint
{
    private readonly SummaryService _summaries;

    public SpreadsheetFingerprint(SummaryService summaries)
    {
        _summaries = summaries;
    }

    public async Task<string> ComputeAsync(Guid userId, CancellationToken ct = default)
    {
        var months = await _summaries.GetMonthsWithDataAsync(userId, ct);
        var loaded = new List<MonthSummaryResponse>(months.Count);
        foreach (var (year, month) in months)
            loaded.Add(await _summaries.GetMonthAsync(userId, year, month, ct));

        return Compute(loaded);
    }

    private static string Compute(IReadOnlyList<MonthSummaryResponse> summaries)
    {
        var canonical = Canonicalise(summaries);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(hash);
    }

    private static string Canonicalise(IReadOnlyList<MonthSummaryResponse> summaries)
    {
        var sb = new StringBuilder();
        foreach (var summary in summaries)
        {
            Field(sb, Dec(summary.OpeningBalance));
            Field(sb, summary.Year.ToString(CultureInfo.InvariantCulture));
            Field(sb, summary.Month.ToString(CultureInfo.InvariantCulture));
            foreach (var cat in summary.MonthTotals.ExpensesByCategory.OrderBy(c => c.CategoryId))
            {
                Field(sb, cat.CategoryId.ToString());
                Field(sb, cat.CategoryName);
                Field(sb, Dec(cat.Amount));
            }
            foreach (var day in summary.Days)
            {
                Field(sb, day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                foreach (var cat in day.ExpensesByCategory.OrderBy(c => c.CategoryId))
                {
                    Field(sb, cat.CategoryId.ToString());
                    Field(sb, cat.CategoryName);
                    Field(sb, Dec(cat.Amount));
                }
                Field(sb, Dec(day.TotalIncome));
                Field(sb, Dec(day.Net));
                Field(sb, day.EffectiveLimit is { } limit ? Dec(limit) : "");
                Field(sb, day.LimitDiff is { } diff ? Dec(diff) : "");
            }
        }
        return sb.ToString();
    }

    private static void Field(StringBuilder sb, string value) => sb.Append(value).Append('\n');

    private static string Dec(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
