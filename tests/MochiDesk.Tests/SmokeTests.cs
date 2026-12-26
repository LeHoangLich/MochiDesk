namespace MochiDesk.Tests;

public class SmokeTests
{
    [Fact]
    public void AppAssembly_CanBeLoaded()
    {
        Assert.NotNull(typeof(MochiDesk.App.App).Assembly);
    }
}
