using Microsoft.AspNetCore.Identity;
using VictimStatistics.Data;

namespace VictimStatistics.AdminProvisioning;

public sealed class IdentityAdminProvisioningStore(
    UserManager<IdentityUser> userManager,
    RoleManager<IdentityRole> roleManager) : IAdminProvisioningStore
{
    public async Task<ProvisioningUser?> FindUserAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        return user is null
            ? null
            : new ProvisioningUser(user.Id, user.Email, user.EmailConfirmed);
    }

    public Task<bool> RoleExistsAsync(string roleName) =>
        roleManager.RoleExistsAsync(roleName);

    public async Task<IdentityOperationResult> CreateRoleAsync(string roleName)
    {
        var result = await roleManager.CreateAsync(new IdentityRole(roleName));
        return ConvertResult(result);
    }

    public async Task<bool> IsInRoleAsync(string userId, string roleName)
    {
        var user = await userManager.FindByIdAsync(userId);
        return user is not null && await userManager.IsInRoleAsync(user, roleName);
    }

    public async Task<IdentityOperationResult> AddToRoleAsync(
        string userId,
        string expectedEmail,
        string roleName)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null
            || !string.Equals(user.Id, userId, StringComparison.Ordinal)
            || !string.Equals(user.Email, expectedEmail, StringComparison.OrdinalIgnoreCase)
            || !user.EmailConfirmed)
        {
            return IdentityOperationResult.Failure(["TargetIdentityChanged"]);
        }

        return ConvertResult(await userManager.AddToRoleAsync(user, roleName));
    }

    private static IdentityOperationResult ConvertResult(IdentityResult result) =>
        result.Succeeded
            ? IdentityOperationResult.Success()
            : IdentityOperationResult.Failure(result.Errors.Select(error => error.Code));
}
