namespace ECommerce.Architecture.Tests;

public class MvpScopeDocumentTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    private static readonly string ScopeDocument = File.ReadAllText(
        Path.Combine(RepositoryRoot, "docs", "mvp-scope-and-business-rules.md"));

    [Theory]
    [InlineData("## Roles and authorization")]
    [InlineData("## User workflows")]
    [InlineData("## Product and category rules")]
    [InlineData("## Cart behavior")]
    [InlineData("## Order and payment states")]
    [InlineData("## Cancellation and refund rules")]
    [InlineData("## Inventory policy")]
    [InlineData("## Non-goals")]
    public void Scope_document_contains_required_sections(string section)
    {
        Assert.Contains(section, ScopeDocument);
    }

    [Fact]
    public void Scope_document_contains_order_and_payment_state_machines()
    {
        Assert.Contains("Allowed transitions:", ScopeDocument);
        Assert.Contains("PendingPayment -> Paid", ScopeDocument);
        Assert.Contains("Pending -> Succeeded", ScopeDocument);
    }

    [Fact]
    public void Readme_links_to_scope_document()
    {
        var readme = File.ReadAllText(Path.Combine(RepositoryRoot, "README.md"));

        Assert.Contains(
            "[MVP scope and business rules](docs/mvp-scope-and-business-rules.md)",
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
