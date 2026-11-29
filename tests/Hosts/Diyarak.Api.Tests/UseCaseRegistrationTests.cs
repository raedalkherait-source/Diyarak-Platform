using Xunit;
using Microsoft.Extensions.DependencyInjection;

namespace Diyarak.Api.Tests;

public sealed class UseCaseRegistrationTests
{
    [Fact]
    public void Registers_concrete_classes_ending_in_UseCase()
    {
        var services = new ServiceCollection();

        services.AddUseCasesFromAssemblies(typeof(FakeUseCase).Assembly);

        ServiceDescriptor? descriptor = services.FirstOrDefault(
            sd => sd.ServiceType == typeof(FakeUseCase));
        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void Ignores_abstract_use_case_classes()
    {
        var services = new ServiceCollection();

        services.AddUseCasesFromAssemblies(typeof(AbstractBaseUseCase).Assembly);

        Assert.DoesNotContain(services, sd => sd.ServiceType == typeof(AbstractBaseUseCase));
    }

    [Fact]
    public void Ignores_classes_not_ending_in_UseCase()
    {
        var services = new ServiceCollection();

        services.AddUseCasesFromAssemblies(typeof(NotAHandler).Assembly);

        Assert.DoesNotContain(services, sd => sd.ServiceType == typeof(NotAHandler));
    }

    [Fact]
    public void Returns_same_service_collection()
    {
        var services = new ServiceCollection();

        IServiceCollection result = services.AddUseCasesFromAssemblies(typeof(FakeUseCase).Assembly);

        Assert.Same(services, result);
    }

    [Fact]
    public void Handles_empty_assembly_array()
    {
        var services = new ServiceCollection();

        services.AddUseCasesFromAssemblies();

        Assert.Empty(services);
    }
}

public sealed class FakeUseCase;
public abstract class AbstractBaseUseCase;
public sealed class NotAHandler;
