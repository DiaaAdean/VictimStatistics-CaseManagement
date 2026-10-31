using VictimStatistics.AdminProvisioning;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class ProvisioningDatabaseTargetValidatorTests
{
    [Fact]
    public void Missing_expected_server_is_rejected()
    {
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-sql;Database=synthetic-db",
            null,
            "synthetic-db",
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.Equal(ProvisioningDatabaseTargetError.ExpectedServerMissing, error);
    }

    [Fact]
    public void Missing_expected_database_is_rejected()
    {
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-sql;Database=synthetic-db",
            "synthetic-sql",
            null,
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.Equal(ProvisioningDatabaseTargetError.ExpectedDatabaseMissing, error);
    }

    [Fact]
    public void Invalid_connection_is_rejected_without_leaking_credentials()
    {
        const string syntheticSecret = "synthetic-password-never-log";
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            $"Server=synthetic-sql;Database=synthetic-db;Password={syntheticSecret};BadPair",
            "synthetic-sql",
            "synthetic-db",
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.Equal(ProvisioningDatabaseTargetError.InvalidConnectionString, error);
        Assert.DoesNotContain(
            syntheticSecret,
            ProvisioningDatabaseTargetValidator.GetSafeErrorMessage(error),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Server_mismatch_is_rejected_before_target_is_returned()
    {
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-actual;Database=synthetic-db",
            "synthetic-expected",
            "synthetic-db",
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.Equal(ProvisioningDatabaseTargetError.ServerMismatch, error);
    }

    [Fact]
    public void Database_mismatch_is_rejected_before_target_is_returned()
    {
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-sql;Database=synthetic-actual",
            "synthetic-sql",
            "synthetic-expected",
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.Equal(ProvisioningDatabaseTargetError.DatabaseMismatch, error);
    }

    [Theory]
    [InlineData("Failover Partner=synthetic-failover")]
    [InlineData("AttachDBFilename=synthetic.mdf")]
    [InlineData("User Instance=True")]
    [InlineData("Application Intent=ReadOnly")]
    public void Ambiguous_or_read_only_target_options_are_rejected_without_disclosing_connection(
        string additionalOption)
    {
        const string syntheticSecret = "synthetic-password-never-log";
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            $"Server=synthetic-sql;Database=synthetic-db;Password={syntheticSecret};{additionalOption}",
            "synthetic-sql",
            "synthetic-db",
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.NotEqual(ProvisioningDatabaseTargetError.None, error);
        Assert.DoesNotContain(
            syntheticSecret,
            ProvisioningDatabaseTargetValidator.GetSafeErrorMessage(error),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Database_name_case_mismatch_is_rejected_without_database_collation_lookup()
    {
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-sql;Database=VictimStats",
            "synthetic-sql",
            "victimstats",
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.Equal(ProvisioningDatabaseTargetError.DatabaseMismatch, error);
    }

    [Fact]
    public void Matching_target_is_returned_for_confirmation()
    {
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-sql;Database=synthetic-db;Password=synthetic-secret",
            "SYNTHETIC-SQL",
            "synthetic-db",
            out var target,
            out var error);

        Assert.True(valid);
        Assert.Equal(ProvisioningDatabaseTargetError.None, error);
        Assert.NotNull(target);
        Assert.Contains("synthetic-sql", target.DisplayName, StringComparison.Ordinal);
        Assert.Contains("synthetic-db", target.DisplayName, StringComparison.Ordinal);
        Assert.DoesNotContain("synthetic-secret", target.DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public void Target_mismatch_returns_no_database_target_to_provisioning_code()
    {
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-actual;Database=synthetic-db",
            "synthetic-expected",
            "synthetic-db",
            out var target,
            out var error);

        Assert.False(valid);
        Assert.Null(target);
        Assert.Equal(
            "The configured SQL Server does not match the expected target; no operation was started.",
            ProvisioningDatabaseTargetValidator.GetSafeErrorMessage(error));
    }

    [Fact]
    public void Unsupported_target_options_are_rejected_before_any_role_write()
    {
        var writes = new List<string>();
        var valid = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-sql;Database=synthetic-db;Failover Partner=synthetic-failover",
            "synthetic-sql",
            "synthetic-db",
            out var target,
            out _);

        if (valid && target is not null)
        {
            writes.Add("CreateRoleAsync");
            writes.Add("AddToRoleAsync");
        }

        Assert.False(valid);
        Assert.Null(target);
        Assert.Empty(writes);
    }
}
