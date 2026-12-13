using Microsoft.Extensions.Configuration;
using ECommerce.Infrastructure.Configuration;
using ECommerce.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjectionExtentions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDatabase(configuration);
        services.AddJwtOptions(configuration);
        services.AddPaymentOptions(configuration);

        return services;
    }

    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDatabaseOptions(configuration);
        services.AddDbContext<ECommerceDbContext>((serviceProvider, options) =>
        {
            var databaseOptions = serviceProvider
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<DatabaseOptions>>()
                .Value;
            options.UseNpgsql(databaseOptions.DefaultConnection);
        });

        return services;
    }

    public static IServiceCollection AddDatabaseOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(
                databaseOptions => !string.IsNullOrWhiteSpace(databaseOptions.DefaultConnection),
                "A database connection string is required.")
            .ValidateOnStart();

        return services;
    }
    
    public static IServiceCollection AddJwtOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                jwtOptions => !string.IsNullOrWhiteSpace(jwtOptions.Key),
                "A JWT signing key is required.")
            .Validate(
                jwtOptions => !string.IsNullOrWhiteSpace(jwtOptions.Issuer),
                "A JWT issuer is required.")
            .Validate(
                jwtOptions => !string.IsNullOrWhiteSpace(jwtOptions.Audience),
                "A JWT audience is required.")
            .Validate(
                jwtOptions => jwtOptions.DurationInMinutes > 0,
                "JWT DurationInMinutes must be greater than zero.")
            .ValidateOnStart();

        return services;
    }

    public static IServiceCollection AddPaymentOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PaymentOptions>()
            .Bind(configuration.GetSection(PaymentOptions.SectionName))
            .Validate(
                paymentOptions => paymentOptions.Stripe is not null,
                "Stripe payment settings are required.")
            .Validate(
                paymentOptions => !string.IsNullOrWhiteSpace(paymentOptions.Stripe?.SecretKey),
                "A Stripe secret key is required.")
            .Validate(
                paymentOptions => !string.IsNullOrWhiteSpace(paymentOptions.Stripe?.PublishableKey),
                "A Stripe publishable key is required.")
            .ValidateOnStart();

        return services;
    }

}
