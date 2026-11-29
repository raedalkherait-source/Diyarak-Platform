using System.Reflection;

namespace Diyarak.Api;

internal static class UseCaseRegistration
{
    internal static IServiceCollection AddUseCasesFromAssemblies(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        foreach (var assembly in assemblies)
        {
            var useCaseTypes = assembly
                .GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false }
                            && t.Name.EndsWith("UseCase", StringComparison.Ordinal));

            foreach (var type in useCaseTypes)
            {
                services.AddScoped(type);
            }
        }

        return services;
    }
}
