using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UNDI.Api.Persistence;

namespace UNDI.Api.Tests.Persistence;

/// <summary>
/// Verifies that ApplicationDbContext can be resolved from a standard
/// service collection and that its lifetime is Scoped as required by the
/// architecture decision.
/// </summary>
public sealed class DbContextRegistrationTests
{
    private static IServiceCollection BuildServices()
    {
        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(opts =>
            opts.UseNpgsql("Host=localhost;Database=undi;Username=postgres;Password=postgres"));
        return services;
    }

    [Fact]
    public void ResolveDbContext_FromDI_Succeeds()
    {
        // Arrange
        var services = BuildServices();
        var provider = services.BuildServiceProvider();

        // Act
        using var scope = provider.CreateScope();
        var act = () => scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Assert — the type must exist and DI must resolve it without throwing
        act.Should().NotThrow();
    }

    [Fact]
    public void DbContext_LifetimeIsScoped()
    {
        // Arrange
        var services = BuildServices();

        // Assert — the descriptor for ApplicationDbContext must be Scoped
        var descriptor = services
            .Single(d => d.ServiceType == typeof(ApplicationDbContext));

        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }
}
