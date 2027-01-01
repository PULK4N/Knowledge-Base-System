using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace EmbeddingModule.Tests;

public sealed class InjectionSetupTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void Enabled_selects_the_generator_and_starts_the_worker(string? enabled, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Embeddings:Enabled"] = enabled })
            .Build();
        var services = new ServiceCollection();
        services.RegisterTextEmbeddings(configuration).RegisterEmbeddingWorker(configuration);
        using var provider = services.BuildServiceProvider();

        Assert.Equal(
            expected ? typeof(OllamaTextEmbeddingGenerator) : typeof(DisabledTextEmbeddingGenerator),
            provider.GetRequiredService<ITextEmbeddingGenerator>().GetType()
        );
        Assert.Equal(
            expected, services.Any(service => service.ServiceType == typeof(IHostedService)));
    }
}
