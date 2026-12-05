namespace FamilyBudgetSystem.Models;

public class BudgetPlan
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public decimal MonthlyLimit { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
}