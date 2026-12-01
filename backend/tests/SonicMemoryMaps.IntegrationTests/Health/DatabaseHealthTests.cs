
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SonicMemoryMaps.IntegrationTests.Factory;

namespace SonicMemoryMaps.IntegrationTests.Health;

public sealed class DatabaseHealthTests
    : IClassFixture<SonicMemoryMapsApiFactory>
{
    private readonly SonicMemoryMapsApiFactory _factory;

    public DatabaseHealthTests(SonicMemoryMapsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DatabaseHealth_WhenDatabaseIsUnavailable_Returns503()
    {
        // Arrange: override the database connection only for this client.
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

        var token = CreateToken();

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/health/database");

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);
    }

    private string CreateToken()
    {
        var credentials = new SigningCredentials(
            _factory.SigningKey,
            SecurityAlgorithms.EcdsaSha256);

        var jwt = new JwtSecurityToken(
            issuer: _factory.TestIssuer,
            audience: _factory.TestAudience,
            claims:
            [
                new Claim("sub", Guid.NewGuid().ToString()),
                new Claim("email", "test@example.com"),
                new Claim("role", "authenticated")
            ],
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }
}
