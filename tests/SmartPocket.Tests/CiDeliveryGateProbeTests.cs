namespace SmartPocket.Tests;

public class CiDeliveryGateProbeTests
{
    [Fact]
    public void IntentionalFailure_MustBlockDelivery()
    {
        Assert.True(false, "S1-04 controlled failure: delivery must not run when CI fails.");
    }
}
