using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VictimStatistics.AdminProvisioning;
using VictimStatistics.Data;

const string connectionStringVariable = "ConnectionStrings__DefaultConnection";
const string expectedServerVariable = "AdminProvisioning__ExpectedServer";
const string expectedDatabaseVariable = "AdminProvisioning__ExpectedDatabase";
const string targetUserIdVariable = "AdminProvisioning__TargetUserId";
const string expectedEmailVariable = "AdminProvisioning__ExpectedEmail";
const string applyEnabledVariable = "AdminProvisioning__ApplyEnabled";
IProvisioningConsole console = new SystemProvisioningConsole();

if (args.Length != 1 || (args[0] != "check" && args[0] != "apply"))
{
    Console.Error.WriteLine("Usage: AdminProvisioning <check|apply>");
    return 2;
}

var applyMode = args[0] == "apply";
string? targetUserId;
string? expectedEmail;
string? connectionString;
string? expectedServer;
string? expectedDatabase;
try
{
    targetUserId = Environment.GetEnvironmentVariable(targetUserIdVariable);
    expectedEmail = Environment.GetEnvironmentVariable(expectedEmailVariable);
    connectionString = Environment.GetEnvironmentVariable(connectionStringVariable);
    expectedServer = Environment.GetEnvironmentVariable(expectedServerVariable);
    expectedDatabase = Environment.GetEnvironmentVariable(expectedDatabaseVariable);
}
catch (Exception)
{
    Console.Error.WriteLine("Required environment configuration could not be read.");
    return 1;
}

if (string.IsNullOrWhiteSpace(targetUserId) || string.IsNullOrWhiteSpace(expectedEmail))
{
    Console.Error.WriteLine("Required target configuration is missing.");
    return 2;
}

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("The database connection configuration is missing.");
    return 2;
}

if (!ProvisioningDatabaseTargetValidator.TryValidate(
        connectionString,
        expectedServer,
        expectedDatabase,
        out var databaseTarget,
        out var targetError)
    || databaseTarget is null)
{
    Console.Error.WriteLine(ProvisioningDatabaseTargetValidator.GetSafeErrorMessage(targetError));
    return 2;
}

Console.WriteLine($"Database target: {databaseTarget.DisplayName}");

if (applyMode)
{
    if (!ApplyConfirmationPrompt.IsInteractive(console))
    {
        Console.Error.WriteLine("Apply requires an interactive terminal; redirected or unavailable console input is not accepted.");
        return 2;
    }

    string? applyEnabled;
    try
    {
        applyEnabled = Environment.GetEnvironmentVariable(applyEnabledVariable);
    }
    catch (Exception)
    {
        Console.Error.WriteLine("Apply authorization configuration could not be read.");
        return 1;
    }

    if (!string.Equals(applyEnabled, "true", StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine("Apply is disabled by the external provisioning configuration.");
        return 2;
    }
}

try
{
    var services = new ServiceCollection();
    services.AddLogging(logging => logging.ClearProviders());
    services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));
    services.AddIdentityCore<IdentityUser>()
        .AddRoles<IdentityRole>()
        .AddEntityFrameworkStores<ApplicationDbContext>();
    services.AddScoped<IAdminProvisioningStore, IdentityAdminProvisioningStore>();

    await using var provider = services.BuildServiceProvider(validateScopes: true);
    await using var scope = provider.CreateAsyncScope();
    var store = scope.ServiceProvider.GetRequiredService<IAdminProvisioningStore>();
    var provisioning = new AdminProvisioningService(store, databaseTarget);
    var target = new ProvisioningTarget(targetUserId, expectedEmail);

    if (!applyMode)
    {
        var check = await provisioning.CheckAsync(target);
        Console.WriteLine($"Target user found: {check.UserFound}");
        Console.WriteLine($"Configured identity matches: {check.IdentityMatches}");
        Console.WriteLine($"Email confirmed: {check.EmailConfirmed}");
        Console.WriteLine($"Admin role exists: {check.AdminRoleExists}");
        Console.WriteLine($"Target is Admin: {check.IsAdmin}");
        return check.UserFound && check.IdentityMatches ? 0 : 1;
    }

    var preparation = await provisioning.PrepareApplyAsync(target);
    if (!preparation.CanApply)
    {
        Console.Error.WriteLine(preparation.Failure switch
        {
            ProvisioningOutcome.UserNotFound => "The configured target was not found; no role was granted.",
            ProvisioningOutcome.IdentityMismatch => "The configured target identity did not match; no role was granted.",
            ProvisioningOutcome.EmailNotConfirmed => "The target account is not confirmed; no role was granted.",
            _ => "The target could not be verified; no role was granted."
        });
        return 1;
    }

    var confirmationStatus = ApplyConfirmationPrompt.Confirm(
        console,
        preparation.MaskedEmail!,
        databaseTarget,
        preparation.ConfirmationPhrase!);
    if (confirmationStatus != ApplyConfirmationStatus.Confirmed)
    {
        Console.Error.WriteLine(confirmationStatus switch
        {
            ApplyConfirmationStatus.NonInteractive =>
                "Apply requires an interactive terminal; redirected or unavailable console input is not accepted.",
            ApplyConfirmationStatus.InputUnavailable =>
                "Confirmation input was unavailable; no changes were made.",
            _ => "Confirmation did not match; no changes were made."
        });
        return 2;
    }

    var result = await provisioning.ApplyAsync(target, preparation.ConfirmationPhrase!);
    switch (result.Outcome)
    {
        case ProvisioningOutcome.Applied:
            Console.WriteLine("Admin role assigned to the configured target.");
            return 0;
        case ProvisioningOutcome.AlreadyAdmin:
            Console.WriteLine("The configured target already has the Admin role; no changes were needed.");
            return 0;
        case ProvisioningOutcome.UserNotFound:
            Console.Error.WriteLine("The configured target was not found; no role was granted.");
            return 1;
        case ProvisioningOutcome.IdentityMismatch:
            Console.Error.WriteLine("The configured target identity did not match; no role was granted.");
            return 1;
        case ProvisioningOutcome.EmailNotConfirmed:
            Console.Error.WriteLine("The target account is not confirmed; no role was granted.");
            return 1;
        case ProvisioningOutcome.RoleCreationFailed:
            Console.Error.WriteLine("Could not create the Admin role. Review the Identity store state and retry.");
            return 1;
        case ProvisioningOutcome.RoleAssignmentFailed:
            Console.Error.WriteLine("Could not assign the Admin role. Retry after reviewing the account and role state.");
            return 1;
        case ProvisioningOutcome.InvalidConfirmation:
            Console.Error.WriteLine("Confirmation did not match; no changes were made.");
            return 2;
        default:
            Console.Error.WriteLine("Provisioning stopped without granting a role.");
            return 1;
    }
}
catch (DbUpdateException)
{
    Console.Error.WriteLine("The database operation failed. Sensitive connection details were not written to the console.");
    return 1;
}
catch (DbException)
{
    Console.Error.WriteLine("The database connection or operation failed. Sensitive connection details were not written to the console.");
    return 1;
}
catch (InvalidOperationException)
{
    Console.Error.WriteLine("Provisioning could not be completed because the configuration or service setup is invalid.");
    return 1;
}
catch (Exception)
{
    Console.Error.WriteLine("Provisioning failed unexpectedly. Review the environment and retry; sensitive details were not displayed.");
    return 1;
}

sealed class SystemProvisioningConsole : IProvisioningConsole
{
    public bool IsInputRedirected => Console.IsInputRedirected;
    public bool IsOutputRedirected => Console.IsOutputRedirected;
    public bool IsErrorRedirected => Console.IsErrorRedirected;
    public void WriteLine(string value) => Console.WriteLine(value);
    public void Write(string value) => Console.Write(value);
    public string? ReadLine() => Console.ReadLine();
}
