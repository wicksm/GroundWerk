namespace GroundWerk.Workers.OutboxRelay;

// A Program class of its own, rather than top-level statements, which would make a public Program in
// the global namespace, as the Host's is, and the tests reference both.
internal static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.AddOutboxRelay();

        await builder.Build().RunAsync();
    }
}
