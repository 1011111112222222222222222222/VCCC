using Microsoft.Extensions.DependencyInjection;
using VCC.Application.Common;

namespace VCC.Application;

public static class DependencyInjection
{
    /// <summary>Registers the dispatcher and every ICommandHandler / IQueryHandler found in this assembly.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddScoped<IDispatcher, Dispatcher>();

        foreach (var type in typeof(DependencyInjection).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }))
            foreach (var i in type.GetInterfaces().Where(i => i.IsGenericType &&
                     (i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) || i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))))
                services.AddScoped(i, type);
        return services;
    }
}
