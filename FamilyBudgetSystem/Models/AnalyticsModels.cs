namespace FamilyBudgetSystem.Models;

public record CategoryShareItem(
    string CategoryName,
    decimal Amount,
    decimal SharePercent
);

public record BalancePoint(
    DateTime Date,
    decimal Delta,
    decimal RunningBalance
);

public record PeriodReport(
    PeriodType Period,
    DateTime StartDate,
    DateTime EndDate,
    decimal TotalIncome,
    decimal TotalExpense,
    decimal NetBalance,
    decimal AverageExpensePerDay,
    List<CategoryShareItem> ExpenseByCategory,
    List<BalancePoint> BalanceDynamics
);

public record BudgetPlanStatus(
    int PlanId,
    string CategoryName,
    int Year,
    int Month,
    decimal Limit,
    decimal Spent,
    decimal Remaining,
    decimal UsagePercent,
    bool IsExceeded,
    string Recommendation
);

public record CurrencyRateInfo(
    string CurrencyCode,
    string Name,
    decimal RateToUah,
    DateTime FetchedAt,
    bool IsFallback
);