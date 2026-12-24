namespace SmartPocket.Web.Models;

// Application liveness only, not database readiness.
public sealed record HealthStatus(string Application, string Status);

