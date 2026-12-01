using System.Xml.Linq;

namespace ECommerce.Architecture.Tests;

public class ArchitectureBoundaryTests
{
    [Fact]
    public void Domain_has_no_project_references()
    {
        Assert.Empty(GetProjectReferences("ECommerce.Domain"));
    }

    [Fact]
    public void Infrastructure_references_only_Domain()
    {
        Assert.Equal(
            new[] { "ECommerce.Domain" },
            GetProjectReferences("ECommerce.Infrastructure").OrderBy(name => name));
    }

    [Fact]
    public void Api_references_Domain_and_Infrastructure()
    {
        Assert.Equal(
            new[] { "ECommerce.Domain", "ECommerce.Infrastructure" },
            GetProjectReferences("ECommerce.Api").OrderBy(name => name));
    }

    [Fact]
    public void Domain_contains_no_configuration_option_types()
    {
        var domainDirectory = Path.Combine(
            FindRepositoryRoot(),
            "src",
            "ECommerce.Domain");

        Assert.Empty(Directory
            .EnumerateFiles(domainDirectory, "*Options.cs", SearchOption.AllDirectories)
            .Select(Path.GetFileName));
    }

    private static IEnumerable<string> GetProjectReferences(string projectName)
    {
        var projectPath = Path.Combine(
            FindRepositoryRoot(),
            "src",
            projectName,
            $"{projectName}.csproj");
        var project = XDocument.Load(projectPath);

        return project
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")?.Value
                ?? throw new InvalidOperationException(
                    $"A ProjectReference in '{projectPath}' has no Include attribute."))
            .Select(reference => Path.GetFileNameWithoutExtension(
                reference.Replace('\\', '/')));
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
