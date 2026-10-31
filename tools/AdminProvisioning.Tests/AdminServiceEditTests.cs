using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class AdminServiceEditTests
{
    [Theory]
    [InlineData((int)AddressArea.CenterCity, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(99, false)]
    public void Edit_address_validation_accepts_only_defined_non_none_values(int addressValue, bool isValid)
    {
        var model = new AdminEditVictimViewModel { Address = (AddressArea)addressValue };
        var context = new ValidationContext(model) { MemberName = nameof(model.Address) };
        var validationResults = new List<ValidationResult>();

        var isPropertyValid = Validator.TryValidateProperty(model.Address, context, validationResults);

        Assert.Equal(isValid, isPropertyValid);
    }

    [Theory]
    [InlineData(VictimStatus.Martyr)]
    [InlineData(VictimStatus.Missing)]
    [InlineData(VictimStatus.Prisoner)]
    public void Edit_load_and_update_preserve_system_fields_and_relationships(VictimStatus status)
    {
        using var context = CreateContext();
        var victim = CreateVictim(status);
        victim.RecordedAt = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        if (status == VictimStatus.Martyr)
        {
            victim.Gender = GenderType.Male;
            victim.MaritalStatus = SocialStatus.Married;
            victim.Spouses!.Add(new FamilySpouse
            {
                SpouseName = "Synthetic spouse",
                SpouseNationalId = "987654321",
                MarriageContractDate = new DateTime(2015, 1, 1)
            });
        }

        context.Victims.Add(victim);
        context.SaveChanges();
        var victimId = victim.VictimId;
        var recordedAt = victim.RecordedAt;
        var gender = victim.Gender;
        var maritalStatus = victim.MaritalStatus;
        var spouseId = victim.Spouses!.SingleOrDefault()?.Id;
        var service = CreateService(context);

        var lookup = service.GetVictimForEdit(victimId, status);
        Assert.Equal(AdminEditOutcome.Success, lookup.Outcome);
        Assert.NotNull(lookup.Model);
        Assert.Equal(victimId, context.Victims.Single().VictimId);
        Assert.Equal(status == VictimStatus.Martyr ? 1 : 0, lookup.Model!.SpouseCount);

        lookup.Model.FullName = "Updated synthetic name";
        lookup.Model.NationalId = "123456780";
        lookup.Model.Gender = GenderType.Female;
        lookup.Model.MaritalStatus = SocialStatus.Single;
        lookup.Model.Status = VictimStatus.Prisoner;
        lookup.Model.DisappearanceDate = new DateTime(2020, 1, 4);
        lookup.Model.LastKnownLocation = "Updated synthetic location";
        lookup.Model.ArrestDate = new DateTime(2020, 1, 4);
        lookup.Model.HealthStatusAfterArrest = "Updated synthetic health";

        var result = service.UpdateVictim(victimId, status, lookup.Model);

        Assert.Equal(AdminEditOutcome.Success, result.Outcome);
        var updated = context.Victims.Include(item => item.Spouses).Single(item => item.VictimId == victimId);
        Assert.Equal("Updated synthetic name", updated.FullName);
        Assert.Equal("123456780", updated.NationalId);
        Assert.Equal(status, updated.Status);
        Assert.Equal(recordedAt, updated.RecordedAt);
        Assert.Equal(gender, updated.Gender);
        Assert.Equal(maritalStatus, updated.MaritalStatus);
        Assert.Equal(spouseId, updated.Spouses!.SingleOrDefault()?.Id);
        Assert.Equal(
            status == VictimStatus.Martyr ? "Synthetic spouse" : null,
            updated.Spouses?.SingleOrDefault()?.SpouseName);
        Assert.Equal(status == VictimStatus.Martyr ? new DateTime(2020, 1, 3) : null,
            (updated as Martyr)?.MartyrdomDate);
        Assert.Equal(status == VictimStatus.Missing ? "Updated synthetic location" : null,
            (updated as Missing)?.LastKnownLocation);
        Assert.Equal(status == VictimStatus.Prisoner ? "Updated synthetic health" : null,
            (updated as Prisoner)?.HealthStatusAfterArrest);
    }

    [Fact]
    public void Edit_rejects_missing_and_wrong_type_records()
    {
        using var context = CreateContext();
        var martyr = CreateVictim(VictimStatus.Martyr);
        context.Victims.Add(martyr);
        context.SaveChanges();
        var service = CreateService(context);

        Assert.Equal(
            AdminEditOutcome.NotFound,
            service.GetVictimForEdit(9999, VictimStatus.Martyr).Outcome);
        Assert.Equal(
            AdminEditOutcome.WrongType,
            service.GetVictimForEdit(martyr.VictimId, VictimStatus.Missing).Outcome);

        var editModel = service.GetVictimForEdit(martyr.VictimId, VictimStatus.Martyr).Model!;
        Assert.Equal(
            AdminEditOutcome.WrongType,
            service.UpdateVictim(martyr.VictimId, VictimStatus.Missing, editModel).Outcome);
    }

    [Fact]
    public void Edit_rejects_invalid_data_without_persisting_changes()
    {
        using var context = CreateContext();
        var victim = CreateVictim(VictimStatus.Martyr);
        context.Victims.Add(victim);
        context.SaveChanges();
        var service = CreateService(context);
        var model = service.GetVictimForEdit(victim.VictimId, VictimStatus.Martyr).Model!;
        model.FullName = "Should not persist";
        model.NationalId = "invalid";

        var result = service.UpdateVictim(victim.VictimId, VictimStatus.Martyr, model);

        Assert.Equal(AdminEditOutcome.InvalidData, result.Outcome);
        Assert.Equal("Synthetic victim", context.Victims.Single().FullName);
    }

    [Fact]
    public void Edit_rejects_duplicate_national_id_without_persisting_changes()
    {
        using var context = CreateContext();
        var victim = CreateVictim(VictimStatus.Martyr);
        var otherVictim = CreateVictim(VictimStatus.Missing);
        otherVictim.NationalId = "987654321";
        context.Victims.AddRange(victim, otherVictim);
        context.SaveChanges();
        var service = CreateService(context);
        var model = service.GetVictimForEdit(victim.VictimId, VictimStatus.Martyr).Model!;
        model.FullName = "Should not persist";
        model.NationalId = otherVictim.NationalId;

        var result = service.UpdateVictim(victim.VictimId, VictimStatus.Martyr, model);

        Assert.Equal(AdminEditOutcome.InvalidData, result.Outcome);
        Assert.Contains(result.Errors!, error => error.MemberNames.Contains(nameof(model.NationalId)));
        Assert.Equal("Synthetic victim", context.Victims.Single(item => item.VictimId == victim.VictimId).FullName);
        Assert.Equal("987654321", context.Victims.Single(item => item.VictimId == otherVictim.VictimId).NationalId);
    }

    [Fact]
    public void Edit_detects_stale_version_instead_of_overwriting_another_update()
    {
        using var context = CreateContext();
        var victim = CreateVictim(VictimStatus.Martyr);
        context.Victims.Add(victim);
        context.SaveChanges();
        var service = CreateService(context);
        var model = service.GetVictimForEdit(victim.VictimId, VictimStatus.Martyr).Model!;
        context.Victims.Single().FullName = "Concurrent update";
        context.SaveChanges();
        model.FullName = "Stale edit";

        var result = service.UpdateVictim(victim.VictimId, VictimStatus.Martyr, model);

        Assert.Equal(AdminEditOutcome.ConcurrencyConflict, result.Outcome);
        Assert.Equal("Concurrent update", context.Victims.Single().FullName);
    }

    [Fact]
    public void Edit_rejects_a_modified_or_wrong_type_version_token()
    {
        using var context = CreateContext();
        var victim = CreateVictim(VictimStatus.Martyr);
        context.Victims.Add(victim);
        context.SaveChanges();
        var service = CreateService(context);
        var model = service.GetVictimForEdit(victim.VictimId, VictimStatus.Martyr).Model!;
        model.ConcurrencyToken = "modified-token";

        Assert.Equal(
            AdminEditOutcome.InvalidConcurrencyToken,
            service.UpdateVictim(victim.VictimId, VictimStatus.Martyr, model).Outcome);
        Assert.Equal(
            AdminEditOutcome.WrongType,
            service.UpdateVictim(victim.VictimId, VictimStatus.Missing, model).Outcome);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"admin-edit-{Guid.NewGuid():N}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static AdminService CreateService(ApplicationDbContext context) =>
        new(context, new EphemeralDataProtectionProvider());

    private static Victim CreateVictim(VictimStatus status)
    {
        var common = new
        {
            NationalId = "123456789",
            FullName = "Synthetic victim",
            BirthDate = new DateTime(1990, 1, 1),
            Gender = GenderType.Male,
            ProviderType = FinancialProviderType.Bank,
            SelectedBank = BankName.BankOfPalestine,
            FinancialAccountNumber = "synthetic-account",
            Address = AddressArea.CenterCity,
            MaritalStatus = SocialStatus.Single,
            PhoneNumber = "0590000000",
            HasChildrenUnder15 = false
        };

        return status switch
        {
            VictimStatus.Martyr => new Martyr
            {
                NationalId = common.NationalId,
                FullName = common.FullName,
                BirthDate = common.BirthDate,
                Gender = common.Gender,
                ProviderType = common.ProviderType,
                SelectedBank = common.SelectedBank,
                FinancialAccountNumber = common.FinancialAccountNumber,
                Address = common.Address,
                MaritalStatus = common.MaritalStatus,
                PhoneNumber = common.PhoneNumber,
                HasChildrenUnder15 = common.HasChildrenUnder15,
                MartyrdomDate = new DateTime(2020, 1, 3)
            },
            VictimStatus.Missing => new Missing
            {
                NationalId = common.NationalId,
                FullName = common.FullName,
                BirthDate = common.BirthDate,
                Gender = common.Gender,
                ProviderType = common.ProviderType,
                SelectedBank = common.SelectedBank,
                FinancialAccountNumber = common.FinancialAccountNumber,
                Address = common.Address,
                MaritalStatus = common.MaritalStatus,
                PhoneNumber = common.PhoneNumber,
                HasChildrenUnder15 = common.HasChildrenUnder15,
                DisappearanceDate = new DateTime(2020, 1, 3),
                LastKnownLocation = "Synthetic location"
            },
            VictimStatus.Prisoner => new Prisoner
            {
                NationalId = common.NationalId,
                FullName = common.FullName,
                BirthDate = common.BirthDate,
                Gender = common.Gender,
                ProviderType = common.ProviderType,
                SelectedBank = common.SelectedBank,
                FinancialAccountNumber = common.FinancialAccountNumber,
                Address = common.Address,
                MaritalStatus = common.MaritalStatus,
                PhoneNumber = common.PhoneNumber,
                HasChildrenUnder15 = common.HasChildrenUnder15,
                ArrestDate = new DateTime(2020, 1, 3),
                HealthStatusAfterArrest = "Synthetic health"
            },
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
    }
}
