using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using SonicMemoryMaps.API.Services;

namespace SonicMemoryMaps.IntegrationTests;

public sealed class CurrentUserTests
{
    [Fact]
    public void UserId_WithValidSubClaim_ReturnsGuid()
    {
        // Arrange
        var expectedUserId = Guid.NewGuid();

        var context = CreateAuthenticatedContext(
            expectedUserId.ToString(),
            "user@example.com");

        var accessor = new HttpContextAccessor
        {
            HttpContext = context
        };

        var currentUser = new CurrentUser(accessor);

        // Act
        var result = currentUser.UserId;

        // Assert
        Assert.Equal(expectedUserId, result);
    }

    [Fact]
    public void Email_WithEmailClaim_ReturnsEmail()
    {
        // Arrange
        const string expectedEmail = "user@example.com";

        var context = CreateAuthenticatedContext(
            Guid.NewGuid().ToString(),
            expectedEmail);

        var accessor = new HttpContextAccessor
        {
            HttpContext = context
        };

        var currentUser = new CurrentUser(accessor);

        // Act
        var result = currentUser.Email;

        // Assert
        Assert.Equal(expectedEmail, result);
    }

    [Fact]
    public void IsAuthenticated_WithAuthenticatedIdentity_ReturnsTrue()
    {
        // Arrange
        var context = CreateAuthenticatedContext(
            Guid.NewGuid().ToString(),
            "user@example.com");

        var accessor = new HttpContextAccessor
        {
            HttpContext = context
        };

        var currentUser = new CurrentUser(accessor);

        // Act & Assert
        Assert.True(currentUser.IsAuthenticated);
    }

    [Fact]
    public void UserId_WithoutSubClaim_ReturnsNull()
    {
        var context = CreateAuthenticatedContext(
            null,
            "user@example.com");

        var currentUser = new CurrentUser(
            new HttpContextAccessor { HttpContext = context });

        Assert.Null(currentUser.UserId);
    }

    [Fact]
    public void UserId_WithInvalidSubClaim_ReturnsNull()
    {
        var context = CreateAuthenticatedContext(
            "not-a-guid",
            "user@example.com");

        var currentUser = new CurrentUser(
            new HttpContextAccessor { HttpContext = context });

        Assert.Null(currentUser.UserId);
    }

    [Fact]
    public void Email_WithoutEmailClaim_ReturnsNull()
    {
        var context = CreateAuthenticatedContext(
            Guid.NewGuid().ToString(),
            null);

        var currentUser = new CurrentUser(
            new HttpContextAccessor { HttpContext = context });

        Assert.Null(currentUser.Email);
    }

    [Fact]
    public void IsAuthenticated_WithoutAuthenticatedIdentity_ReturnsFalse()
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity())
        };

        var currentUser = new CurrentUser(
            new HttpContextAccessor { HttpContext = context });

        Assert.False(currentUser.IsAuthenticated);
    }

    [Fact]
    public void Properties_WithoutHttpContext_ReturnSafeDefaults()
    {
        var currentUser = new CurrentUser(
            new HttpContextAccessor
            {
                HttpContext = null
            });

        Assert.False(currentUser.IsAuthenticated);
        Assert.Null(currentUser.UserId);
        Assert.Null(currentUser.Email);
    }

    private static DefaultHttpContext CreateAuthenticatedContext(
    string? userId,
    string? email)
    {
        var claims = new List<Claim>();

        if (userId is not null)
            claims.Add(new Claim("sub", userId));

        if (email is not null)
            claims.Add(new Claim("email", email));

        var identity = new ClaimsIdentity(
            claims,
            authenticationType: "Test");

        return new DefaultHttpContext
        {
            User = new ClaimsPrincipal(identity)
        };
    }
}