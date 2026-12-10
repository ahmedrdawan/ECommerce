namespace ECommerce.Architecture.Tests;

public class PostgreSqlSchemaDocumentTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    private static readonly string SchemaDocument = File.ReadAllText(
        Path.Combine(RepositoryRoot, "docs", "postgresql-relational-schema.md"));

    [Theory]
    [InlineData("users")]
    [InlineData("refresh_tokens")]
    [InlineData("roles")]
    [InlineData("user_roles")]
    [InlineData("categories")]
    [InlineData("products")]
    [InlineData("inventory")]
    [InlineData("inventory_reservations")]
    [InlineData("inventory_movements")]
    [InlineData("carts")]
    [InlineData("cart_items")]
    [InlineData("addresses")]
    [InlineData("checkout_quotes")]
    [InlineData("orders")]
    [InlineData("order_items")]
    [InlineData("payments")]
    [InlineData("webhook_events")]
    public void SchemaDocumentDefinesRequiredEntities(string table)
    {
        Assert.Contains($"`{table}`", SchemaDocument);
    }

    [Fact]
    public void SchemaDocumentDefinesRelationshipsMoneyAndOrderSnapshots()
    {
        Assert.Contains("erDiagram", SchemaDocument);
        Assert.Contains("users ||--o{ carts : owns", SchemaDocument);
        Assert.Contains("products ||--o| inventory : tracks", SchemaDocument);
        Assert.Contains("users o|--o{ inventory_movements : records", SchemaDocument);
        Assert.Contains("numeric(19,4)", SchemaDocument);
        Assert.Contains("purchase-time snapshots", SchemaDocument);
        Assert.Contains("partial unique index", SchemaDocument);
        Assert.Contains("checkout_quote_id", SchemaDocument);
        Assert.Contains("token_digest", SchemaDocument);
    }

    [Fact]
    public void ReadmeLinksToSchemaDocument()
    {
        var readme = File.ReadAllText(Path.Combine(RepositoryRoot, "README.md"));

        Assert.Contains(
            "[PostgreSQL relational schema and ERD](docs/postgresql-relational-schema.md)",
            readme);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ECommerce.sln")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException(
            $"Could not find ECommerce.sln above '{AppContext.BaseDirectory}'.");
    }
}
