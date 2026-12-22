namespace GroundWerk.Workers.OutboxRelay;

internal static partial class OutboxRelayLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Sent event {EventId} for organization {OrganizationId}")]
    public static partial void Sent(ILogger logger, Guid eventId, long organizationId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't send event {EventId} for organization {OrganizationId}, so the pass stops and the next one sends it")]
    public static partial void SendFailed(ILogger logger, Guid eventId, long organizationId, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sent event {EventId} for organization {OrganizationId} but couldn't mark it sent, so the pass stops and the next one sends it again")]
    public static partial void MarkFailed(ILogger logger, Guid eventId, long organizationId, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Couldn't read the outbox, so the next poll tries again")]
    public static partial void PollFailed(ILogger logger, Exception exception);
}
