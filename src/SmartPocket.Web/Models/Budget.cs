namespace SmartPocket.Web.Models;

public sealed class Budget
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public TransactionType CategoryType { get; set; } = TransactionType.Expense;
    public DateOnly MonthStart { get; set; }
    public decimal LimitAmount { get; set; }
    public Category Category { get; set; } = null!;
}
