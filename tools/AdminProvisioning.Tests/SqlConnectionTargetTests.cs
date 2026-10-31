using Microsoft.Extensions.Configuration;
using VictimStatistics.Data;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class SqlConnectionTargetTests
{
    [Fact]
    public void Missing_connection_string_is_rejected_with_safe_diagnostic()
    {
        var parsed = SqlConnectionTargetParser.TryParse(
            null,
            out var target,
            out var error);

        Assert.False(parsed);
        Assert.Null(target);
        Assert.Equal(SqlConnectionTargetError.MissingConnectionString, error);
        Assert.Equal(
            "ConnectionStrings:DefaultConnection is required.",
            SqlConnectionTargetParser.GetSafeErrorMessage(error));
    }

    [Fact]
    public void Invalid_connection_string_does_not_leak_embedded_credentials()
    {
        const string syntheticSecret = "synthetic-password-never-log";
        var parsed = SqlConnectionTargetParser.TryParse(
            $"Server=synthetic-sql;Database=synthetic-db;Password={syntheticSecret};InvalidPair",
            out var target,
            out var error);

        Assert.False(parsed);
        Assert.Null(target);
        Assert.Equal(SqlConnectionTargetError.InvalidConnectionString, error);
        Assert.DoesNotContain(
            syntheticSecret,
            SqlConnectionTargetParser.GetSafeErrorMessage(error),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Database=synthetic-db")]
    [InlineData("Server=synthetic-sql")]
    public void Connection_without_server_or_database_is_rejected(string connectionString)
    {
        var parsed = SqlConnectionTargetParser.TryParse(
            connectionString,
            out var target,
            out var error);

        Assert.False(parsed);
        Assert.Null(target);
        Assert.Equal(SqlConnectionTargetError.MissingServerOrDatabase, error);
    }

    [Fact]
    public void Valid_connection_string_yields_server_and_database_without_opening_connection()
    {
        var parsed = SqlConnectionTargetParser.TryParse(
            "Server=synthetic-sql;Database=synthetic-db;Trusted_Connection=True",
            out var target,
            out var error);

        Assert.True(parsed);
        Assert.Equal(SqlConnectionTargetError.None, error);
        Assert.NotNull(target);
        Assert.Equal("synthetic-sql", target.Server);
        Assert.Equal("synthetic-db", target.Database);
    }

    [Fact]
    public void Later_configuration_provider_overrides_earlier_provider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=synthetic-dev;Database=synthetic-dev-db"
            })
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=synthetic-override;Database=synthetic-override-db"
            })
            .Build();

        var parsed = SqlConnectionTargetParser.TryParse(
            configuration.GetConnectionString("DefaultConnection"),
            out var target,
            out _);

        Assert.True(parsed);
        Assert.NotNull(target);
        Assert.Equal("synthetic-override", target.Server);
        Assert.Equal("synthetic-override-db", target.Database);
    }
}
