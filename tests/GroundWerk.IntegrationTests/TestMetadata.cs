using System.Reflection;

namespace GroundWerk.IntegrationTests;

/// <summary>Reads the values that the csproj writes into the tests' assembly, such as each container's image.</summary>
internal static class TestMetadata
{
    public static string Read(string key) =>
        typeof(TestMetadata).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == key)?.Value
        ?? throw new InvalidOperationException($"The tests' assembly has no {key} metadata, which its csproj sets.");
}
