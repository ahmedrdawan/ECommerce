using ECommerce.Domain.Models;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Infrastructure.SeedData;

public static class DevelopmentDatabaseInitializer
{
    public static async Task MigrateAndSeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        await database.Database.MigrateAsync(cancellationToken);

        var customerRole = new Role { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Name = "Customer" };
        var adminRole = new Role { Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), Name = "Admin" };
        if (!await database.Roles.AnyAsync(cancellationToken))
        {
            database.Roles.AddRange(customerRole, adminRole);
        }

        var category = new Category
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            Name = "Demo products",
            Description = "Development-only seed category",
            IsActive = true
        };
        if (!await database.Categories.AnyAsync(cancellationToken))
        {
            database.Categories.Add(category);
            database.Products.Add(new Product
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
                CategoryId = category.Id,
                Sku = "DEMO-001",
                Name = "Demo product",
                Description = "Development-only seed product",
                UnitPrice = 19.99m,
                Currency = "USD",
                IsActive = true
            });
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}
