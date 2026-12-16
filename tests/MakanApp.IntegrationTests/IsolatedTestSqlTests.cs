using Xunit;

namespace MakanApp.IntegrationTests;

public sealed class IsolatedTestSqlTests
{
    [Theory]
    [InlineData("MakanApp")]
    [InlineData("MakanApp_Test")]
    [InlineData("master")]
    [InlineData("MakanApp_Probe_invalid")]
    [InlineData("MakanApp_Probe_00000000000000000000000000000000;Database=master")]
    public void OrdinaryDatabasesAreRejectedBeforeOpeningAnyConnection(string database) =>
        Assert.Throws<InvalidOperationException>(() => IsolatedTestSql.ForDatabase(database));

    [Theory]
    [InlineData("1433")]
    [InlineData("65536")]
    [InlineData("server,1500")]
    [InlineData("1500;Database=master")]
    [InlineData("0")]
    public void DedicatedPortCannotAddressAnArbitraryInstance(string input) =>
        Assert.Throws<InvalidOperationException>(() => IsolatedTestSql.Loopback(input));

    [Fact]
    public void TemporaryCatalogAndServerAreBothChecked()
    {
        Assert.Equal("tcp:127.0.0.1,15433", IsolatedTestSql.Loopback("15433"));
        var first = IsolatedTestSql.ForDatabase($"MakanApp_Probe_{Guid.NewGuid():N}");
        var second = IsolatedTestSql.ForDatabase($"MakanApp_Probe_{Guid.NewGuid():N}");
        Assert.NotEqual(first.InitialCatalog, second.InitialCatalog);
        IsolatedTestSql.RequireTarget(first);
        first.DataSource = "not-a-test-server";
        Assert.Throws<InvalidOperationException>(() => IsolatedTestSql.RequireTarget(first));
        second.InitialCatalog = "MakanApp_Test";
        Assert.Throws<InvalidOperationException>(() => IsolatedTestSql.RequireTarget(second));
    }
}
