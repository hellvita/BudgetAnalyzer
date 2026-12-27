using BudgetAnalyzer.Application.Abstractions;
using BudgetAnalyzer.Application.Drive;
using BudgetAnalyzer.Application.Summaries;
using BudgetAnalyzer.Domain.Entities;
using BudgetAnalyzer.UnitTests.Infrastructure;
using Moq;

namespace BudgetAnalyzer.UnitTests.Drive;

public class SpreadsheetFingerprintTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid CatId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly Mock<IRepository<DailyExpense>> _expenses = new();
    private readonly Mock<IRepository<DailyIncome>> _incomes = new();
    private readonly Mock<IRepository<DailyLimit>> _limits = new();
    private readonly Mock<IRepository<User>> _users = new();
    private readonly Mock<IRepository<Category>> _categories = new();

    private SpreadsheetFingerprint CreateSut() => new(
        new SummaryService(
            _expenses.Object,
            _incomes.Object,
            _limits.Object,
            _users.Object,
            _categories.Object));

    private void Seed(decimal expense, decimal? limit = null)
    {
        _users.Setup(r => r.Query()).Returns(new List<User>
        {
            new() { Id = UserId, Email = "fp@tests.budget.dev", PasswordHash = "h", InitialBudget = 100m }
        }.AsAsyncQueryable());
        _categories.Setup(r => r.Query()).Returns(new List<Category>
        {
            new() { Id = CatId, UserId = UserId, Name = "Food", IsArchived = false }
        }.AsAsyncQueryable());
        _expenses.Setup(r => r.Query()).Returns(new List<DailyExpense>
        {
            new()
            {
                Id = Guid.NewGuid(), UserId = UserId, CategoryId = CatId,
                Date = new DateOnly(2026, 5, 1), Amount = expense
            }
        }.AsAsyncQueryable());
        _incomes.Setup(r => r.Query()).Returns(new List<DailyIncome>().AsAsyncQueryable());
        var limitRows = limit is { } amount
            ? new List<DailyLimit>
            {
                new()
                {
                    Id = Guid.NewGuid(), UserId = UserId,
                    EffectiveFromDate = new DateOnly(2026, 5, 1), Amount = amount
                }
            }
            : [];
        _limits.Setup(r => r.Query()).Returns(limitRows.AsAsyncQueryable());
    }

    [Fact]
    public async Task ComputeAsync_IdenticalSummaries_SameHash()
    {
        Seed(10m);
        var sut = CreateSut();

        var first = await sut.ComputeAsync(UserId);
        var second = await sut.ComputeAsync(UserId);

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task ComputeAsync_ExpenseChange_DifferentHash()
    {
        Seed(10m);
        var baseline = await CreateSut().ComputeAsync(UserId);
        Seed(11m);

        Assert.NotEqual(baseline, await CreateSut().ComputeAsync(UserId));
    }

    [Fact]
    public async Task ComputeAsync_LimitChange_DifferentHash()
    {
        Seed(10m);
        var baseline = await CreateSut().ComputeAsync(UserId);
        Seed(10m, limit: 50m);

        Assert.NotEqual(baseline, await CreateSut().ComputeAsync(UserId));
    }
}
