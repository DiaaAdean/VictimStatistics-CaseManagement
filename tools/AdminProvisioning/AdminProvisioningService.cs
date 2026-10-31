using System.Security.Cryptography;
using System.Text;
using VictimStatistics.Data;

namespace VictimStatistics.AdminProvisioning;

public sealed record ProvisioningTarget(string UserId, string ExpectedEmail);

public sealed record ProvisioningUser(string Id, string? Email, bool EmailConfirmed);

public sealed record IdentityOperationResult(bool Succeeded, IReadOnlyList<string> ErrorCodes)
{
    public static IdentityOperationResult Success() => new(true, Array.Empty<string>());

    public static IdentityOperationResult Failure(IEnumerable<string> errorCodes) =>
        new(false, errorCodes.ToArray());
}

public interface IAdminProvisioningStore
{
    Task<ProvisioningUser?> FindUserAsync(string userId);
    Task<bool> RoleExistsAsync(string roleName);
    Task<IdentityOperationResult> CreateRoleAsync(string roleName);
    Task<bool> IsInRoleAsync(string userId, string roleName);
    Task<IdentityOperationResult> AddToRoleAsync(string userId, string expectedEmail, string roleName);
}

public sealed record ProvisioningCheck(
    bool UserFound,
    bool IdentityMatches,
    bool EmailConfirmed,
    bool AdminRoleExists,
    bool IsAdmin);

public enum ProvisioningOutcome
{
    Applied,
    AlreadyAdmin,
    UserNotFound,
    IdentityMismatch,
    EmailNotConfirmed,
    RoleCreationFailed,
    RoleAssignmentFailed,
    InvalidConfirmation
}

public sealed record ProvisioningResult(
    ProvisioningOutcome Outcome,
    IReadOnlyList<string> ErrorCodes);

public sealed record ApplyPreparation(
    ProvisioningOutcome? Failure,
    string? MaskedEmail,
    string? ConfirmationPhrase)
{
    public bool CanApply => Failure is null;
}

public sealed class AdminProvisioningService(
    IAdminProvisioningStore store,
    SqlConnectionTarget databaseTarget)
{
    private readonly IAdminProvisioningStore store =
        store ?? throw new ArgumentNullException(nameof(store));
    private readonly SqlConnectionTarget databaseTarget =
        databaseTarget ?? throw new ArgumentNullException(nameof(databaseTarget));

    public const string AdminRoleName = "Admin";

    public async Task<ProvisioningCheck> CheckAsync(ProvisioningTarget target)
    {
        var user = await store.FindUserAsync(target.UserId);
        if (user is null)
        {
            return new(false, false, false, false, false);
        }

        var identityMatches = IsExpectedIdentity(user, target);
        var roleExists = await store.RoleExistsAsync(AdminRoleName);
        var isAdmin = identityMatches
            && roleExists
            && await store.IsInRoleAsync(user.Id, AdminRoleName);

        return new(true, identityMatches, user.EmailConfirmed, roleExists, isAdmin);
    }

    public async Task<ApplyPreparation> PrepareApplyAsync(ProvisioningTarget target)
    {
        var user = await store.FindUserAsync(target.UserId);
        if (user is null)
        {
            return FailedPreparation(ProvisioningOutcome.UserNotFound);
        }

        if (!IsExpectedIdentity(user, target))
        {
            return FailedPreparation(ProvisioningOutcome.IdentityMismatch);
        }

        if (!user.EmailConfirmed)
        {
            return FailedPreparation(ProvisioningOutcome.EmailNotConfirmed);
        }

        return new(
            null,
            MaskEmail(user.Email!),
            CreateConfirmationPhrase(user.Id, user.Email!, databaseTarget));
    }

    public async Task<ProvisioningResult> ApplyAsync(
        ProvisioningTarget target,
        string confirmationPhrase)
    {
        var user = await store.FindUserAsync(target.UserId);
        if (user is null)
        {
            return Result(ProvisioningOutcome.UserNotFound);
        }

        if (!IsExpectedIdentity(user, target))
        {
            return Result(ProvisioningOutcome.IdentityMismatch);
        }

        if (!user.EmailConfirmed)
        {
            return Result(ProvisioningOutcome.EmailNotConfirmed);
        }

        if (!string.Equals(
                confirmationPhrase,
                CreateConfirmationPhrase(user.Id, user.Email!, databaseTarget),
                StringComparison.Ordinal))
        {
            return Result(ProvisioningOutcome.InvalidConfirmation);
        }

        if (!await store.RoleExistsAsync(AdminRoleName))
        {
            var createRole = await store.CreateRoleAsync(AdminRoleName);
            if (!createRole.Succeeded)
            {
                return new(ProvisioningOutcome.RoleCreationFailed, createRole.ErrorCodes);
            }
        }

        if (await store.IsInRoleAsync(user.Id, AdminRoleName))
        {
            return Result(ProvisioningOutcome.AlreadyAdmin);
        }

        var addToRole = await store.AddToRoleAsync(user.Id, target.ExpectedEmail, AdminRoleName);
        return addToRole.Succeeded
            ? Result(ProvisioningOutcome.Applied)
            : new(ProvisioningOutcome.RoleAssignmentFailed, addToRole.ErrorCodes);
    }

    private static bool IsExpectedIdentity(ProvisioningUser user, ProvisioningTarget target) =>
        string.Equals(user.Id, target.UserId, StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(user.Email)
        && string.Equals(user.Email, target.ExpectedEmail, StringComparison.OrdinalIgnoreCase);

    private static ApplyPreparation FailedPreparation(ProvisioningOutcome outcome) =>
        new(outcome, null, null);

    private static string MaskEmail(string email)
    {
        var separator = email.IndexOf('@');
        var localPart = email[..separator];
        var maskedLocalPart = localPart.Length == 1
            ? "*"
            : $"{localPart[0]}***";
        return $"{maskedLocalPart}{email[separator..]}";
    }

    private static string CreateConfirmationPhrase(
        string userId,
        string email,
        SqlConnectionTarget target)
    {
        var identity = Encoding.UTF8.GetBytes(
            $"{userId}\n{email.ToUpperInvariant()}\n{target.Server.ToUpperInvariant()}\n{target.Database.ToUpperInvariant()}");
        var fingerprint = Convert.ToHexString(SHA256.HashData(identity))[..8];
        return $"GRANT ADMIN {fingerprint}";
    }

    private static ProvisioningResult Result(ProvisioningOutcome outcome) =>
        new(outcome, Array.Empty<string>());
}
