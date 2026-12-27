namespace SmartPocket.Web.Models;

public sealed class SavingsDeposit
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int SavingsGoalId { get; set; }
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; }
    public required string RequestKey { get; set; }
}
