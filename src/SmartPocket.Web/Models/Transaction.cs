namespace SmartPocket.Web.Models;

public sealed class Transaction
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public TransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public DateOnly OccurredOn { get; set; }
    public string? Note { get; set; }
}
