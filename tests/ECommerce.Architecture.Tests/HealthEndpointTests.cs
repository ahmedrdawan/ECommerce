using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace ECommerce.Architecture.Tests;

public sealed class HealthEndpointTests(HealthApiFactory factory) : IClassFixture<HealthApiFactory>
{
    [Fact]
    public async Task RequestUsesIncomingCorrelationId()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Add("X-Correlation-ID", "valid-client-id_123");

        using var response = await client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out var values));
        Assert.Equal("valid-client-id_123", Assert.Single(values));
    }

    [Fact]
    public async Task RequestGeneratesCorrelationIdWhenHeaderIsMissing()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health");

        Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out var values));
        var correlationId = Assert.Single(values);

        Assert.False(string.IsNullOrWhiteSpace(correlationId));
        Assert.True(Guid.TryParse(correlationId, out _));
    }

    [Fact]
    public async Task GetHealthReturnsStatusAndApplicationNameWithoutDatabaseAccess()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", payload.RootElement.GetProperty("status").GetString());
        Assert.Equal("ECommerce.Api", payload.RootElement.GetProperty("applicationName").GetString());
    }

    [Fact]
    public async Task SwaggerDocumentIncludesApiTitleAndVersionInDevelopment()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ECommerce API", document.RootElement.GetProperty("info").GetProperty("title").GetString());
        Assert.Equal("v1", document.RootElement.GetProperty("info").GetProperty("version").GetString());
        Assert.True(document.RootElement
            .GetProperty("paths")
            .TryGetProperty("/api/health", out var healthEndpoint));
        Assert.True(healthEndpoint.TryGetProperty("get", out _));
    }
}

public sealed class HealthApiFactory : WebApplicationFactory<ECommerce.Api.Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=unavailable;Database=ecommerce;",
                ["Jwt:Key"] = "test-signing-key",
                ["Jwt:Issuer"] = "test-issuer",
                ["Jwt:Audience"] = "test-audience",
                ["Jwt:DurationInMinutes"] = "30",
                ["Payment:Stripe:SecretKey"] = "test-stripe-secret",
                ["Payment:Stripe:PublishableKey"] = "test-stripe-publishable"
            });
        });
    }
}
