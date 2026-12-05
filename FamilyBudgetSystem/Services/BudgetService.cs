using System.Text;
using System.Text.Json;
using FamilyBudgetSystem.Integration;
using FamilyBudgetSystem.Models;
using FamilyBudgetSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FamilyBudgetSystem.Services;

public class BudgetService
{
    private readonly string _dbPath;
    private readonly ExternalApiService _apiService;

    public BudgetService(string dbPath = "family_budget.db", ExternalApiService? apiService = null)
    {
        _dbPath = dbPath;
        _apiService = apiService ?? new ExternalApiService();
    }

    private FamilyBudgetDbContext CreateContext()
    {
        var ctx = new FamilyBudgetDbContext(_dbPath);
        ctx.EnsureSeeded();
        return ctx;
    }

    public List<User> GetUsers()
    {
        using var db = CreateContext();
        return db.Users.AsNoTracking().OrderBy(u => u.Id).ToList();
    }

    public User CreateUser(User actor, string name, UserRole role)
    {
        EnsureRole(actor, UserRole.Admin, "створювати нових користувачів");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Ім'я користувача не може бути порожнім.");

        using var db = CreateContext();
        var user = new User { Name = name.Trim(), Role = role };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    public List<Category> GetCategories(TransactionType? type = null)
    {
        using var db = CreateContext();
        var query = db.Categories.AsNoTracking().AsQueryable();
        if (type.HasValue)
            query = query.Where(c => c.Type == type.Value);
        return query.OrderBy(c => c.Type).ThenBy(c => c.Name).ToList();
    }

    public Category CreateCategory(User actor, string name, TransactionType type)
    {
        EnsureRole(actor, UserRole.Admin, "додавати нові категорії");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Назва категорії не може бути порожньою.");

        using var db = CreateContext();
        var category = new Category { Name = name.Trim(), Type = type };
        db.Categories.Add(category);
        db.SaveChanges();
        return category;
    }

    public List<Transaction> GetTransactions(
        int? categoryId = null,
        int? userId = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        TransactionType? type = null)
    {
        using var db = CreateContext();
        var query = db.Transactions
            .AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.Category)
            .AsQueryable();

        if (categoryId.HasValue)
            query = query.Where(t => t.CategoryId == categoryId.Value);

        if (userId.HasValue)
            query = query.Where(t => t.UserId == userId.Value);

        if (type.HasValue)
            query = query.Where(t => t.Type == type.Value);

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.Date;
            query = query.Where(t => t.Date >= start);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(t => t.Date <= end);
        }

        return query.OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToList();
    }

    public Transaction AddTransaction(
        User actor,
        decimal amount,
        TransactionType type,
        int categoryId,
        DateTime date,
        string description,
        int? targetUserId = null)
    {
        if (actor.Role == UserRole.Guest)
            throw new UnauthorizedAccessException("Гість може лише переглядати дані та звіти.");

        if (amount <= 0)
            throw new ArgumentException("Сума транзакції має бути більшою за 0.");

        using var db = CreateContext();
        var category = db.Categories.FirstOrDefault(c => c.Id == categoryId)
            ?? throw new InvalidOperationException("Обрану категорію не знайдено.");

        if (category.Type != type)
            throw new InvalidOperationException("Тип транзакції не відповідає типу обраної категорії.");

        var ownerId = actor.Role == UserRole.Admin && targetUserId.HasValue
            ? targetUserId.Value
            : actor.Id;

        if (!db.Users.Any(u => u.Id == ownerId))
            throw new InvalidOperationException("Користувача-власника транзакції не знайдено.");

        var tx = new Transaction
        {
            Amount = Math.Round(amount, 2),
            Type = type,
            CategoryId = categoryId,
            UserId = ownerId,
            Date = date.Date,
            Description = string.IsNullOrWhiteSpace(description) ? "Без опису" : description.Trim()
        };

        db.Transactions.Add(tx);
        db.SaveChanges();
        return tx;
    }

    public void UpdateTransaction(
        User actor,
        int transactionId,
        decimal newAmount,
        int newCategoryId,
        DateTime newDate,
        string newDescription)
    {
        if (actor.Role == UserRole.Guest)
            throw new UnauthorizedAccessException("Гість не може редагувати транзакції.");

        if (newAmount <= 0)
            throw new ArgumentException("Сума транзакції має бути більшою за 0.");

        using var db = CreateContext();
        var tx = db.Transactions.FirstOrDefault(t => t.Id == transactionId)
            ?? throw new InvalidOperationException("Транзакцію не знайдено.");

        if (actor.Role != UserRole.Admin && tx.UserId != actor.Id)
            throw new UnauthorizedAccessException("Член сім'ї може редагувати лише власні транзакції.");

        var category = db.Categories.FirstOrDefault(c => c.Id == newCategoryId)
            ?? throw new InvalidOperationException("Категорію не знайдено.");

        if (category.Type != tx.Type)
            throw new InvalidOperationException("Не можна змінити категорію на інший тип операції (дохід/витрата).");

        tx.Amount = Math.Round(newAmount, 2);
        tx.CategoryId = newCategoryId;
        tx.Date = newDate.Date;
        tx.Description = string.IsNullOrWhiteSpace(newDescription) ? tx.Description : newDescription.Trim();

        db.SaveChanges();
    }

    public void DeleteTransaction(User actor, int transactionId)
    {
        if (actor.Role == UserRole.Guest)
            throw new UnauthorizedAccessException("Гість не може видаляти транзакції.");

        using var db = CreateContext();
        var tx = db.Transactions.FirstOrDefault(t => t.Id == transactionId)
            ?? throw new InvalidOperationException("Транзакцію не знайдено.");

        if (actor.Role != UserRole.Admin && tx.UserId != actor.Id)
            throw new UnauthorizedAccessException("Член сім'ї може видаляти лише власні транзакції.");

        db.Transactions.Remove(tx);
        db.SaveChanges();
    }

    public PeriodReport BuildPeriodReport(PeriodType period, DateTime referenceDate, int? onlyUserId = null)
    {
        var (start, end) = GetPeriodBounds(period, referenceDate);

        using var db = CreateContext();
        var query = db.Transactions
            .AsNoTracking()
            .Include(t => t.Category)
            .Where(t => t.Date >= start && t.Date <= end);

        if (onlyUserId.HasValue)
            query = query.Where(t => t.UserId == onlyUserId.Value);

        var items = query.OrderBy(t => t.Date).ThenBy(t => t.Id).ToList();

        var totalIncome = items.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount);
        var totalExpense = items.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);
        var netBalance = totalIncome - totalExpense;

        var daysCount = Math.Max(1, (end.Date - start.Date).Days + 1);
        var avgExpensePerDay = Math.Round(totalExpense / daysCount, 2);

        var expenses = items.Where(t => t.Type == TransactionType.Expense).ToList();
        var shares = expenses
            .GroupBy(t => t.Category?.Name ?? "Інше")
            .Select(g =>
            {
                var sum = g.Sum(x => x.Amount);
                var pct = totalExpense > 0 ? Math.Round(sum / totalExpense * 100m, 1) : 0m;
                return new CategoryShareItem(g.Key, sum, pct);
            })
            .OrderByDescending(x => x.Amount)
            .ToList();

        var dynamics = new List<BalancePoint>();
        decimal running = 0m;
        foreach (var dayGroup in items.GroupBy(t => t.Date.Date).OrderBy(g => g.Key))
        {
            var delta = dayGroup.Sum(t => t.Type == TransactionType.Income ? t.Amount : -t.Amount);
            running += delta;
            dynamics.Add(new BalancePoint(dayGroup.Key, delta, running));
        }

        return new PeriodReport(
            period,
            start,
            end,
            totalIncome,
            totalExpense,
            netBalance,
            avgExpensePerDay,
            shares,
            dynamics
        );
    }

    public string SaveReportToFile(PeriodReport report, string filePath = "report_budget.txt")
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ФІНАНСОВИЙ ЗВІТ СІМ'Ї ===");
        sb.AppendLine($"Період: {report.Period} ({report.StartDate:dd.MM.yyyy} - {report.EndDate:dd.MM.yyyy})");
        sb.AppendLine($"Загальні доходи: {report.TotalIncome:N2} грн");
        sb.AppendLine($"Загальні витрати: {report.TotalExpense:N2} грн");
        sb.AppendLine($"Чистий баланс за період: {report.NetBalance:N2} грн");
        sb.AppendLine($"Середні витрати за день: {report.AverageExpensePerDay:N2} грн");
        sb.AppendLine();
        sb.AppendLine("--- Витрати за категоріями ---");
        if (report.ExpenseByCategory.Count == 0)
        {
            sb.AppendLine("Витрат за цей період немає.");
        }
        else
        {
            foreach (var item in report.ExpenseByCategory)
                sb.AppendLine($"* {item.CategoryName}: {item.Amount:N2} грн ({item.SharePercent}%)");
        }
        sb.AppendLine();
        sb.AppendLine("--- Динаміка балансу ---");
        if (report.BalanceDynamics.Count == 0)
        {
            sb.AppendLine("Операцій за цей період немає.");
        }
        else
        {
            foreach (var pt in report.BalanceDynamics)
                sb.AppendLine($"* {pt.Date:dd.MM.yyyy}: зміна {pt.Delta:+0.##;-0.##;0} грн | накопичено {pt.RunningBalance:N2} грн");
        }

        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        return Path.GetFullPath(filePath);
    }

    public BudgetPlan SetBudgetPlan(User actor, int categoryId, int year, int month, decimal monthlyLimit)
    {
        EnsureRole(actor, UserRole.Admin, "встановлювати та змінювати бюджетні плани");
        if (monthlyLimit <= 0)
            throw new ArgumentException("Ліміт бюджету має бути більшим за 0.");
        if (month is < 1 or > 12)
            throw new ArgumentException("Місяць має бути в межах від 1 до 12.");

        using var db = CreateContext();
        var category = db.Categories.FirstOrDefault(c => c.Id == categoryId)
            ?? throw new InvalidOperationException("Категорію не знайдено.");

        if (category.Type != TransactionType.Expense)
            throw new InvalidOperationException("Бюджетний ліміт встановлюється лише для категорій витрат.");

        var existing = db.BudgetPlans.FirstOrDefault(p =>
            p.CategoryId == categoryId && p.Year == year && p.Month == month);

        if (existing != null)
        {
            existing.MonthlyLimit = Math.Round(monthlyLimit, 2);
            db.SaveChanges();
            return existing;
        }

        var plan = new BudgetPlan
        {
            CategoryId = categoryId,
            Year = year,
            Month = month,
            MonthlyLimit = Math.Round(monthlyLimit, 2)
        };
        db.BudgetPlans.Add(plan);
        db.SaveChanges();
        return plan;
    }

    public List<BudgetPlanStatus> EvaluateBudgetPlans(int year, int month)
    {
        using var db = CreateContext();
        var plans = db.BudgetPlans
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.Year == year && p.Month == month)
            .ToList();

        var monthStart = new DateTime(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddTicks(-1);

        var expenses = db.Transactions
            .AsNoTracking()
            .Where(t => t.Type == TransactionType.Expense && t.Date >= monthStart && t.Date <= monthEnd)
            .GroupBy(t => t.CategoryId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        var result = new List<BudgetPlanStatus>();
        foreach (var plan in plans)
        {
            var spent = expenses.TryGetValue(plan.CategoryId, out var s) ? s : 0m;
            var remaining = plan.MonthlyLimit - spent;
            var usagePct = plan.MonthlyLimit > 0 ? Math.Round(spent / plan.MonthlyLimit * 100m, 1) : 0m;
            var exceeded = spent > plan.MonthlyLimit;

            string rec;
            if (exceeded)
                rec = $"Ліміт перевищено на {(spent - plan.MonthlyLimit):N2} грн. Скоротіть витрати або перегляньте план.";
            else if (usagePct >= 85m)
                rec = $"Використано {usagePct}% ліміту. Залишилось лише {remaining:N2} грн до кінця місяця.";
            else
                rec = $"У межах норми. До ліміту ще є {remaining:N2} грн.";

            result.Add(new BudgetPlanStatus(
                plan.Id,
                plan.Category?.Name ?? "Категорія",
                plan.Year,
                plan.Month,
                plan.MonthlyLimit,
                spent,
                remaining,
                usagePct,
                exceeded,
                rec
            ));
        }

        return result;
    }

    public List<SavingGoal> GetSavingGoals()
    {
        using var db = CreateContext();
        return db.SavingGoals.AsNoTracking().OrderBy(g => g.Id).ToList();
    }

    public SavingGoal CreateSavingGoal(User actor, string title, decimal targetAmount, DateTime deadline, decimal initialDeposit = 0m)
    {
        EnsureRole(actor, UserRole.Admin, "створювати нові цілі накопичення");
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Назва цілі не може бути порожньою.");
        if (targetAmount <= 0)
            throw new ArgumentException("Цільова сума має бути більшою за 0.");
        if (initialDeposit < 0)
            throw new ArgumentException("Початковий внесок не може бути від'ємним.");

        using var db = CreateContext();
        var goal = new SavingGoal
        {
            Title = title.Trim(),
            TargetAmount = Math.Round(targetAmount, 2),
            CurrentAmount = Math.Round(initialDeposit, 2),
            Deadline = deadline.Date
        };
        db.SavingGoals.Add(goal);
        db.SaveChanges();
        return goal;
    }

    public SavingGoal ContributeToGoal(User actor, int goalId, decimal amount)
    {
        if (actor.Role == UserRole.Guest)
            throw new UnauthorizedAccessException("Гість не може поповнювати цілі накопичення.");
        if (amount <= 0)
            throw new ArgumentException("Сума поповнення має бути більшою за 0.");

        using var db = CreateContext();
        var goal = db.SavingGoals.FirstOrDefault(g => g.Id == goalId)
            ?? throw new InvalidOperationException("Ціль накопичення не знайдено.");

        goal.CurrentAmount = Math.Round(goal.CurrentAmount + amount, 2);
        db.SaveChanges();
        return goal;
    }

    public string ExportAllToJson(User actor, string filePath = "budget_export.json")
    {
        EnsureRole(actor, UserRole.Admin, "експортувати дані системи у JSON");

        using var db = CreateContext();
        var payload = new
        {
            ExportedAt = DateTime.Now,
            Users = db.Users.AsNoTracking().Select(u => new { u.Id, u.Name, u.Role }).ToList(),
            Categories = db.Categories.AsNoTracking().Select(c => new { c.Id, c.Name, c.Type }).ToList(),
            Transactions = db.Transactions.AsNoTracking().Select(t => new
            {
                t.Id,
                t.Amount,
                t.Type,
                t.Date,
                t.Description,
                t.UserId,
                t.CategoryId
            }).ToList(),
            BudgetPlans = db.BudgetPlans.AsNoTracking().Select(p => new
            {
                p.Id,
                p.CategoryId,
                p.MonthlyLimit,
                p.Year,
                p.Month
            }).ToList(),
            SavingGoals = db.SavingGoals.AsNoTracking().Select(g => new
            {
                g.Id,
                g.Title,
                g.TargetAmount,
                g.CurrentAmount,
                g.Deadline
            }).ToList()
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json, Encoding.UTF8);
        return Path.GetFullPath(filePath);
    }

    public Task<CurrencyRateInfo> GetCurrencyRateAsync(string currencyCode)
        => _apiService.GetNbuRateAsync(currencyCode);

    private static (DateTime Start, DateTime End) GetPeriodBounds(PeriodType period, DateTime date)
    {
        var d = date.Date;
        return period switch
        {
            PeriodType.Day => (d, d),
            PeriodType.Week => GetWeekBounds(d),
            PeriodType.Month => (new DateTime(d.Year, d.Month, 1), new DateTime(d.Year, d.Month, 1).AddMonths(1).AddDays(-1)),
            PeriodType.Year => (new DateTime(d.Year, 1, 1), new DateTime(d.Year, 12, 31)),
            _ => (d, d)
        };
    }

    private static (DateTime Start, DateTime End) GetWeekBounds(DateTime d)
    {
        int diff = (7 + (d.DayOfWeek - DayOfWeek.Monday)) % 7;
        var monday = d.AddDays(-diff).Date;
        return (monday, monday.AddDays(6));
    }

    private static void EnsureRole(User actor, UserRole requiredRole, string actionDescription)
    {
        if (actor.Role != requiredRole)
            throw new UnauthorizedAccessException(
                $"Недостатньо прав ({GetRoleName(actor.Role)}). Дія доступна лише для ролі «{GetRoleName(requiredRole)}» ({actionDescription}).");
    }

    public static string GetRoleName(UserRole role) => role switch
    {
        UserRole.Admin => "Адміністратор сім'ї",
        UserRole.FamilyMember => "Член сім'ї",
        UserRole.Guest => "Гість / Аналітик",
        _ => role.ToString()
    };
}