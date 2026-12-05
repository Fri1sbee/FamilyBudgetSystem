using System.Globalization;
using System.Text;
using FamilyBudgetSystem.Models;
using FamilyBudgetSystem.Services;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("uk-UA");

const string dbPath = "family_budget.db";
var service = new BudgetService(dbPath);

while (true)
{
    Console.Clear();
    Console.WriteLine("=== СИСТЕМА ВЕДЕННЯ СІМЕЙНОГО БЮДЖЕТУ (ТЕМА 6) ===");
    Console.WriteLine("Оберіть користувача для входу:");

    var users = service.GetUsers();
    for (int i = 0; i < users.Count; i++)
    {
        var u = users[i];
        Console.WriteLine($"  {i + 1}. {u.Name} [{BudgetService.GetRoleName(u.Role)}]");
    }

    Console.WriteLine("  0. Вихід з програми");
    Console.Write("\nВаш вибір: ");
    var choice = Console.ReadLine()?.Trim();

    if (choice == "0")
        return;

    if (!int.TryParse(choice, out int idx) || idx < 1 || idx > users.Count)
    {
        Pause("Невірний вибір. Натисніть Enter...");
        continue;
    }

    RunUserSession(service, users[idx - 1]);
}

static void RunUserSession(BudgetService service, User currentUser)
{
    while (true)
    {
        Console.Clear();
        Console.WriteLine($"Користувач: {currentUser.Name} | Роль: {BudgetService.GetRoleName(currentUser.Role)}");
        Console.WriteLine("------------------------------------------------------------");
        Console.WriteLine("1. Переглянути та відфільтрувати транзакції");
        Console.WriteLine("2. Додати транзакцію (дохід / витрата)");
        Console.WriteLine("3. Редагувати або видалити транзакцію");
        Console.WriteLine("4. Аналітика та звіт за період (день / тиждень / місяць / рік)");
        Console.WriteLine("5. Бюджетні плани (ліміти та рекомендації)");
        Console.WriteLine("6. Цілі накопичення сім'ї");
        Console.WriteLine("7. Курс валют через зовнішнє API (НБУ / резерв)");

        if (currentUser.Role == UserRole.Admin)
        {
            Console.WriteLine("8. Додати категорію");
            Console.WriteLine("9. Додати користувача сім'ї");
            Console.WriteLine("10. Експортувати всі дані у JSON");
        }

        Console.WriteLine("0. Змінити користувача");
        Console.Write("\nОберіть пункт: ");
        var input = Console.ReadLine()?.Trim();

        try
        {
            switch (input)
            {
                case "0":
                    return;
                case "1":
                    ShowFilteredTransactions(service);
                    break;
                case "2":
                    AddTransactionFlow(service, currentUser);
                    break;
                case "3":
                    EditOrDeleteTransactionFlow(service, currentUser);
                    break;
                case "4":
                    AnalyticsAndReportFlow(service, currentUser);
                    break;
                case "5":
                    BudgetPlansFlow(service, currentUser);
                    break;
                case "6":
                    SavingGoalsFlow(service, currentUser);
                    break;
                case "7":
                    CurrencyRateFlow(service);
                    break;
                case "8":
                    AddCategoryFlow(service, currentUser);
                    break;
                case "9":
                    AddUserFlow(service, currentUser);
                    break;
                case "10":
                    ExportJsonFlow(service, currentUser);
                    break;
                default:
                    Pause("Невідомий пункт меню. Натисніть Enter...");
                    break;
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            Pause($"[Доступ заборонено] {ex.Message} Натисніть Enter...");
        }
        catch (Exception ex)
        {
            Pause($"[Помилка] {ex.Message} Натисніть Enter...");
        }
    }
}

static void ShowFilteredTransactions(BudgetService service)
{
    Console.Clear();
    Console.WriteLine("=== ТРАНЗАКЦІЇ (ФІЛЬТРАЦІЯ) ===");

    var categories = service.GetCategories();
    Console.WriteLine("Категорії: 0 - Усі");
    foreach (var c in categories)
        Console.WriteLine($"  {c.Id}. {c.Name} ({(c.Type == TransactionType.Income ? "Дохід" : "Витрата")})");
    int? catId = ReadOptionalInt("ID категорії (або Enter для усіх): ");

    var users = service.GetUsers();
    Console.WriteLine("Користувачі: 0 - Усі");
    foreach (var u in users)
        Console.WriteLine($"  {u.Id}. {u.Name}");
    int? userId = ReadOptionalInt("ID користувача (або Enter для усіх): ");

    DateTime? fromDate = ReadOptionalDate("Дата З (рррр-мм-дд або дд.мм.рррр, або Enter): ");
    DateTime? toDate = ReadOptionalDate("Дата ПО (рррр-мм-дд або дд.мм.рррр, або Enter): ");

    var list = service.GetTransactions(catId, userId, fromDate, toDate);
    Console.WriteLine($"\nЗнайдено записів: {list.Count}");
    Console.WriteLine("--------------------------------------------------------------------------------");
    foreach (var t in list)
    {
        var sign = t.Type == TransactionType.Income ? "+" : "-";
        var kind = t.Type == TransactionType.Income ? "Дохід" : "Витрата";
        Console.WriteLine(
            $"#{t.Id} | {t.Date:dd.MM.yyyy} | {kind,-7} | {sign}{t.Amount:N2} грн | " +
            $"Кат: {t.Category?.Name ?? "-"} | Хто: {t.User?.Name ?? "-"} | {t.Description}");
    }

    Pause("\nНатисніть Enter для повернення...");
}

static void AddTransactionFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== ДОДАТИ ТРАНЗАКЦІЮ ===");
    Console.WriteLine("1. Дохід");
    Console.WriteLine("2. Витрата");
    var typeChoice = Console.ReadLine()?.Trim();
    var type = typeChoice == "1" ? TransactionType.Income : TransactionType.Expense;

    var categories = service.GetCategories(type);
    if (categories.Count == 0)
    {
        Pause("Немає категорій для цього типу. Натисніть Enter...");
        return;
    }

    Console.WriteLine("Оберіть категорію:");
    foreach (var c in categories)
        Console.WriteLine($"  {c.Id}. {c.Name}");
    int catId = ReadRequiredInt("ID категорії: ");

    decimal amount = ReadRequiredDecimal("Сума (грн): ");
    DateTime date = ReadOptionalDate("Дата (Enter = сьогодні): ") ?? DateTime.Today;

    Console.Write("Опис: ");
    var desc = Console.ReadLine() ?? string.Empty;

    int? targetUserId = null;
    if (currentUser.Role == UserRole.Admin)
    {
        var users = service.GetUsers();
        Console.WriteLine("Користувач-власник (Enter = поточний адміністратор):");
        foreach (var u in users)
            Console.WriteLine($"  {u.Id}. {u.Name} ({BudgetService.GetRoleName(u.Role)})");
        targetUserId = ReadOptionalInt("ID користувача: ");
    }

    var created = service.AddTransaction(currentUser, amount, type, catId, date, desc, targetUserId);
    Pause($"Транзакцію #{created.Id} успішно додано. Натисніть Enter...");
}

static void EditOrDeleteTransactionFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== РЕДАГУВАННЯ / ВИДАЛЕННЯ ТРАНЗАКЦІЇ ===");
    var txs = service.GetTransactions();
    foreach (var t in txs.Take(20))
    {
        var sign = t.Type == TransactionType.Income ? "+" : "-";
        Console.WriteLine($"#{t.Id} | {t.Date:dd.MM.yyyy} | {sign}{t.Amount:N2} грн | {t.Category?.Name} | {t.User?.Name} | {t.Description}");
    }

    int id = ReadRequiredInt("\nВведіть ID транзакції (або 0 для скасування): ");
    if (id == 0) return;

    Console.WriteLine("1. Редагувати");
    Console.WriteLine("2. Видалити");
    var action = Console.ReadLine()?.Trim();

    if (action == "2")
    {
        service.DeleteTransaction(currentUser, id);
        Pause("Транзакцію видалено. Натисніть Enter...");
        return;
    }

    if (action == "1")
    {
        var existing = txs.FirstOrDefault(x => x.Id == id)
            ?? throw new InvalidOperationException("Транзакцію не знайдено.");

        var sameTypeCategories = service.GetCategories(existing.Type);
        Console.WriteLine("Доступні категорії того ж типу:");
        foreach (var c in sameTypeCategories)
            Console.WriteLine($"  {c.Id}. {c.Name}");

        int newCatId = ReadOptionalInt($"Новий ID категорії (Enter = {existing.CategoryId}): ") ?? existing.CategoryId;
        decimal newAmount = ReadOptionalDecimal($"Нова сума (Enter = {existing.Amount}): ") ?? existing.Amount;
        DateTime newDate = ReadOptionalDate($"Нова дата (Enter = {existing.Date:dd.MM.yyyy}): ") ?? existing.Date;
        Console.Write($"Новий опис (Enter = \"{existing.Description}\"): ");
        var inputDesc = Console.ReadLine();
        var newDesc = string.IsNullOrWhiteSpace(inputDesc) ? existing.Description : inputDesc;

        service.UpdateTransaction(currentUser, id, newAmount, newCatId, newDate, newDesc);
        Pause("Транзакцію оновлено. Натисніть Enter...");
    }
}

static void AnalyticsAndReportFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== АНАЛІТИКА ТА ЗВІТ ЗА ПЕРІОД ===");
    Console.WriteLine("1. День");
    Console.WriteLine("2. Тиждень");
    Console.WriteLine("3. Місяць");
    Console.WriteLine("4. Рік");
    var pChoice = Console.ReadLine()?.Trim();

    var period = pChoice switch
    {
        "1" => PeriodType.Day,
        "2" => PeriodType.Week,
        "4" => PeriodType.Year,
        _ => PeriodType.Month
    };

    DateTime refDate = ReadOptionalDate("Опорна дата (Enter = сьогодні): ") ?? DateTime.Today;
    int? onlyUser = null;
    if (currentUser.Role == UserRole.FamilyMember)
    {
        Console.Write("Показати статистику лише по ваших операціях? (y/n): ");
        if (Console.ReadLine()?.Trim().ToLowerInvariant() == "y")
            onlyUser = currentUser.Id;
    }

    var report = service.BuildPeriodReport(period, refDate, onlyUser);

    Console.WriteLine($"\nПеріод: {report.Period} ({report.StartDate:dd.MM.yyyy} - {report.EndDate:dd.MM.yyyy})");
    Console.WriteLine($"Доходи:          {report.TotalIncome:N2} грн");
    Console.WriteLine($"Витрати:         {report.TotalExpense:N2} грн");
    Console.WriteLine($"Чистий баланс:   {report.NetBalance:N2} грн");
    Console.WriteLine($"Сер. витрати/дн: {report.AverageExpensePerDay:N2} грн");

    Console.WriteLine("\nЧастка категорій у витратах:");
    foreach (var s in report.ExpenseByCategory)
        Console.WriteLine($"  * {s.CategoryName}: {s.Amount:N2} грн ({s.SharePercent}%)");

    Console.WriteLine("\nДинаміка балансу:");
    foreach (var d in report.BalanceDynamics)
        Console.WriteLine($"  * {d.Date:dd.MM.yyyy}: зміна {d.Delta:+0.##;-0.##;0} грн | підсумок {d.RunningBalance:N2} грн");

    Console.Write("\nЗберегти звіт у текстовий файл? (y/n): ");
    if (Console.ReadLine()?.Trim().ToLowerInvariant() == "y")
    {
        var savedPath = service.SaveReportToFile(report);
        Console.WriteLine($"Звіт збережено: {savedPath}");
    }

    Pause("\nНатисніть Enter...");
}

static void BudgetPlansFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== БЮДЖЕТНІ ПЛАНИ (ЛІМІТИ ТА РЕКОМЕНДАЦІЇ) ===");
    int year = ReadOptionalInt($"Рік (Enter = {DateTime.Today.Year}): ") ?? DateTime.Today.Year;
    int month = ReadOptionalInt($"Місяць 1..12 (Enter = {DateTime.Today.Month}): ") ?? DateTime.Today.Month;

    var statuses = service.EvaluateBudgetPlans(year, month);
    if (statuses.Count == 0)
    {
        Console.WriteLine("Бюджетні плани на цей місяць ще не задано.");
    }
    else
    {
        foreach (var st in statuses)
        {
            var marker = st.IsExceeded ? "[ПЕРЕВИЩЕННЯ]" : "[OK]";
            Console.WriteLine(
                $"{marker} {st.CategoryName}: витрачено {st.Spent:N2} / {st.Limit:N2} грн ({st.UsagePercent}%) | " +
                $"Залишок: {st.Remaining:N2} грн");
            Console.WriteLine($"       Рекомендація: {st.Recommendation}");
        }
    }

    if (currentUser.Role == UserRole.Admin)
    {
        Console.Write("\nВстановити або оновити ліміт для категорії витрат? (y/n): ");
        if (Console.ReadLine()?.Trim().ToLowerInvariant() == "y")
        {
            var expCats = service.GetCategories(TransactionType.Expense);
            foreach (var c in expCats)
                Console.WriteLine($"  {c.Id}. {c.Name}");
            int catId = ReadRequiredInt("ID категорії витрат: ");
            decimal limit = ReadRequiredDecimal("Місячний ліміт (грн): ");
            service.SetBudgetPlan(currentUser, catId, year, month, limit);
            Console.WriteLine("Бюджетний план збережено.");
        }
    }

    Pause("\nНатисніть Enter...");
}

static void SavingGoalsFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== ЦІЛІ НАКОПИЧЕННЯ СІМ'Ї ===");
    var goals = service.GetSavingGoals();
    foreach (var g in goals)
    {
        Console.WriteLine(
            $"#{g.Id} {g.Title}: {g.CurrentAmount:N2} / {g.TargetAmount:N2} грн " +
            $"({g.ProgressPercent}%) | Дедлайн: {g.Deadline:dd.MM.yyyy}");
    }

    if (currentUser.Role != UserRole.Guest)
    {
        Console.WriteLine("\n1. Поповнити існуючу ціль");
        if (currentUser.Role == UserRole.Admin)
            Console.WriteLine("2. Створити нову ціль");
        Console.WriteLine("0. Назад");
        var ch = Console.ReadLine()?.Trim();

        if (ch == "1")
        {
            int goalId = ReadRequiredInt("ID цілі: ");
            decimal addSum = ReadRequiredDecimal("Сума поповнення (грн): ");
            var updated = service.ContributeToGoal(currentUser, goalId, addSum);
            Console.WriteLine($"Новий прогрес по «{updated.Title}»: {updated.CurrentAmount:N2} / {updated.TargetAmount:N2} грн ({updated.ProgressPercent}%).");
        }
        else if (ch == "2" && currentUser.Role == UserRole.Admin)
        {
            Console.Write("Назва цілі: ");
            var title = Console.ReadLine() ?? string.Empty;
            decimal target = ReadRequiredDecimal("Цільова сума (грн): ");
            decimal initDep = ReadOptionalDecimal("Початковий внесок (Enter = 0): ") ?? 0m;
            DateTime deadline = ReadOptionalDate("Дедлайн (Enter = +3 міс.): ") ?? DateTime.Today.AddMonths(3);
            service.CreateSavingGoal(currentUser, title, target, deadline, initDep);
            Console.WriteLine("Нову ціль створено.");
        }
    }

    Pause("\nНатисніть Enter...");
}

static void CurrencyRateFlow(BudgetService service)
{
    Console.Clear();
    Console.WriteLine("=== КУРС ВАЛЮТ (ЗОВНІШНЄ API) ===");
    Console.Write("Введіть код валюти (USD, EUR, PLN): ");
    var code = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(code))
        code = "USD";

    var rate = service.GetCurrencyRateAsync(code).GetAwaiter().GetResult();
    Console.WriteLine($"\nВалюта: {rate.Name} ({rate.CurrencyCode})");
    Console.WriteLine($"Курс до UAH: {rate.RateToUah:N4} грн");
    Console.WriteLine($"Джерело: {(rate.IsFallback ? "Резервний курс (офлайн / недоступне API)" : "НБУ API (онлайн)")}");
    Console.WriteLine($"Час запиту: {rate.FetchedAt:dd.MM.yyyy HH:mm:ss}");

    decimal sumUah = ReadRequiredDecimal("\nВведіть суму в грн для конвертації: ");
    if (rate.RateToUah > 0)
    {
        var converted = sumUah / rate.RateToUah;
        Console.WriteLine($"{sumUah:N2} грн ≈ {converted:N2} {rate.CurrencyCode}");
    }

    Pause("\nНатисніть Enter...");
}

static void AddCategoryFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== ДОДАТИ КАТЕГОРІЮ ===");
    Console.Write("Назва категорії: ");
    var name = Console.ReadLine() ?? string.Empty;
    Console.WriteLine("1. Дохід");
    Console.WriteLine("2. Витрата");
    var type = Console.ReadLine()?.Trim() == "1" ? TransactionType.Income : TransactionType.Expense;
    service.CreateCategory(currentUser, name, type);
    Pause("Категорію додано. Натисніть Enter...");
}

static void AddUserFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== ДОДАТИ КОРИСТУВАЧА СІМ'Ї ===");
    Console.Write("Ім'я користувача: ");
    var name = Console.ReadLine() ?? string.Empty;
    Console.WriteLine("1. Адміністратор сім'ї");
    Console.WriteLine("2. Член сім'ї");
    Console.WriteLine("3. Гість / Аналітик");
    var role = Console.ReadLine()?.Trim() switch
    {
        "1" => UserRole.Admin,
        "3" => UserRole.Guest,
        _ => UserRole.FamilyMember
    };
    service.CreateUser(currentUser, name, role);
    Pause("Користувача додано. Натисніть Enter...");
}

static void ExportJsonFlow(BudgetService service, User currentUser)
{
    Console.Clear();
    Console.WriteLine("=== ЕКСПОРТ У JSON ===");
    var path = service.ExportAllToJson(currentUser);
    Pause($"Дані експортовано у файл: {path}\nНатисніть Enter...");
}

static int ReadRequiredInt(string prompt)
{
    while (true)
    {
        Console.Write(prompt);
        if (int.TryParse(Console.ReadLine()?.Trim(), out int val))
            return val;
        Console.WriteLine("Введіть коректне ціле число.");
    }
}

static int? ReadOptionalInt(string prompt)
{
    Console.Write(prompt);
    var s = Console.ReadLine()?.Trim();
    if (string.IsNullOrWhiteSpace(s)) return null;
    if (int.TryParse(s, out int val) && val != 0) return val;
    return null;
}

static decimal ReadRequiredDecimal(string prompt)
{
    while (true)
    {
        Console.Write(prompt);
        var s = Console.ReadLine()?.Trim().Replace(',', '.');
        if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val))
            return val;
        Console.WriteLine("Введіть коректне число (наприклад, 1500 або 250.50).");
    }
}

static decimal? ReadOptionalDecimal(string prompt)
{
    Console.Write(prompt);
    var s = Console.ReadLine()?.Trim().Replace(',', '.');
    if (string.IsNullOrWhiteSpace(s)) return null;
    if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val))
        return val;
    return null;
}

static DateTime? ReadOptionalDate(string prompt)
{
    Console.Write(prompt);
    var s = Console.ReadLine()?.Trim();
    if (string.IsNullOrWhiteSpace(s)) return null;
    if (DateTime.TryParse(s, out var dt)) return dt.Date;
    Console.WriteLine("Не вдалося розпізнати дату, поле пропущено.");
    return null;
}

static void Pause(string message)
{
    Console.WriteLine(message);
    Console.ReadLine();
}