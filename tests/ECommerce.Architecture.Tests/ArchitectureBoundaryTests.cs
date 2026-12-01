using System.Xml.Linq;

namespace ECommerce.Architecture.Tests;

public class ArchitectureBoundaryTests
{
    private static readonly string[] InfrastructureReferences = ["ECommerce.Domain"];
    private static readonly string[] ApiReferences =
        ["ECommerce.Domain", "ECommerce.Infrastructure"];

    [Fact]
    public void DomainHasNoProjectReferences()
    {
        Assert.Empty(GetProjectReferences("ECommerce.Domain"));
    }

    [Fact]
    public void InfrastructureReferencesOnlyDomain()
    {
        Assert.Equal(
            InfrastructureReferences,
            GetProjectReferences("ECommerce.Infrastructure").OrderBy(name => name));
    }

    [Fact]
    public void ApiReferencesDomainAndInfrastructure()
    {
        Assert.Equal(
            ApiReferences,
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
