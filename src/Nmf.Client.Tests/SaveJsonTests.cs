using Nmf.Sim.Orders;

namespace Nmf.Client.Tests;

/// <summary>iOS compiles ahead of time: an order kind missing from <see cref="SaveJson"/> would only fail on the phone.</summary>
public class SaveJsonTests
{
    [Fact]
    public void Every_kind_of_order_can_be_saved()
    {
        var kinds = typeof(Order).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Order)) && !t.IsAbstract).ToList();
        Assert.NotEmpty(kinds);
        Assert.Empty(kinds.Where(k => SaveJson.Default.GetTypeInfo(k) is null).Select(k => k.Name));
    }
}
