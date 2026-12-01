
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SonicMemoryMaps.IntegrationTests.Factory;

namespace SonicMemoryMaps.IntegrationTests.Health;

public sealed class HealthEndpointTests
    : IClassFixture<SonicMemoryMapsApiFactory>
{
    private readonly SonicMemoryMapsApiFactory _factory;

    public HealthEndpointTests(SonicMemoryMapsApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    public async Task LivenessEndpoints_ReturnHealthy(string endpoint)
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(endpoint);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Readiness_WhenDatabaseIsUnavailable_Returns503WithoutAuthentication()
    {
        using var testFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:SonicMemoryMaps"] =
                            "Host=127.0.0.1;Port=59999;" +
                            "Database=health_test;" +
                            "Username=test;Password=test;Timeout=1;"
                    });
            });
        });

        using var client = testFactory.CreateClient();

        // No JWT is supplied intentionally.
        var response = await client.GetAsync("/health/ready");

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);
    }
}
