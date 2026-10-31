using VictimStatistics.Data;
using Microsoft.Data.SqlClient;

namespace VictimStatistics.AdminProvisioning;

public enum ProvisioningDatabaseTargetError
{
    None,
    ExpectedServerMissing,
    ExpectedDatabaseMissing,
    InvalidConnectionString,
    FailoverPartnerUnsupported,
    AttachDbFilenameUnsupported,
    UserInstanceUnsupported,
    ReadOnlyApplicationIntentUnsupported,
    ServerMismatch,
    DatabaseMismatch
}

public static class ProvisioningDatabaseTargetValidator
{
    public static bool TryValidate(
        string? connectionString,
        string? expectedServer,
        string? expectedDatabase,
        out SqlConnectionTarget? target,
        out ProvisioningDatabaseTargetError error)
    {
        target = null;
        error = ProvisioningDatabaseTargetError.None;

        if (string.IsNullOrWhiteSpace(expectedServer))
        {
            error = ProvisioningDatabaseTargetError.ExpectedServerMissing;
            return false;
        }

        if (string.IsNullOrWhiteSpace(expectedDatabase))
        {
            error = ProvisioningDatabaseTargetError.ExpectedDatabaseMissing;
            return false;
        }

        if (!SqlConnectionTargetParser.TryParse(connectionString, out var parsedTarget, out _)
            || parsedTarget is null)
        {
            error = ProvisioningDatabaseTargetError.InvalidConnectionString;
            return false;
        }

        var connectionBuilder = new SqlConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(connectionBuilder.FailoverPartner))
        {
            error = ProvisioningDatabaseTargetError.FailoverPartnerUnsupported;
            return false;
        }

        if (!string.IsNullOrWhiteSpace(connectionBuilder.AttachDBFilename))
        {
            error = ProvisioningDatabaseTargetError.AttachDbFilenameUnsupported;
            return false;
        }

        if (connectionBuilder.UserInstance)
        {
            error = ProvisioningDatabaseTargetError.UserInstanceUnsupported;
            return false;
        }

        if (connectionBuilder.ApplicationIntent != ApplicationIntent.ReadWrite)
        {
            error = ProvisioningDatabaseTargetError.ReadOnlyApplicationIntentUnsupported;
            return false;
        }

        if (!string.Equals(
                parsedTarget.Server,
                expectedServer.Trim(),
                StringComparison.OrdinalIgnoreCase))
        {
            error = ProvisioningDatabaseTargetError.ServerMismatch;
            return false;
        }

        if (!string.Equals(
                parsedTarget.Database,
                expectedDatabase.Trim(),
                StringComparison.Ordinal))
        {
            error = ProvisioningDatabaseTargetError.DatabaseMismatch;
            return false;
        }

        target = parsedTarget;
        return true;
    }

    public static string GetSafeErrorMessage(ProvisioningDatabaseTargetError error) =>
        error switch
        {
            ProvisioningDatabaseTargetError.ExpectedServerMissing =>
                "The expected SQL Server name is missing.",
            ProvisioningDatabaseTargetError.ExpectedDatabaseMissing =>
                "The expected database name is missing.",
            ProvisioningDatabaseTargetError.InvalidConnectionString =>
                "The configured SQL Server connection is invalid or does not specify a server and database.",
            ProvisioningDatabaseTargetError.FailoverPartnerUnsupported =>
                "Failover Partner is not supported for provisioning; no operation was started.",
            ProvisioningDatabaseTargetError.AttachDbFilenameUnsupported =>
                "AttachDBFilename is not supported for provisioning; no operation was started.",
            ProvisioningDatabaseTargetError.UserInstanceUnsupported =>
                "User Instance is not supported for provisioning; no operation was started.",
            ProvisioningDatabaseTargetError.ReadOnlyApplicationIntentUnsupported =>
                "Read-only SQL Server application intent is not supported for provisioning; no operation was started.",
            ProvisioningDatabaseTargetError.ServerMismatch =>
                "The configured SQL Server does not match the expected target; no operation was started.",
            ProvisioningDatabaseTargetError.DatabaseMismatch =>
                "The configured database does not match the expected target; no operation was started.",
            _ => "The SQL Server target configuration is invalid; no operation was started."
        };
}
