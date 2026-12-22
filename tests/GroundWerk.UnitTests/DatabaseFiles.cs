namespace GroundWerk.UnitTests;

/// <summary>Reads the SQL project's files, which the mapping tests check EF Core's model against.</summary>
internal static class DatabaseFiles
{
    public static string Read(params string[] path) =>
        File.ReadAllText(Path.Combine([RepoRoot(), "src", "GroundWerk.Database", .. path]));

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GroundWerk.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("No GroundWerk.slnx above the test's folder.");
    }
}
