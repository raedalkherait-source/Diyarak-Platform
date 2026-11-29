using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class UseCaseRegistrationTests
{
    private sealed class SampleUseCase;
    private abstract class AbstractUseCase;
    private sealed class NotAUseCaseHelper;
    private sealed class AnotherUseCase;

    [Fact]
    public void Registers_concrete_UseCase_classes_as_scoped()
    {
        var services = new ServiceCollection();

        services.AddUseCasesFromAssemblies(
            typeof(UseCaseRegistrationTests).Assembly);

        ServiceProvider provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var sample = scope.ServiceProvider.GetService<SampleUseCase>();
        var another = scope.ServiceProvider.GetService<AnotherUseCase>();

        Assert.NotNull(sample);
        Assert.NotNull(another);
    }

    [Fact]
    public void Skips_abstract_classes_and_non_UseCase_types()
    {
        var services = new ServiceCollection();

        services.AddUseCasesFromAssemblies(
            typeof(UseCaseRegistrationTests).Assembly);

        ServiceProvider provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var helper = scope.ServiceProvider.GetService<NotAUseCaseHelper>();
        var abstractUc = scope.ServiceProvider.GetService<AbstractUseCase>();

        Assert.Null(helper);
        Assert.Null(abstractUc);
    }

    [Fact]
    public void Scans_multiple_assemblies()
    {
        var services = new ServiceCollection();
        var thisAssembly = typeof(UseCaseRegistrationTests).Assembly;

        services.AddUseCasesFromAssemblies(thisAssembly, thisAssembly);

        ServiceProvider provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var sample = scope.ServiceProvider.GetService<SampleUseCase>();
        Assert.NotNull(sample);
    }

    [Fact]
    public void Returns_the_service_collection_for_chaining()
    {
        var services = new ServiceCollection();

        IServiceCollection result = services.AddUseCasesFromAssemblies(
            typeof(UseCaseRegistrationTests).Assembly);

        Assert.Same(services, result);
    }
}
