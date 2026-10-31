using Microsoft.Data.SqlClient;

namespace VictimStatistics.Data;

public sealed class SqlConnectionTarget
{
    internal SqlConnectionTarget(string server, string database)
    {
        Server = server;
        Database = database;
    }

    public string Server { get; }
    public string Database { get; }

    public string DisplayName =>
        $"Server: {EscapeForDisplay(Server)}; Database: {EscapeForDisplay(Database)}";

    private static string EscapeForDisplay(string value) =>
        string.Concat(value.Select(character =>
            char.IsControl(character) ? $"\\u{(int)character:X4}" : character.ToString()));
}

public enum SqlConnectionTargetError
{
    None,
    MissingConnectionString,
    InvalidConnectionString,
    MissingServerOrDatabase
}

public static class SqlConnectionTargetParser
{
    public static bool TryParse(
        string? connectionString,
        out SqlConnectionTarget? target,
        out SqlConnectionTargetError error)
    {
        target = null;
        error = SqlConnectionTargetError.None;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            error = SqlConnectionTargetError.MissingConnectionString;
            return false;
        }

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            error = SqlConnectionTargetError.InvalidConnectionString;
            return false;
        }

        if (string.IsNullOrWhiteSpace(builder.DataSource)
            || string.IsNullOrWhiteSpace(builder.InitialCatalog))
        {
            error = SqlConnectionTargetError.MissingServerOrDatabase;
            return false;
        }

        target = new SqlConnectionTarget(builder.DataSource.Trim(), builder.InitialCatalog.Trim());
        return true;
    }

    public static string GetSafeErrorMessage(SqlConnectionTargetError error) =>
        error switch
        {
            SqlConnectionTargetError.MissingConnectionString =>
                "ConnectionStrings:DefaultConnection is required.",
            SqlConnectionTargetError.InvalidConnectionString =>
                "ConnectionStrings:DefaultConnection is invalid.",
            SqlConnectionTargetError.MissingServerOrDatabase =>
                "ConnectionStrings:DefaultConnection must specify a SQL Server and database.",
            _ => "The SQL Server connection configuration is invalid."
        };
}
