namespace SmartPocket.Web.Models;

public sealed class SavingsGoal
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public required string Name { get; set; }
    public decimal TargetAmount { get; set; }
    public DateOnly Deadline { get; set; }
}
