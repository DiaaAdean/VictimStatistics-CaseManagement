using VictimStatistics.AdminProvisioning;
using VictimStatistics.Data;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class AdminProvisioningServiceTests
{
    private static readonly ProvisioningTarget Target = new("target-id", "admin@example.test");
    private static readonly SqlConnectionTarget DatabaseTarget = ParseDatabaseTarget();

    [Fact]
    public async Task Check_reports_missing_user_without_writes()
    {
        var store = new FakeStore();

        var check = await CreateService(store).CheckAsync(Target);

        Assert.False(check.UserFound);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Apply_does_not_create_role_when_user_is_missing()
    {
        var store = new FakeStore();

        var result = await CreateService(store).ApplyAsync(Target, string.Empty);

        Assert.Equal(ProvisioningOutcome.UserNotFound, result.Outcome);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Apply_rejects_mismatched_email_without_writes()
    {
        var store = new FakeStore
        {
            User = new ProvisioningUser(Target.UserId, "different@example.test", true)
        };

        var result = await CreateService(store).ApplyAsync(Target, string.Empty);

        Assert.Equal(ProvisioningOutcome.IdentityMismatch, result.Outcome);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Apply_rejects_mismatched_user_id_without_writes()
    {
        var store = new FakeStore
        {
            User = new ProvisioningUser("different-id", Target.ExpectedEmail, true),
            ReturnUserRegardlessOfId = true
        };

        var result = await CreateService(store).ApplyAsync(Target, string.Empty);

        Assert.Equal(ProvisioningOutcome.IdentityMismatch, result.Outcome);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task PrepareApply_returns_masked_identity_and_identity_bound_phrase()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };

        var preparation = await CreateService(store).PrepareApplyAsync(Target);

        Assert.True(preparation.CanApply);
        Assert.Equal("a***@example.test", preparation.MaskedEmail);
        Assert.StartsWith("GRANT ADMIN ", preparation.ConfirmationPhrase);
        Assert.DoesNotContain(Target.UserId, preparation.ConfirmationPhrase);
        Assert.DoesNotContain(Target.ExpectedEmail, preparation.ConfirmationPhrase);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Confirmation_phrase_is_bound_to_the_database_target()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };
        var alternateDatabaseTarget = ParseDatabaseTarget(
            "Server=other-synthetic-sql;Database=other-synthetic-db");

        var first = await CreateService(store).PrepareApplyAsync(Target);
        var second = await new AdminProvisioningService(store, alternateDatabaseTarget)
            .PrepareApplyAsync(Target);

        Assert.NotEqual(first.ConfirmationPhrase, second.ConfirmationPhrase);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task PrepareApply_rejects_target_mismatch_without_confirmation()
    {
        var store = new FakeStore
        {
            User = new ProvisioningUser(Target.UserId, "different@example.test", true)
        };

        var preparation = await CreateService(store).PrepareApplyAsync(Target);

        Assert.False(preparation.CanApply);
        Assert.Equal(ProvisioningOutcome.IdentityMismatch, preparation.Failure);
        Assert.Null(preparation.ConfirmationPhrase);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Apply_accepts_confirmation_bound_to_verified_target()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };
        var service = CreateService(store);
        var preparation = await service.PrepareApplyAsync(Target);

        var result = await service.ApplyAsync(Target, preparation.ConfirmationPhrase!);

        Assert.Equal(ProvisioningOutcome.Applied, result.Outcome);
    }

    [Fact]
    public async Task Apply_rejects_incorrect_confirmation_without_writes()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };
        var service = CreateService(store);
        var preparation = await service.PrepareApplyAsync(Target);

        var result = await service.ApplyAsync(Target, preparation.ConfirmationPhrase + "X");

        Assert.Equal(ProvisioningOutcome.InvalidConfirmation, result.Outcome);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Check_reports_role_missing_without_creating_it()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };

        var check = await CreateService(store).CheckAsync(Target);

        Assert.True(check.IdentityMatches);
        Assert.False(check.AdminRoleExists);
        Assert.False(check.IsAdmin);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Apply_creates_missing_role_and_assigns_only_target_user()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };

        var service = CreateService(store);
        var result = await ApplyWithConfirmation(service);

        Assert.Equal(ProvisioningOutcome.Applied, result.Outcome);
        Assert.Contains("create-role:Admin", store.Writes);
        Assert.Contains("add-role:target-id:Admin", store.Writes);
        Assert.DoesNotContain(store.Writes, write => write.Contains("other", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Apply_does_not_duplicate_existing_membership()
    {
        var store = new FakeStore
        {
            User = ConfirmedTargetUser(),
            RoleExists = true,
            IsAdmin = true
        };

        var service = CreateService(store);
        var result = await ApplyWithConfirmation(service);

        Assert.Equal(ProvisioningOutcome.AlreadyAdmin, result.Outcome);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public async Task Apply_stops_when_identity_role_creation_fails()
    {
        var store = new FakeStore
        {
            User = ConfirmedTargetUser(),
            CreateRoleResult = IdentityOperationResult.Failure(["RoleStoreFailure"])
        };

        var service = CreateService(store);
        var result = await ApplyWithConfirmation(service);

        Assert.Equal(ProvisioningOutcome.RoleCreationFailed, result.Outcome);
        Assert.Equal(new[] { "RoleStoreFailure" }, result.ErrorCodes);
        Assert.DoesNotContain(store.Writes, write => write.StartsWith("add-role:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Apply_reports_identity_membership_failure()
    {
        var store = new FakeStore
        {
            User = ConfirmedTargetUser(),
            RoleExists = true,
            AddToRoleResult = IdentityOperationResult.Failure(["ConcurrencyFailure"])
        };

        var service = CreateService(store);
        var result = await ApplyWithConfirmation(service);

        Assert.Equal(ProvisioningOutcome.RoleAssignmentFailed, result.Outcome);
        Assert.Equal(new[] { "ConcurrencyFailure" }, result.ErrorCodes);
    }

    [Fact]
    public async Task Apply_retry_after_partial_failure_does_not_recreate_role()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };
        store.AddToRoleResults.Enqueue(IdentityOperationResult.Failure(["TransientFailure"]));
        store.AddToRoleResults.Enqueue(IdentityOperationResult.Success());
        var service = CreateService(store);
        var preparation = await service.PrepareApplyAsync(Target);

        var firstAttempt = await service.ApplyAsync(Target, preparation.ConfirmationPhrase!);
        var retry = await service.ApplyAsync(Target, preparation.ConfirmationPhrase!);

        Assert.Equal(ProvisioningOutcome.RoleAssignmentFailed, firstAttempt.Outcome);
        Assert.Equal(ProvisioningOutcome.Applied, retry.Outcome);
        Assert.Single(store.Writes, write => write == "create-role:Admin");
        Assert.Equal(2, store.Writes.Count(write => write == "add-role:target-id:Admin"));
    }

    [Fact]
    public async Task Apply_uses_existing_role_without_creating_it_again()
    {
        var store = new FakeStore
        {
            User = ConfirmedTargetUser(),
            RoleExists = true
        };

        var service = CreateService(store);
        var result = await ApplyWithConfirmation(service);

        Assert.Equal(ProvisioningOutcome.Applied, result.Outcome);
        Assert.DoesNotContain("create-role:Admin", store.Writes);
        Assert.Contains("add-role:target-id:Admin", store.Writes);
    }

    [Fact]
    public async Task Apply_requires_confirmed_account()
    {
        var store = new FakeStore
        {
            User = new ProvisioningUser(Target.UserId, Target.ExpectedEmail, false)
        };

        var service = CreateService(store);
        var result = await ApplyWithConfirmation(service);

        Assert.Equal(ProvisioningOutcome.EmailNotConfirmed, result.Outcome);
        Assert.Empty(store.Writes);
    }

    private static ProvisioningUser ConfirmedTargetUser() =>
        new(Target.UserId, Target.ExpectedEmail, true);

    private static AdminProvisioningService CreateService(FakeStore store) =>
        new(store, DatabaseTarget);

    private static SqlConnectionTarget ParseDatabaseTarget(
        string connectionString = "Server=synthetic-sql;Database=synthetic-db")
    {
        var parsed = SqlConnectionTargetParser.TryParse(
            connectionString,
            out var target,
            out _);
        if (!parsed || target is null)
        {
            throw new InvalidOperationException("Synthetic test target was invalid.");
        }

        return target;
    }

    [Fact]
    public async Task Target_mismatch_is_rejected_before_any_role_write()
    {
        var store = new FakeStore { User = ConfirmedTargetUser() };
        var validTarget = ProvisioningDatabaseTargetValidator.TryValidate(
            "Server=synthetic-actual;Database=synthetic-db",
            "synthetic-expected",
            "synthetic-db",
            out var databaseTarget,
            out _);

        if (validTarget && databaseTarget is not null)
        {
            var service = new AdminProvisioningService(store, databaseTarget);
            await ApplyWithConfirmation(service);
        }

        Assert.False(validTarget);
        Assert.Null(databaseTarget);
        Assert.Empty(store.Writes);
    }

    private static async Task<ProvisioningResult> ApplyWithConfirmation(
        AdminProvisioningService service)
    {
        var preparation = await service.PrepareApplyAsync(Target);
        return await service.ApplyAsync(Target, preparation.ConfirmationPhrase ?? string.Empty);
    }

    private sealed class FakeStore : IAdminProvisioningStore
    {
        public ProvisioningUser? User { get; init; }
        public bool RoleExists { get; set; }
        public bool IsAdmin { get; set; }
        public bool ReturnUserRegardlessOfId { get; init; }
        public IdentityOperationResult CreateRoleResult { get; init; } = IdentityOperationResult.Success();
        public IdentityOperationResult AddToRoleResult { get; init; } = IdentityOperationResult.Success();
        public List<string> Writes { get; } = [];
        public Queue<IdentityOperationResult> AddToRoleResults { get; } = new();

        public Task<ProvisioningUser?> FindUserAsync(string userId) =>
            Task.FromResult(ReturnUserRegardlessOfId || User?.Id == userId ? User : null);

        public Task<bool> RoleExistsAsync(string roleName) => Task.FromResult(RoleExists);

        public Task<IdentityOperationResult> CreateRoleAsync(string roleName)
        {
            Writes.Add($"create-role:{roleName}");
            if (CreateRoleResult.Succeeded)
            {
                RoleExists = true;
            }

            return Task.FromResult(CreateRoleResult);
        }

        public Task<bool> IsInRoleAsync(string userId, string roleName) =>
            Task.FromResult(IsAdmin && userId == User?.Id);

        public Task<IdentityOperationResult> AddToRoleAsync(string userId, string expectedEmail, string roleName)
        {
            Writes.Add($"add-role:{userId}:{roleName}");
            var result = AddToRoleResults.TryDequeue(out var queuedResult)
                ? queuedResult
                : AddToRoleResult;
            if (result.Succeeded)
            {
                IsAdmin = true;
            }

            return Task.FromResult(result);
        }
    }
}
