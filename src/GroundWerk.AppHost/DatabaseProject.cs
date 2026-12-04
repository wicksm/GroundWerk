using System.Reflection;

namespace GroundWerk.AppHost;

/// <summary>
/// Points AddSqlProject at src/GroundWerk.Database. The toolkit's docs reference the SQL project as
/// an Aspire project resource, which generates a class like this one, but a SQL project isn't
/// executable, so Aspire raises warning ASPIRE004 for it, and the build allows no warnings. So the
/// csproj references it with IsAspireProjectResource="false", and this class stands in for the
/// generated one. Its path comes from the csproj, which builds it from the AppHost's own folder
/// into the assembly's metadata, so it's right in Debug and Release and on every clone.
/// </summary>
internal sealed class DatabaseProject : IProjectMetadata
{
    public string ProjectPath { get; } =
        typeof(DatabaseProject).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == "DatabaseProjectPath")?.Value
        ?? throw new InvalidOperationException("The AppHost's assembly has no DatabaseProjectPath metadata, which its csproj sets.");

    // The csproj's ProjectReference builds the SQL project with the AppHost, as for a generated class.
    public bool SuppressBuild => true;
}
