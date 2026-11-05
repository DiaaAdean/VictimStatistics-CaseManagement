using System.Data.Common;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class AdminServiceTypeSwitchTests
{
    [Fact]
    public async Task Get_case_details_returns_null_when_victim_does_not_exist()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var service = new AdminService(context, new EphemeralDataProtectionProvider());

        var details = await service.GetCaseDetailsAsync(404);

        Assert.Null(details);
    }

    [Fact]
    public void Enum_select_list_preserves_display_names_and_falls_back_to_enum_name()
    {
        var displayedValues = AdminService.GetEnumSelectList<VictimStatus>()
            .Cast<SelectListItem>()
            .Select(item => item.Text)
            .ToArray();
        var plainValues = AdminService.GetEnumSelectList<UnannotatedStatus>()
            .Cast<SelectListItem>()
            .Select(item => item.Text)
            .ToArray();

        Assert.Contains("-- اختر الحالة --", displayedValues);
        Assert.Contains("Unannotated", plainValues);
    }

    [Fact]
    public async Task Application_model_creates_converters_for_regular_and_nullable_enums()
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);

        var victimEntity = context.Model.FindEntityType(typeof(Victim));
        Assert.NotNull(victimEntity);
        var regularEnumProperty = victimEntity.FindProperty(nameof(Victim.Gender));
        var nullableEnumProperty = victimEntity.FindProperty(nameof(Victim.SelectedBank));
        Assert.NotNull(regularEnumProperty);
        Assert.NotNull(nullableEnumProperty);
        var regularEnumConverter = regularEnumProperty.GetValueConverter();
        var nullableEnumConverter = nullableEnumProperty.GetValueConverter();

        Assert.Equal(typeof(string), regularEnumConverter?.ProviderClrType);
        Assert.Equal(typeof(string), nullableEnumConverter?.ProviderClrType);
    }

    [Fact]
    public async Task Missing_edit_token_distinguishes_null_location_from_empty_location()
    {
        await using var connection = await OpenConnectionAsync();
        await using (var seedContext = CreateContext(connection))
        {
            await seedContext.Database.EnsureCreatedAsync();
            var missing = (Missing)CreateVictim(VictimStatus.Missing);
            missing.LastKnownLocation = null;
            seedContext.Victims.Add(missing);
            await seedContext.SaveChangesAsync();
        }

        var dataProtectionProvider = new EphemeralDataProtectionProvider();
        AdminEditVictimViewModel editModel;
        int victimId;
        await using (var readContext = CreateContext(connection))
        {
            var missing = await readContext.Missings.SingleAsync();
            victimId = missing.VictimId;
            var lookup = new AdminService(readContext, dataProtectionProvider)
                .GetVictimForEdit(victimId, VictimStatus.Missing);
            Assert.Equal(AdminEditOutcome.Success, lookup.Outcome);
            editModel = Assert.IsType<AdminEditVictimViewModel>(lookup.Model);
        }

        await using (var changeContext = CreateContext(connection))
        {
            var missing = await changeContext.Missings.SingleAsync();
            missing.LastKnownLocation = string.Empty;
            await changeContext.SaveChangesAsync();
        }

        await using var updateContext = CreateContext(connection);
        var result = new AdminService(updateContext, dataProtectionProvider)
            .UpdateVictim(victimId, VictimStatus.Missing, editModel);

        Assert.Equal(AdminEditOutcome.ConcurrencyConflict, result.Outcome);
    }

    [Theory]
    [InlineData(VictimStatus.Martyr, VictimStatus.Missing)]
    [InlineData(VictimStatus.Martyr, VictimStatus.Prisoner)]
    [InlineData(VictimStatus.Missing, VictimStatus.Martyr)]
    [InlineData(VictimStatus.Missing, VictimStatus.Prisoner)]
    [InlineData(VictimStatus.Prisoner, VictimStatus.Martyr)]
    [InlineData(VictimStatus.Prisoner, VictimStatus.Missing)]
    public async Task Type_switch_saves_new_subtype_and_preserves_victim_and_spouses(
        VictimStatus oldStatus,
        VictimStatus newStatus)
    {
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var victim = CreateVictim(oldStatus);
        victim.Spouses!.Add(CreateSpouse());
        context.Victims.Add(victim);
        await context.SaveChangesAsync();

        var victimId = victim.VictimId;
        var spouseId = victim.Spouses.Single().Id;
        var model = CreateUpdateModel(victimId, newStatus, spouseId);
        var service = new AdminService(context, new EphemeralDataProtectionProvider());

        var result = await service.UpdatePersonAsync(model);

        Assert.True(result);
        var details = await service.GetCaseDetailsAsync(victimId);
        Assert.NotNull(details);
        Assert.Equal(newStatus, details.Status);
        Assert.Equal("Updated synthetic victim", details.FullName);

        await using var verifyContext = CreateContext(connection);
        var updated = await verifyContext.Victims
            .AsNoTracking()
            .Include(item => item.Spouses)
            .SingleAsync(item => item.VictimId == victimId);

        Assert.Equal(victimId, updated.VictimId);
        Assert.Equal(newStatus, updated.Status);
        Assert.Equal("Updated synthetic victim", updated.FullName);
        Assert.Equal(GenderType.Male, updated.Gender);
        Assert.Equal(SocialStatus.Married, updated.MaritalStatus);
        Assert.Equal(FinancialProviderType.Bank, updated.ProviderType);
        Assert.Equal(BankName.BankOfPalestine, updated.SelectedBank);
        Assert.Equal("updated-synthetic-account", updated.FinancialAccountNumber);
        Assert.Equal(AddressArea.CenterCity, updated.Address);
        Assert.Equal("0590000000", updated.PhoneNumber);
        Assert.Equal("0560000000", updated.PhoneNumber2);
        Assert.True(updated.IsDisplaced);
        Assert.Equal("Synthetic shelter", updated.DisplaceLocation);
        Assert.True(updated.HasLivingChildren);
        Assert.Equal(2, updated.LivingChildrenCount);
        Assert.True(updated.HasChildrenUnder15);
        Assert.Equal(1, updated.ChildrenUnder15Count);
        Assert.Equal(2, updated.Spouses!.Count);
        Assert.Contains(updated.Spouses, spouse =>
            spouse.Id == spouseId && spouse.SpouseName == "Updated synthetic spouse");
        Assert.Contains(updated.Spouses, spouse =>
            spouse.Id != spouseId && spouse.SpouseName == "Added synthetic spouse");

        switch (newStatus)
        {
            case VictimStatus.Martyr:
                var martyr = Assert.IsType<Martyr>(updated);
                Assert.Equal(new DateTime(2020, 1, 4), martyr.MartyrdomDate);
                Assert.Equal("Synthetic guardian", martyr.GuardianName);
                Assert.Equal(0, await verifyContext.Missings.CountAsync());
                Assert.Equal(0, await verifyContext.Prisoners.CountAsync());
                break;
            case VictimStatus.Missing:
                var missing = Assert.IsType<Missing>(updated);
                Assert.Equal(new DateTime(2020, 1, 5), missing.DisappearanceDate);
                Assert.Equal("Updated synthetic location", missing.LastKnownLocation);
                Assert.Equal(0, await verifyContext.Martyrs.CountAsync());
                Assert.Equal(0, await verifyContext.Prisoners.CountAsync());
                break;
            case VictimStatus.Prisoner:
                var prisoner = Assert.IsType<Prisoner>(updated);
                Assert.Equal(new DateTime(2020, 1, 6), prisoner.ArrestDate);
                Assert.Equal("Updated synthetic health", prisoner.HealthStatusAfterArrest);
                Assert.Equal(0, await verifyContext.Martyrs.CountAsync());
                Assert.Equal(0, await verifyContext.Missings.CountAsync());
                break;
        }
    }

    [Fact]
    public async Task Type_switch_rejects_status_that_does_not_match_the_actual_subtype()
    {
        await using var connection = await OpenConnectionAsync();
        int victimId;
        int spouseId;
        await using (var seedContext = CreateContext(connection))
        {
            await seedContext.Database.EnsureCreatedAsync();
            var victim = CreateVictim(VictimStatus.Martyr);
            victim.Spouses!.Add(CreateSpouse());
            seedContext.Victims.Add(victim);
            await seedContext.SaveChangesAsync();
            victimId = victim.VictimId;
            spouseId = victim.Spouses.Single().Id;
        }

        await using (var changeContext = CreateContext(connection))
        {
            await changeContext.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"Victims\" SET \"Status\" = {VictimStatus.Missing.ToString()} WHERE \"VictimId\" = {victimId}");
        }

        await using (var updateContext = CreateContext(connection))
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => new AdminService(updateContext, new EphemeralDataProtectionProvider())
                    .UpdatePersonAsync(CreateUpdateModel(victimId, VictimStatus.Prisoner, spouseId)));

            Assert.Equal(
                $"Victim Status does not match the actual TPT subtype for victim {victimId}.",
                exception.Message);
        }

        await using var verifyContext = CreateContext(connection);
        var unchanged = await verifyContext.Victims
            .AsNoTracking()
            .Include(item => item.Spouses)
            .SingleAsync(item => item.VictimId == victimId);

        Assert.Equal(VictimStatus.Missing, unchanged.Status);
        Assert.Equal("Synthetic victim", unchanged.FullName);
        Assert.IsType<Martyr>(unchanged);
        Assert.Single(unchanged.Spouses
            ?? throw new InvalidOperationException("Expected the victim to have a spouse collection."));
        Assert.Equal(1, await verifyContext.Martyrs.CountAsync(item => item.VictimId == victimId));
        Assert.Equal(0, await verifyContext.Missings.CountAsync(item => item.VictimId == victimId));
        Assert.Equal(0, await verifyContext.Prisoners.CountAsync(item => item.VictimId == victimId));
    }

    [Fact]
    public async Task Type_switch_rolls_back_when_new_subtype_insert_fails()
    {
        var commandInterceptor = new FailingCommandInterceptor("INSERT INTO [Missings]");
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection, commandInterceptor);
        await context.Database.EnsureCreatedAsync();
        var victim = CreateVictim(VictimStatus.Martyr);
        victim.Spouses!.Add(CreateSpouse());
        context.Victims.Add(victim);
        await context.SaveChangesAsync();

        var victimId = victim.VictimId;
        var spouseId = victim.Spouses.Single().Id;
        var service = new AdminService(context, new EphemeralDataProtectionProvider());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdatePersonAsync(CreateUpdateModel(victimId, VictimStatus.Missing, spouseId)));

        await AssertOriginalStateAsync(connection, victimId, spouseId, VictimStatus.Martyr);
        await AssertTrackedContextCanReloadAsync(context, victimId, spouseId, VictimStatus.Martyr);
    }

    [Fact]
    public async Task Type_switch_rolls_back_when_old_subtype_removal_fails()
    {
        var commandInterceptor = new FailingCommandInterceptor("DELETE FROM [Martyrs]");
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection, commandInterceptor);
        await context.Database.EnsureCreatedAsync();
        var victim = CreateVictim(VictimStatus.Martyr);
        victim.Spouses!.Add(CreateSpouse());
        context.Victims.Add(victim);
        await context.SaveChangesAsync();

        var victimId = victim.VictimId;
        var spouseId = victim.Spouses.Single().Id;
        var service = new AdminService(context, new EphemeralDataProtectionProvider());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdatePersonAsync(CreateUpdateModel(victimId, VictimStatus.Missing, spouseId)));

        await AssertOriginalStateAsync(connection, victimId, spouseId, VictimStatus.Martyr);
        await AssertTrackedContextCanReloadAsync(context, victimId, spouseId, VictimStatus.Martyr);
    }

    [Fact]
    public async Task Type_switch_rolls_back_subtype_changes_when_save_changes_fails()
    {
        var saveInterceptor = new FailingSaveChangesInterceptor();
        await using var connection = await OpenConnectionAsync();
        await using var context = CreateContext(connection, saveInterceptor);
        await context.Database.EnsureCreatedAsync();
        var victim = CreateVictim(VictimStatus.Martyr);
        victim.Spouses!.Add(CreateSpouse());
        context.Victims.Add(victim);
        await context.SaveChangesAsync();

        var victimId = victim.VictimId;
        var spouseId = victim.Spouses.Single().Id;
        saveInterceptor.ShouldFail = true;
        var service = new AdminService(context, new EphemeralDataProtectionProvider());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdatePersonAsync(CreateUpdateModel(victimId, VictimStatus.Missing, spouseId)));

        await AssertOriginalStateAsync(connection, victimId, spouseId, VictimStatus.Martyr);
        await AssertTrackedContextCanReloadAsync(context, victimId, spouseId, VictimStatus.Martyr);
    }

    private static async Task AssertTrackedContextCanReloadAsync(
        ApplicationDbContext context,
        int victimId,
        int spouseId,
        VictimStatus originalStatus)
    {
        var victim = await context.Victims
            .Include(item => item.Spouses)
            .SingleAsync(item => item.VictimId == victimId);

        Assert.Equal(originalStatus, victim.Status);
        Assert.Equal("Synthetic victim", victim.FullName);
        Assert.IsType<Martyr>(victim);
        var spouses = victim.Spouses
            ?? throw new InvalidOperationException("Expected the victim to have a spouse collection.");
        Assert.Single(spouses);
        Assert.Equal(spouseId, spouses.Single().Id);
        Assert.Equal("Synthetic spouse", spouses.Single().SpouseName);
    }

    private static async Task AssertOriginalStateAsync(
        SqliteConnection connection,
        int victimId,
        int spouseId,
        VictimStatus originalStatus)
    {
        await using var context = CreateContext(connection);
        var victim = await context.Victims
            .AsNoTracking()
            .Include(item => item.Spouses)
            .SingleAsync(item => item.VictimId == victimId);

        Assert.Equal(originalStatus, victim.Status);
        Assert.Equal("Synthetic victim", victim.FullName);
        var spouses = victim.Spouses
            ?? throw new InvalidOperationException("Expected the victim to have a spouse collection.");
        Assert.Single(spouses);
        Assert.Equal(spouseId, spouses.Single().Id);
        Assert.Equal("Synthetic spouse", spouses.Single().SpouseName);

        switch (originalStatus)
        {
            case VictimStatus.Martyr:
                Assert.IsType<Martyr>(victim);
                Assert.Equal(1, await context.Martyrs.CountAsync());
                Assert.Equal(0, await context.Missings.CountAsync());
                Assert.Equal(0, await context.Prisoners.CountAsync());
                break;
            case VictimStatus.Missing:
                Assert.IsType<Missing>(victim);
                Assert.Equal(1, await context.Missings.CountAsync());
                Assert.Equal(0, await context.Martyrs.CountAsync());
                Assert.Equal(0, await context.Prisoners.CountAsync());
                break;
            case VictimStatus.Prisoner:
                Assert.IsType<Prisoner>(victim);
                Assert.Equal(1, await context.Prisoners.CountAsync());
                Assert.Equal(0, await context.Martyrs.CountAsync());
                Assert.Equal(0, await context.Missings.CountAsync());
                break;
        }
    }

    private static PersonDetailsViewModel CreateUpdateModel(int victimId, VictimStatus status, int spouseId) =>
        new()
        {
            VictimId = victimId,
            FullName = "Updated synthetic victim",
            NationalId = "123456789",
            BirthDate = new DateTime(1990, 1, 1),
            Gender = GenderType.Male,
            Status = status,
            ProviderType = FinancialProviderType.Bank,
            SelectedBank = BankName.BankOfPalestine,
            FinancialAccountNumber = "updated-synthetic-account",
            Address = AddressArea.CenterCity,
            MaritalStatus = SocialStatus.Married,
            IsDisplaced = true,
            DisplaceLocation = "Synthetic shelter",
            HasLivingChildren = true,
            LivingChildrenCount = 2,
            HasChildrenUnder15 = true,
            ChildrenUnder15Count = 1,
            PhoneNumber = "0590000000",
            PhoneNumber2 = "0560000000",
            MartyrdomDate = new DateTime(2020, 1, 4),
            GuardianName = "Synthetic guardian",
            GuardianId = "987654321",
            GuardianPhone = "0560000000",
            DisappearanceDate = new DateTime(2020, 1, 5),
            LastKnownLocation = "Updated synthetic location",
            ArrestDate = new DateTime(2020, 1, 6),
            CurrentPrisonName = "Synthetic prison",
            HealthStatusAfterArrest = "Updated synthetic health",
            Spouses =
            [
                new FamilySpouse
                {
                    Id = spouseId,
                    SpouseName = "Updated synthetic spouse",
                    SpouseNationalId = "987654321",
                    MarriageContractDate = new DateTime(2015, 1, 1)
                },
                new FamilySpouse
                {
                    SpouseName = "Added synthetic spouse",
                    SpouseNationalId = "987654320",
                    MarriageContractDate = new DateTime(2016, 1, 1)
                }
            ]
        };

    private static Victim CreateVictim(VictimStatus status)
    {
        Victim victim = status switch
        {
            VictimStatus.Martyr => new Martyr
            {
                MartyrdomDate = new DateTime(2019, 1, 1),
                GuardianName = "Original guardian"
            },
            VictimStatus.Missing => new Missing
            {
                DisappearanceDate = new DateTime(2019, 1, 1),
                LastKnownLocation = "Original location"
            },
            VictimStatus.Prisoner => new Prisoner
            {
                ArrestDate = new DateTime(2019, 1, 1),
                HealthStatusAfterArrest = "Original health"
            },
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        victim.NationalId = "123456789";
        victim.FullName = "Synthetic victim";
        victim.BirthDate = new DateTime(1990, 1, 1);
        victim.Gender = GenderType.Male;
        victim.ProviderType = FinancialProviderType.Bank;
        victim.SelectedBank = BankName.BankOfPalestine;
        victim.FinancialAccountNumber = "synthetic-account";
        victim.Address = AddressArea.CenterCity;
        victim.MaritalStatus = SocialStatus.Married;
        victim.PhoneNumber = "0590000000";
        victim.HasChildrenUnder15 = false;
        return victim;
    }

    private static FamilySpouse CreateSpouse() =>
        new()
        {
            SpouseName = "Synthetic spouse",
            SpouseNationalId = "987654321",
            MarriageContractDate = new DateTime(2015, 1, 1)
        };

    private static async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private enum UnannotatedStatus
    {
        Unannotated
    }

    private static ApplicationDbContext CreateContext(
        SqliteConnection connection,
        params IInterceptor[] interceptors)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection);
        if (interceptors.Length > 0)
        {
            optionsBuilder.AddInterceptors(interceptors);
        }

        return new ApplicationDbContext(optionsBuilder.Options);
    }

    private sealed class FailingCommandInterceptor(string commandFragment) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains(commandFragment, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Synthetic database command failure.");
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed class FailingSaveChangesInterceptor : SaveChangesInterceptor
    {
        public bool ShouldFail { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                throw new InvalidOperationException("Synthetic SaveChanges failure.");
            }

            return ValueTask.FromResult(result);
        }
    }
}
