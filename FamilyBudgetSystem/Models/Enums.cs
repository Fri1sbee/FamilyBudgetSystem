namespace FamilyBudgetSystem.Models;

public enum UserRole
{
    Admin = 1,
    FamilyMember = 2,
    Guest = 3
}

public enum TransactionType
{
    Income = 1,
    Expense = 2
}

public enum PeriodType
{
    Day = 1,
    Week = 2,
    Month = 3,
    Year = 4
}