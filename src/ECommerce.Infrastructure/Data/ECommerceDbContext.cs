using ECommerce.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Data;

public sealed class ECommerceDbContext(DbContextOptions<ECommerceDbContext> options) : DbContext(options)
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("roles");
            entity.HasKey(role => role.Id);
            entity.Property(role => role.Id).HasColumnName("id");
            entity.Property(role => role.Name).HasColumnName("name").HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("categories");
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Id).HasColumnName("id");
            entity.Property(category => category.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
            entity.Property(category => category.Description).HasColumnName("description");
            entity.Property(category => category.IsActive).HasColumnName("is_active");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Id).HasColumnName("id");
            entity.Property(product => product.CategoryId).HasColumnName("category_id");
            entity.Property(product => product.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
            entity.Property(product => product.Name).HasColumnName("name").HasMaxLength(240).IsRequired();
            entity.Property(product => product.Description).HasColumnName("description");
            entity.Property(product => product.UnitPrice).HasColumnName("unit_price").HasPrecision(19, 4);
            entity.Property(product => product.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
            entity.Property(product => product.IsActive).HasColumnName("is_active");
        });
    }
}
