namespace GroundWerk.Host.Organizations;

internal static partial class OrganizationLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Created organization {OrganizationId}")]
    public static partial void Created(ILogger logger, long organizationId);
}
