using System.Xml.Linq;
namespace Diyarak.Platform.Architecture.Tests;

public sealed class ArchitectureTests
{
    private static readonly string Root = FindRepositoryRoot();

    [Fact]
    public void Source_projects_use_approved_names()
    {
        string[] forbidden = ["Common", "Utils", "Helpers"];
        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories))
            Assert.DoesNotContain(forbidden, word => Path.GetFileNameWithoutExtension(project).Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Domain_primitives_has_no_project_references()
    {
        string project = Path.Combine(Root, "src", "Foundation", "Diyarak.Platform.Domain.Primitives", "Diyarak.Platform.Domain.Primitives.csproj");
        Assert.Empty(ReadProjectReferences(project));
    }

    [Fact]
    public void Building_blocks_has_no_project_references()
    {
        string project = Path.Combine(Root, "src", "Foundation", "Diyarak.Platform.BuildingBlocks", "Diyarak.Platform.BuildingBlocks.csproj");
        Assert.Empty(ReadProjectReferences(project));
    }

    [Fact]
    public void Contracts_has_no_project_references()
    {
        string project = Path.Combine(Root, "src", "Foundation", "Diyarak.Platform.Contracts", "Diyarak.Platform.Contracts.csproj");
        Assert.Empty(ReadProjectReferences(project));
    }

    [Fact]
    public void Shared_kernel_only_references_domain_primitives()
    {
        string project = Path.Combine(Root, "src", "Foundation", "Diyarak.Platform.SharedKernel", "Diyarak.Platform.SharedKernel.csproj");
        string[] references = ReadProjectReferences(project);
        Assert.Single(references);
        Assert.EndsWith("Diyarak.Platform.Domain.Primitives.csproj", references[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Foundation_does_not_reference_core_modules_integrations_or_hosts()
    {
        string[] forbiddenSegments = ["/Core/", "/Modules/", "/Application/", "/Integrations/", "/Hosts/"];
        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Foundation"), "*.csproj", SearchOption.AllDirectories))
            foreach (string reference in ReadProjectReferences(project))
            {
                string normalized = reference.Replace('\\', '/');
                Assert.DoesNotContain(forbiddenSegments, segment => normalized.Contains(segment, StringComparison.OrdinalIgnoreCase));
            }
    }

    [Fact]
    public void Core_does_not_reference_modules_application_integrations_or_hosts()
    {
        string[] forbiddenSegments = ["/Modules/", "/Application/", "/Integrations/", "/Hosts/"];
        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Core"), "*.csproj", SearchOption.AllDirectories))
            foreach (string reference in ReadProjectReferences(project))
            {
                string normalized = reference.Replace('\\', '/');
                Assert.DoesNotContain(forbiddenSegments, segment => normalized.Contains(segment, StringComparison.OrdinalIgnoreCase));
            }
    }
    [Fact]
    public void Modules_only_reference_foundation_or_explicitly_approved_core_projects()
    {
        string[] forbiddenSegments = ["/Modules/", "/Application/", "/Integrations/", "/Hosts/"];
        string[] approvedCoreDependencies =
        [
            "Diyarak.Market.Listing.csproj->Diyarak.Platform.Listing.csproj",
        ];

        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Modules"), "*.csproj", SearchOption.AllDirectories))
            foreach (string reference in ReadProjectReferences(project))
            {
                string normalized = reference.Replace('\\', '/');

                Assert.DoesNotContain(forbiddenSegments, segment => normalized.Contains(segment, StringComparison.OrdinalIgnoreCase));

                if (normalized.Contains("/Core/", StringComparison.OrdinalIgnoreCase))
                {
                    string dependency = $"{Path.GetFileName(project)}->{Path.GetFileName(reference)}";
                    Assert.Contains(dependency, approvedCoreDependencies);
                }
            }
    }
    [Fact]
    public void Application_does_not_reference_integrations_or_hosts()
    {
        string[] forbiddenSegments = ["/Integrations/", "/Hosts/"];

        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Application"), "*.csproj", SearchOption.AllDirectories))
            foreach (string reference in ReadProjectReferences(project))
            {
                string normalized = reference.Replace('\\', '/');
                Assert.DoesNotContain(forbiddenSegments, segment => normalized.Contains(segment, StringComparison.OrdinalIgnoreCase));
            }
    }

    [Fact]
    public void Application_direct_core_dependencies_are_explicitly_approved()
    {
        string[] approvedCoreDependencies =
        [
            "Diyarak.Platform.Identity.Application.csproj->Diyarak.Platform.Identity.csproj",
        ];

        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Application"), "*.csproj", SearchOption.AllDirectories))
            foreach (string reference in ReadProjectReferences(project))
            {
                string normalized = reference.Replace('\\', '/');

                if (normalized.Contains("/Core/", StringComparison.OrdinalIgnoreCase))
                {
                    string dependency = $"{Path.GetFileName(project)}->{Path.GetFileName(normalized)}";
                    Assert.Contains(dependency, approvedCoreDependencies);
                }
            }
    }

    [Fact]
    public void Domain_projects_do_not_reference_entity_framework()
    {
        string[] domainLayers = ["Foundation", "Core", "Modules"];

        foreach (string layer in domainLayers)
            foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", layer), "*.csproj", SearchOption.AllDirectories))
                Assert.DoesNotContain(
                    ReadPackageReferences(project),
                    package => package.Contains("EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Integrations_do_not_reference_hosts_or_other_integrations()
    {
        string[] forbiddenSegments = ["/Integrations/", "/Hosts/"];

        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Integrations"), "*.csproj", SearchOption.AllDirectories))
            foreach (string reference in ReadProjectReferences(project))
            {
                string projectDirectory = Path.GetDirectoryName(project) ?? throw new InvalidOperationException("Integration project directory was not found.");
                string normalized = Path.GetFullPath(Path.Combine(projectDirectory, reference)).Replace('\\', '/');

                Assert.DoesNotContain(forbiddenSegments, segment => normalized.Contains(segment, StringComparison.OrdinalIgnoreCase));
            }
    }

    [Fact]
    public void Integration_direct_core_dependencies_are_explicitly_approved()
    {
        string[] approvedCoreDependencies =
        [
            "Diyarak.Platform.Persistence.PostgreSql.csproj->Diyarak.Platform.Identity.csproj",
        ];

        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Integrations"), "*.csproj", SearchOption.AllDirectories))
            foreach (string reference in ReadProjectReferences(project))
            {
                string normalized = reference.Replace('\\', '/');

                if (normalized.Contains("/Core/", StringComparison.OrdinalIgnoreCase))
                {
                    string dependency = $"{Path.GetFileName(project)}->{Path.GetFileName(normalized)}";
                    Assert.Contains(dependency, approvedCoreDependencies);
                }
            }
    }

    [Fact]
    public void All_csproj_files_are_included_in_the_solution()
    {
        string solutionPath = Path.Combine(Root, "Diyarak.Platform.All.sln");
        string solutionContent = File.ReadAllText(solutionPath);

        string[] allProjects = Directory
            .EnumerateFiles(Root, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/"))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => n is not null)
            .Cast<string>()
            .ToArray();

        foreach (string project in allProjects)
            Assert.Contains(project, solutionContent);
    }

    private static string[] ReadPackageReferences(string project)
    {
        XDocument document = XDocument.Load(project);
        return document.Descendants("PackageReference").Select(element => element.Attribute("Include")?.Value).Where(value => value is not null).Cast<string>().ToArray();
    }

    private static string[] ReadProjectReferences(string project)
    {
        XDocument document = XDocument.Load(project);
        return document.Descendants("ProjectReference").Select(element => element.Attribute("Include")?.Value).Where(value => value is not null).Cast<string>().Select(reference => reference.Replace('\\', '/')).ToArray();
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Diyarak.Platform.All.sln"))) return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
