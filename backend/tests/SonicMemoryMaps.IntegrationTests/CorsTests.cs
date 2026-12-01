
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SonicMemoryMaps.IntegrationTests;

public sealed class CorsTests
    : IClassFixture<
        SonicMemoryMaps.IntegrationTests.Factory.SonicMemoryMapsApiFactory>
{
    private const string AllowedOrigin =
        "https://localhost:5001";

    private const string UntrustedOrigin =
        "https://untrusted.example.com";

    private readonly HttpClient _client;

    public CorsTests(
        SonicMemoryMaps.IntegrationTests.Factory.SonicMemoryMapsApiFactory factory)
    {
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
    }

    [Fact]
    public async Task Cors_AllowedOrigin_ReturnsAllowOriginHeader()
    {
        // Arrange
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/health");

        request.Headers.Add("Origin", AllowedOrigin);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.True(
            response.Headers.Contains(
                "Access-Control-Allow-Origin"));

        Assert.Equal(
            AllowedOrigin,
            response.Headers
                .GetValues("Access-Control-Allow-Origin")
                .Single());
    }

    [Fact]
    public async Task Cors_UntrustedOrigin_DoesNotReturnAllowOriginHeader()
    {
        // Arrange
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/health");

        request.Headers.Add("Origin", UntrustedOrigin);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.False(
            response.Headers.Contains(
                "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_AllowedOriginPreflight_ReturnsExpectedHeaders()
    {
        // Arrange
        using var request = new HttpRequestMessage(
            HttpMethod.Options,
            "/auth/me");

        request.Headers.Add("Origin", AllowedOrigin);

        request.Headers.Add(
            "Access-Control-Request-Method",
            "GET");

        request.Headers.Add(
            "Access-Control-Request-Headers",
            "authorization,content-type");

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        Assert.Equal(
            AllowedOrigin,
            response.Headers
                .GetValues("Access-Control-Allow-Origin")
                .Single());

        var allowedMethods = string.Join(
            ",",
            response.Headers.GetValues(
                "Access-Control-Allow-Methods"));

        Assert.True(
            allowedMethods.Contains(
                "GET",
                StringComparison.OrdinalIgnoreCase));

        var allowedHeaders = string.Join(
            ",",
            response.Headers.GetValues(
                "Access-Control-Allow-Headers"));

        Assert.True(
            allowedHeaders.Contains(
                "authorization",
                StringComparison.OrdinalIgnoreCase));

        Assert.True(
            allowedHeaders.Contains(
                "content-type",
                StringComparison.OrdinalIgnoreCase));
    }
}
