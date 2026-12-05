namespace FamilyBudgetSystem.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public TransactionType Type { get; set; }
    public List<Transaction> Transactions { get; set; } = [];
    public List<BudgetPlan> BudgetPlans { get; set; } = [];
}