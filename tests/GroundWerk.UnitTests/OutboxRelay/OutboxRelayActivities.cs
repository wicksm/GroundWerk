namespace GroundWerk.UnitTests.OutboxRelay;

/// <summary>
/// The test classes that run relay passes and listen to the relay's activity source, which is one
/// source for the whole process, so they run one at a time and one can't see another's activities.
/// </summary>
[CollectionDefinition(Name)]
public sealed class OutboxRelayActivities
{
    public const string Name = "OutboxRelay activities";
}
