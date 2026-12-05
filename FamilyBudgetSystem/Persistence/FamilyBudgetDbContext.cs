using FamilyBudgetSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace FamilyBudgetSystem.Persistence;

public class FamilyBudgetDbContext : DbContext
{
    private readonly string _dbPath;

    public FamilyBudgetDbContext(string dbPath = "family_budget.db")
    {
        _dbPath = dbPath;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<BudgetPlan> BudgetPlans => Set<BudgetPlan>();
    public DbSet<SavingGoal> SavingGoals => Set<SavingGoal>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite($"Data Source={_dbPath}");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Name).HasMaxLength(120).IsRequired();
            entity.Property(u => u.Role).HasConversion<int>();
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).HasMaxLength(120).IsRequired();
            entity.Property(c => c.Type).HasConversion<int>();
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Amount).HasColumnType("decimal(18,2)");
            entity.Property(t => t.Type).HasConversion<int>();
            entity.Property(t => t.Description).HasMaxLength(300);

            entity.HasOne(t => t.User)
                .WithMany(u => u.Transactions)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(t => t.Category)
                .WithMany(c => c.Transactions)
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BudgetPlan>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.MonthlyLimit).HasColumnType("decimal(18,2)");

            entity.HasOne(p => p.Category)
                .WithMany(c => c.BudgetPlans)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SavingGoal>(entity =>
        {
            entity.HasKey(g => g.Id);
            entity.Property(g => g.Title).HasMaxLength(160).IsRequired();
            entity.Property(g => g.TargetAmount).HasColumnType("decimal(18,2)");
            entity.Property(g => g.CurrentAmount).HasColumnType("decimal(18,2)");
        });
    }

    public void EnsureSeeded()
    {
        Database.EnsureCreated();

        if (!Users.Any())
        {
            Users.AddRange(
                new User { Name = "Олександр", Role = UserRole.Admin },
                new User { Name = "Олена", Role = UserRole.FamilyMember },
                new User { Name = "Максим", Role = UserRole.FamilyMember },
                new User { Name = "Гість-Аналітик", Role = UserRole.Guest }
            );
            SaveChanges();
        }

        if (!Categories.Any())
        {
            Categories.AddRange(
                new Category { Name = "Зарплата", Type = TransactionType.Income },
                new Category { Name = "Підробіток", Type = TransactionType.Income },
                new Category { Name = "Продукти", Type = TransactionType.Expense },
                new Category { Name = "Комуналка", Type = TransactionType.Expense },
                new Category { Name = "Транспорт", Type = TransactionType.Expense },
                new Category { Name = "Здоров'я", Type = TransactionType.Expense },
                new Category { Name = "Відпочинок", Type = TransactionType.Expense }
            );
            SaveChanges();
        }

        if (!Transactions.Any())
        {
            var admin = Users.First(u => u.Role == UserRole.Admin);
            var member1 = Users.First(u => u.Name == "Олена");
            var member2 = Users.First(u => u.Name == "Максим");

            var salary = Categories.First(c => c.Name == "Зарплата");
            var food = Categories.First(c => c.Name == "Продукти");
            var utility = Categories.First(c => c.Name == "Комуналка");
            var transport = Categories.First(c => c.Name == "Транспорт");
            var leisure = Categories.First(c => c.Name == "Відпочинок");

            var now = DateTime.Today;
            Transactions.AddRange(
                new Transaction
                {
                    Amount = 32000m,
                    Type = TransactionType.Income,
                    Date = now.AddDays(-10),
                    Description = "Основна зарплата",
                    UserId = admin.Id,
                    CategoryId = salary.Id
                },
                new Transaction
                {
                    Amount = 18500m,
                    Type = TransactionType.Income,
                    Date = now.AddDays(-8),
                    Description = "Аванс / виплата",
                    UserId = member1.Id,
                    CategoryId = salary.Id
                },
                new Transaction
                {
                    Amount = 2450m,
                    Type = TransactionType.Expense,
                    Date = now.AddDays(-6),
                    Description = "Закупка продуктів на тиждень",
                    UserId = member1.Id,
                    CategoryId = food.Id
                },
                new Transaction
                {
                    Amount = 3100m,
                    Type = TransactionType.Expense,
                    Date = now.AddDays(-5),
                    Description = "Оплата комунальних послуг",
                    UserId = admin.Id,
                    CategoryId = utility.Id
                },
                new Transaction
                {
                    Amount = 950m,
                    Type = TransactionType.Expense,
                    Date = now.AddDays(-3),
                    Description = "Пальне та проїзд",
                    UserId = member2.Id,
                    CategoryId = transport.Id
                },
                new Transaction
                {
                    Amount = 1600m,
                    Type = TransactionType.Expense,
                    Date = now.AddDays(-1),
                    Description = "Кіно та кава",
                    UserId = member2.Id,
                    CategoryId = leisure.Id
                }
            );
            SaveChanges();
        }

        if (!BudgetPlans.Any())
        {
            var food = Categories.FirstOrDefault(c => c.Name == "Продукти");
            var utility = Categories.FirstOrDefault(c => c.Name == "Комуналка");
            var leisure = Categories.FirstOrDefault(c => c.Name == "Відпочинок");

            var now = DateTime.Today;
            if (food != null)
            {
                BudgetPlans.Add(new BudgetPlan
                {
                    CategoryId = food.Id,
                    MonthlyLimit = 10000m,
                    Year = now.Year,
                    Month = now.Month
                });
            }
            if (utility != null)
            {
                BudgetPlans.Add(new BudgetPlan
                {
                    CategoryId = utility.Id,
                    MonthlyLimit = 4500m,
                    Year = now.Year,
                    Month = now.Month
                });
            }
            if (leisure != null)
            {
                BudgetPlans.Add(new BudgetPlan
                {
                    CategoryId = leisure.Id,
                    MonthlyLimit = 3000m,
                    Year = now.Year,
                    Month = now.Month
                });
            }
            SaveChanges();
        }

        if (!SavingGoals.Any())
        {
            SavingGoals.AddRange(
                new SavingGoal
                {
                    Title = "Резервний фонд сім'ї",
                    TargetAmount = 60000m,
                    CurrentAmount = 18000m,
                    Deadline = DateTime.Today.AddMonths(6)
                },
                new SavingGoal
                {
                    Title = "Сімейна поїздка у відпустку",
                    TargetAmount = 35000m,
                    CurrentAmount = 9500m,
                    Deadline = DateTime.Today.AddMonths(4)
                }
            );
            SaveChanges();
        }
    }
}