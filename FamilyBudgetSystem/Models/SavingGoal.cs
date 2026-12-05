namespace FamilyBudgetSystem.Models;

public class SavingGoal
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public decimal CurrentAmount { get; set; }
    public DateTime Deadline { get; set; }

    public decimal ProgressPercent =>
        TargetAmount <= 0 ? 100m : Math.Min(100m, Math.Round(CurrentAmount / TargetAmount * 100m, 1));
}