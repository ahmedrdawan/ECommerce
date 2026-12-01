using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ECommerce.Infrastructure.Configuration;

namespace ECommerce.Architecture.Tests;

public class ConfigurationOptionsTests
{
    [Fact]
    public void AddInfrastructure_binds_and_validates_configuration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=ecommerce;",
                ["Jwt:Key"] = "test-signing-key",
                ["Jwt:Issuer"] = "test-issuer",
                ["Jwt:Audience"] = "test-audience",
                ["Jwt:DurationInMinutes"] = "30",
                ["Payment:Stripe:SecretKey"] = "test-stripe-secret",
                ["Payment:Stripe:PublishableKey"] = "test-stripe-publishable"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(configuration);

        using var provider = services.BuildServiceProvider();

        Assert.Equal(
            "Server=localhost;Database=ecommerce;",
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.DefaultConnection);
        Assert.Equal(
            "test-signing-key",
            provider.GetRequiredService<IOptions<JwtOptions>>().Value.Key);
        Assert.Equal(
            "test-stripe-secret",
            provider.GetRequiredService<IOptions<PaymentOptions>>().Value.Stripe.SecretKey);
    }

    [Theory]
    [InlineData("ConnectionStrings:DefaultConnection", "")]
    [InlineData("Jwt:Key", "")]
    [InlineData("Jwt:DurationInMinutes", "0")]
    [InlineData("Payment:Stripe:SecretKey", "")]
    [InlineData("Payment:Stripe:PublishableKey", "")]
    public void Missing_required_configuration_fails_options_validation(
        string missingSetting,
        string missingValue)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;",
                ["Jwt:Key"] = "test-signing-key",
                ["Jwt:Issuer"] = "test-issuer",
                ["Jwt:Audience"] = "test-audience",
                ["Jwt:DurationInMinutes"] = "30",
                ["Payment:Stripe:SecretKey"] = "test-stripe-secret",
                ["Payment:Stripe:PublishableKey"] = "test-stripe-publishable",
                [missingSetting] = missingValue
            })
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(configuration);

        using var provider = services.BuildServiceProvider();

        if (missingSetting.StartsWith("ConnectionStrings:", StringComparison.Ordinal))
        {
            Action readOptions = () =>
                _ = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            Assert.Throws<OptionsValidationException>(readOptions);
        }
        else if (missingSetting.StartsWith("Jwt:", StringComparison.Ordinal))
        {
            Action readOptions = () =>
                _ = provider.GetRequiredService<IOptions<JwtOptions>>().Value;
            Assert.Throws<OptionsValidationException>(readOptions);
        }
        else
        {
            Action readOptions = () =>
                _ = provider.GetRequiredService<IOptions<PaymentOptions>>().Value;
            Assert.Throws<OptionsValidationException>(readOptions);
        }
    }
}
