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
            .Where(f => !IsUnder(f, "obj") && !IsUnder(f, "bin"))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => n is not null)
            .Cast<string>()
            .ToArray();

        foreach (string project in allProjects)
            Assert.Contains(project, solutionContent);
    }

    [Fact]
    public void No_circular_project_references()
    {
        Dictionary<string, string[]> graph = new(StringComparer.Ordinal);
        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            string name = Path.GetFileNameWithoutExtension(project);
            string directory = Path.GetDirectoryName(project)!;
            string[] deps = ReadProjectReferences(project)
                .Select(r => Path.GetFileNameWithoutExtension(Path.GetFullPath(Path.Combine(directory, r))))
                .ToArray();
            graph[name] = deps;
        }

        foreach (string project in graph.Keys)
        {
            HashSet<string> visited = [];
            Queue<string> queue = new([project]);
            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                if (!graph.TryGetValue(current, out string[]? deps)) continue;
                foreach (string dep in deps)
                {
                    Assert.False(dep == project, $"Circular reference detected: {project} -> ... -> {current} -> {project}");
                    if (visited.Add(dep)) queue.Enqueue(dep);
                }
            }
        }
    }

    [Fact]
    public void Domain_module_classes_are_sealed_or_abstract()
    {
        List<string> violations = FindUnsealedPublicClasses(
            Path.Combine(Root, "src", "Modules"),
            Path.Combine(Root, "src", "Core"));
        Assert.True(violations.Count == 0, $"Non-sealed public classes found in domain/core:\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void Application_layer_classes_are_sealed_or_abstract()
    {
        string appDir = Path.Combine(Root, "src", "Application");
        List<string> violations = FindUnsealedPublicClasses(appDir);
        Assert.True(violations.Count == 0, $"Non-sealed public classes found in application layer:\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void Integration_layer_classes_are_sealed_or_abstract()
    {
        string intDir = Path.Combine(Root, "src", "Integrations");
        List<string> violations = FindUnsealedPublicClasses(intDir);
        Assert.True(violations.Count == 0, $"Non-sealed public classes found in integration layer:\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void Source_files_use_file_scoped_namespaces()
    {
        List<string> violations = [];
        foreach (string csFile in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsUnder(csFile, "obj") || IsUnder(csFile, "bin") || IsUnder(csFile, "Migrations")) continue;
            foreach (string line in File.ReadLines(csFile))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("namespace ", StringComparison.Ordinal) && !trimmed.EndsWith(';'))
                {
                    violations.Add(Path.GetRelativePath(Root, csFile));
                    break;
                }
            }
        }

        Assert.True(violations.Count == 0, $"Block-scoped namespaces found (use file-scoped):\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void No_direct_HttpClient_instantiation_in_source()
    {
        List<string> violations = [];
        foreach (string csFile in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsUnder(csFile, "obj") || IsUnder(csFile, "bin")) continue;
            string content = File.ReadAllText(csFile);
            if (content.Contains("new HttpClient()", StringComparison.Ordinal) ||
                content.Contains("new HttpClient(new", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(Root, csFile));
            }
        }

        Assert.True(violations.Count == 0, $"Direct HttpClient instantiation found (use IHttpClientFactory):\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void Modules_do_not_reference_other_modules()
    {
        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src", "Modules"), "*.csproj", SearchOption.AllDirectories))
        {
            string projectName = Path.GetFileNameWithoutExtension(project);
            foreach (string reference in ReadProjectReferences(project))
            {
                string refName = Path.GetFileNameWithoutExtension(reference);
                string normalized = reference.Replace('\\', '/');
                Assert.False(
                    normalized.Contains("/Modules/", StringComparison.OrdinalIgnoreCase) && refName != projectName,
                    $"{projectName} references another module: {refName}");
            }
        }
    }

    [Fact]
    public void Source_does_not_use_DateTime_Now_or_UtcNow()
    {
        HashSet<string> allowed = ["DomainEvent.cs"];

        List<string> violations = [];
        foreach (string csFile in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsUnder(csFile, "obj") || IsUnder(csFile, "bin")) continue;
            if (allowed.Contains(Path.GetFileName(csFile))) continue;
            string content = File.ReadAllText(csFile);
            if (content.Contains("DateTime.Now", StringComparison.Ordinal) ||
                content.Contains("DateTime.UtcNow", StringComparison.Ordinal) ||
                content.Contains("DateTimeOffset.Now", StringComparison.Ordinal) ||
                content.Contains("DateTimeOffset.UtcNow", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(Root, csFile));
            }
        }

        Assert.True(violations.Count == 0, $"Direct DateTime/DateTimeOffset.Now/UtcNow found (use TimeProvider):\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void Source_does_not_use_Thread_Sleep()
    {
        List<string> violations = [];
        foreach (string csFile in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsUnder(csFile, "obj") || IsUnder(csFile, "bin")) continue;
            string content = File.ReadAllText(csFile);
            if (content.Contains("Thread.Sleep", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(Root, csFile));
            }
        }

        Assert.True(violations.Count == 0, $"Thread.Sleep found (use Task.Delay with CancellationToken):\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void Source_does_not_use_sync_over_async()
    {
        List<string> violations = [];
        foreach (string csFile in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsUnder(csFile, "obj") || IsUnder(csFile, "bin")) continue;
            string content = File.ReadAllText(csFile);
            if (content.Contains(".Result", StringComparison.Ordinal) &&
                (content.Contains("Task<", StringComparison.Ordinal) || content.Contains("ValueTask<", StringComparison.Ordinal)))
            {
                violations.Add(Path.GetRelativePath(Root, csFile));
            }
            if (content.Contains(".Wait()", StringComparison.Ordinal) ||
                content.Contains(".GetAwaiter().GetResult()", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(Root, csFile));
            }
        }

        violations = violations.Distinct().ToList();
        Assert.True(violations.Count == 0, $"Sync-over-async found (.Result, .Wait(), .GetAwaiter().GetResult()):\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void No_warnings_as_errors_suppression_in_source_projects()
    {
        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            if (IsUnder(project, "obj") || IsUnder(project, "bin")) continue;
            string content = File.ReadAllText(project);
            Assert.False(
                content.Contains("<NoWarn>", StringComparison.OrdinalIgnoreCase) ||
                content.Contains("<TreatWarningsAsErrors>false</TreatWarningsAsErrors>", StringComparison.OrdinalIgnoreCase),
                $"{Path.GetRelativePath(Root, project)} suppresses warnings — keep warnings-are-errors clean");
        }
    }

    private static List<string> FindUnsealedPublicClasses(params string[] directories)
    {
        List<string> violations = [];
        foreach (string dir in directories)
            foreach (string csFile in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (IsUnder(csFile, "obj") || IsUnder(csFile, "bin")) continue;
                string content = File.ReadAllText(csFile);
                if (content.Contains("public class ", StringComparison.Ordinal) &&
                    !content.Contains("public sealed class ", StringComparison.Ordinal) &&
                    !content.Contains("public abstract class ", StringComparison.Ordinal) &&
                    !content.Contains("public static class ", StringComparison.Ordinal))
                {
                    violations.Add(Path.GetRelativePath(Root, csFile));
                }
            }

        return violations;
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

    /// <summary>Docker Hub refused our checks once (ADR-0280). An image without the name of a registry comes from there.</summary>
    [Fact]
    public void Checks_and_servers_take_no_image_from_Docker_Hub()
    {
        string[] files =
        [
            .. Directory.EnumerateFiles(Path.Combine(Root, "deploy"), "*", SearchOption.AllDirectories)
                .Where(file => Path.GetExtension(file) is ".yaml" or ".yml" or ".sh" || Path.GetFileName(file).StartsWith("Dockerfile", StringComparison.Ordinal)),
            .. Directory.EnumerateFiles(Path.Combine(Root, ".github", "workflows"), "*.yml"),
        ];
        var images = new System.Text.RegularExpressions.Regex(@"^(?:FROM\s+|# syntax=|\s*image:\s*|image=)(?<image>[\w./-]+(?::[\w.-]+)?)", System.Text.RegularExpressions.RegexOptions.Multiline);
        string[] names = [.. files.SelectMany(file => images.Matches(File.ReadAllText(file))).Select(match => match.Groups["image"].Value)];

        Assert.Contains("public.ecr.aws/docker/library/postgres:17-alpine", names);
        // Those with a point before the first slash name their registry; "diyarak-" are built on the spot.
        Assert.DoesNotContain(names, name => !name.Split('/')[0].Contains('.') && !name.StartsWith("diyarak-", StringComparison.Ordinal));
        Assert.DoesNotContain(names, name => name.StartsWith("docker.io/", StringComparison.Ordinal));
        // A service of a job comes from one registry only, and any of them may refuse (ADR-0282).
        Assert.DoesNotContain(files, file => file.EndsWith(".yml", StringComparison.Ordinal) && File.ReadAllText(file).Contains("\n    services:", StringComparison.Ordinal));
    }

    private static bool IsUnder(string path, string directoryName) =>
        path.Replace('\\', '/').Contains($"/{directoryName}/", StringComparison.Ordinal);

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
