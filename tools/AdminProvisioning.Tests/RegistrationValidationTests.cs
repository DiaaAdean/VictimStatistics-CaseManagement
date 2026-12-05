using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Controllers;
using VictimStatistics.Models;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class RegistrationValidationTests
{
    [Fact]
    public void Martyr_requires_guardian_fields_when_children_under_fifteen_are_present()
    {
        var model = ValidMartyr();
        model.HasLivingChildren = true;
        model.LivingChildrenCount = 1;
        model.HasChildrenUnder15 = true;
        model.ChildrenUnder15Count = 1;

        var errors = Validate(model);

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(model.GuardianName)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(model.GuardianId)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(model.GuardianPhone)));
    }

    [Fact]
    public void Missing_requires_displacement_location_and_child_counts_server_side()
    {
        var model = ValidMissing();
        model.IsDisplaced = true;
        model.HasLivingChildren = true;
        model.HasChildrenUnder15 = true;

        var errors = Validate(model);

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(model.DisplaceLocation)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(model.LivingChildrenCount)));
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(model.ChildrenUnder15Count)));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void Martyr_child_data_validation_preserves_the_shared_relationship_rule(
        bool hasLivingChildren,
        bool hasChildrenUnder15,
        bool isValid)
    {
        var model = ValidMartyrWithChildren(hasLivingChildren, hasChildrenUnder15);

        Assert.Equal(isValid, !Validate(model).Any(error =>
            error.MemberNames.Contains(nameof(model.HasChildrenUnder15))));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void Missing_child_data_validation_preserves_the_shared_relationship_rule(
        bool hasLivingChildren,
        bool hasChildrenUnder15,
        bool isValid)
    {
        var model = ValidMissingWithChildren(hasLivingChildren, hasChildrenUnder15);

        Assert.Equal(isValid, !Validate(model).Any(error =>
            error.MemberNames.Contains(nameof(model.HasChildrenUnder15))));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void Prisoner_child_data_validation_preserves_the_shared_relationship_rule(
        bool hasLivingChildren,
        bool hasChildrenUnder15,
        bool isValid)
    {
        var model = ValidPrisonerWithChildren(hasLivingChildren, hasChildrenUnder15);

        Assert.Equal(isValid, !Validate(model).Any(error =>
            error.MemberNames.Contains(nameof(model.HasChildrenUnder15))));
    }

    [Fact]
    public void Prisoner_requires_the_selected_bank_for_bank_provider()
    {
        var model = ValidPrisoner();
        model.SelectedBank = BankName.None;

        var errors = Validate(model);

        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(model.SelectedBank)));
    }

    [Fact]
    public void Married_person_requires_complete_spouse_data()
    {
        var model = ValidMissing();
        model.MaritalStatus = SocialStatus.Married;
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "bad-id",
                MarriageContractDate = null
            }
        ];

        var errors = Validate(model);

        Assert.Contains(errors, error => error.MemberNames.Contains("Spouses[0].SpouseNationalId"));
        Assert.Contains(errors, error => error.MemberNames.Contains("Spouses[0].MarriageContractDate"));
    }

    [Fact]
    public void Married_person_requires_at_least_one_spouse()
    {
        var model = ValidMissing();
        model.MaritalStatus = SocialStatus.Married;

        var errors = Validate(model);

        Assert.Contains(errors, error => error.MemberNames.Contains("Spouses"));
    }

    [Fact]
    public void Female_cannot_select_polygamous_marital_status()
    {
        var model = ValidMissing();
        model.Gender = GenderType.Female;
        model.MaritalStatus = SocialStatus.Polygamous;
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "987654321",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ];

        Assert.Contains(
            Validate(model),
            error => error.MemberNames.Contains(nameof(model.MaritalStatus))
                && error.ErrorMessage == "حالة متعدد متاحة للذكور فقط.");
    }

    [Fact]
    public void Male_can_select_polygamous_marital_status()
    {
        var model = ValidMissing();
        model.Gender = GenderType.Male;
        model.MaritalStatus = SocialStatus.Polygamous;
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "987654321",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ];

        Assert.Empty(Validate(model));
    }

    [Fact]
    public void Arabic_and_persian_digits_are_canonicalized_before_server_validation()
    {
        var model = ValidMissing();
        model.NationalId = "١2۳٤٥6٧٨٩";
        model.PhoneNumber = "٠٥٩١٢٣٤٥٦٧";
        model.MaritalStatus = SocialStatus.Married;
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "١٢۳٤٥٦٧٨٩",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ];

        Assert.Equal("123456789", model.NationalId);
        Assert.Equal("0591234567", model.PhoneNumber);
        Assert.Equal("123456789", model.Spouses[0].SpouseNationalId);
        Assert.Empty(Validate(model));
    }

    [Fact]
    public void Localized_digit_normalization_does_not_change_identity_validation_rules()
    {
        var model = ValidMissing();
        model.NationalId = "٠١٢٣٤٥٦٧٨";

        Assert.Equal("012345678", model.NationalId);
        Assert.Contains(
            Validate(model),
            error => error.MemberNames.Contains(nameof(model.NationalId)));
    }

    [Fact]
    public void Localized_guardian_identity_and_phone_digits_are_canonicalized()
    {
        var model = ValidMartyr();
        model.HasLivingChildren = true;
        model.LivingChildrenCount = 1;
        model.HasChildrenUnder15 = true;
        model.ChildrenUnder15Count = 1;
        model.MaritalStatus = SocialStatus.Married;
        model.GuardianName = "Synthetic Guardian";
        model.GuardianId = "١٢۳٤٥٦٧٨٩";
        model.GuardianPhone = "٠٥٩١٢٣٤٥٦٧";
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "١٢۳٤٥٦٧٨٩",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ];

        Assert.Equal("123456789", model.GuardianId);
        Assert.Equal("0591234567", model.GuardianPhone);
        Assert.Empty(Validate(model));
    }

    [Fact]
    public void Save_martyr_rejects_duplicate_before_writing()
    {
        var service = new FakeVictimService { IsDuplicate = true };
        var result = new MartyrController(service).SaveMartyr(ValidMartyr());

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, service.SaveCalls);
    }

    [Fact]
    public void Save_martyr_rejects_identity_not_in_registry_before_writing()
    {
        var service = new FakeVictimService { IsIdentityAccepted = false };
        var result = new MartyrController(service).SaveMartyr(ValidMartyr());

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, service.SaveCalls);
    }

    [Fact]
    public void Save_missing_rejects_duplicate_before_writing()
    {
        var identityService = new FakeVictimService { IsDuplicate = true };
        var recordService = new FakeMissingService();
        var result = new MissingController(recordService, identityService).SaveMissing(ValidMissing());

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, recordService.SaveCalls);
    }

    [Fact]
    public void Save_missing_rejects_identity_not_in_registry_before_writing()
    {
        var identityService = new FakeVictimService { IsIdentityAccepted = false };
        var recordService = new FakeMissingService();
        var result = new MissingController(recordService, identityService).SaveMissing(ValidMissing());

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, recordService.SaveCalls);
    }

    [Fact]
    public void Save_prisoner_rejects_duplicate_before_writing()
    {
        var identityService = new FakeVictimService { IsDuplicate = true };
        var recordService = new FakePrisonerService();
        var result = new PrisonerController(recordService, identityService).SavePrisoner(ValidPrisoner());

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, recordService.SaveCalls);
    }

    [Fact]
    public void Save_prisoner_rejects_identity_not_in_registry_before_writing()
    {
        var identityService = new FakeVictimService { IsIdentityAccepted = false };
        var recordService = new FakePrisonerService();
        var result = new PrisonerController(recordService, identityService).SavePrisoner(ValidPrisoner());

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, recordService.SaveCalls);
    }

    [Fact]
    public void Save_martyr_does_not_write_when_guardian_validation_fails()
    {
        var service = new FakeVictimService();
        var model = ValidMartyr();
        model.HasLivingChildren = true;
        model.LivingChildrenCount = 1;
        model.HasChildrenUnder15 = true;
        model.ChildrenUnder15Count = 1;

        var errors = Validate(model);
        var controller = new MartyrController(service);
        foreach (var error in errors)
        {
            foreach (var memberName in error.MemberNames)
            {
                controller.ModelState.AddModelError(memberName, error.ErrorMessage!);
            }
        }

        var result = controller.SaveMartyr(model);

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, service.SaveCalls);
    }

    private static List<ValidationResult> Validate(object model)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true);
        return errors;
    }

    private static MartyrViewModel ValidMartyr() => new()
    {
        NationalId = "123456789",
        FullName = "Synthetic Martyr",
        BirthDate = new DateTime(1990, 1, 1),
        Gender = GenderType.Male,
        ProviderType = FinancialProviderType.Bank,
        SelectedBank = BankName.BankOfPalestine,
        FinancialAccountNumber = "synthetic-account",
        Address = AddressArea.CenterCity,
        PhoneNumber = "0591234567",
        MartyrdomDate = new DateTime(2020, 1, 1),
        MaritalStatus = SocialStatus.Single
    };

    private static MartyrViewModel ValidMartyrWithChildren(bool hasLivingChildren, bool hasChildrenUnder15)
    {
        var model = ValidMartyr();
        var children = ChildData(hasLivingChildren, hasChildrenUnder15);
        model.HasLivingChildren = children.HasLivingChildren;
        model.LivingChildrenCount = children.LivingChildrenCount;
        model.HasChildrenUnder15 = children.HasChildrenUnder15;
        model.ChildrenUnder15Count = children.ChildrenUnder15Count;
        model.MaritalStatus = SocialStatus.Married;
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "987654321",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ];
        if (hasChildrenUnder15)
        {
            model.GuardianName = "Synthetic Guardian";
            model.GuardianId = "987654321";
            model.GuardianPhone = "0591234567";
        }

        return model;
    }

    private static MissingViewModel ValidMissing() => new()
    {
        NationalId = "123456789",
        FullName = "Synthetic Missing",
        BirthDate = new DateTime(1990, 1, 1),
        Gender = GenderType.Male,
        ProviderType = FinancialProviderType.Bank,
        SelectedBank = BankName.BankOfPalestine,
        FinancialAccountNumber = "synthetic-account",
        Address = AddressArea.CenterCity,
        PhoneNumber = "0591234567",
        DisappearanceDate = new DateTime(2020, 1, 1),
        LastKnownLocation = "Synthetic location",
        MaritalStatus = SocialStatus.Single
    };

    private static MissingViewModel ValidMissingWithChildren(bool hasLivingChildren, bool hasChildrenUnder15)
    {
        var model = ValidMissing();
        var children = ChildData(hasLivingChildren, hasChildrenUnder15);
        model.HasLivingChildren = children.HasLivingChildren;
        model.LivingChildrenCount = children.LivingChildrenCount;
        model.HasChildrenUnder15 = children.HasChildrenUnder15;
        model.ChildrenUnder15Count = children.ChildrenUnder15Count;
        model.MaritalStatus = SocialStatus.Married;
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "987654321",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ];
        return model;
    }

    private static PrisonerViewModel ValidPrisoner() => new()
    {
        NationalId = "123456789",
        FullName = "Synthetic Prisoner",
        BirthDate = new DateTime(1990, 1, 1),
        Gender = GenderType.Male,
        ProviderType = FinancialProviderType.Bank,
        SelectedBank = BankName.BankOfPalestine,
        FinancialAccountNumber = "synthetic-account",
        Address = AddressArea.CenterCity,
        PhoneNumber = "0591234567",
        ArrestDate = new DateTime(2020, 1, 1),
        HealthStatusAfterArrest = "Synthetic status",
        MaritalStatus = SocialStatus.Single
    };

    private static PrisonerViewModel ValidPrisonerWithChildren(bool hasLivingChildren, bool hasChildrenUnder15)
    {
        var model = ValidPrisoner();
        var children = ChildData(hasLivingChildren, hasChildrenUnder15);
        model.HasLivingChildren = children.HasLivingChildren;
        model.LivingChildrenCount = children.LivingChildrenCount;
        model.HasChildrenUnder15 = children.HasChildrenUnder15;
        model.ChildrenUnder15Count = children.ChildrenUnder15Count;
        model.MaritalStatus = SocialStatus.Married;
        model.Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic Spouse",
                SpouseNationalId = "987654321",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ];
        return model;
    }

    private static (
        bool HasLivingChildren,
        int? LivingChildrenCount,
        bool HasChildrenUnder15,
        int? ChildrenUnder15Count) ChildData(
        bool hasLivingChildren,
        bool hasChildrenUnder15)
    {
        return (
            hasLivingChildren,
            hasLivingChildren ? 2 : null,
            hasChildrenUnder15,
            hasChildrenUnder15 ? 1 : null);
    }

    private sealed class FakeVictimService : IVictimService
    {
        public bool IsDuplicate { get; init; }
        public bool IsIdentityAccepted { get; init; } = true;
        public int SaveCalls { get; private set; }

        public bool CheckIdentityInCivilRegistry(string nationalId) => IsIdentityAccepted;
        public bool IsAlreadyRegistered(string nationalId) => IsDuplicate;

        public bool SaveMartyrData(MartyrViewModel model)
        {
            SaveCalls++;
            return true;
        }
    }

    private sealed class FakeMissingService : IMissingService
    {
        public int SaveCalls { get; private set; }

        public bool SaveMissingData(MissingViewModel model)
        {
            SaveCalls++;
            return true;
        }
    }

    private sealed class FakePrisonerService : IPrisonerService
    {
        public int SaveCalls { get; private set; }

        public bool SavePrisonerData(PrisonerViewModel model)
        {
            SaveCalls++;
            return true;
        }

        public bool SavePrisonerData(MissingViewModel model)
        {
            SaveCalls++;
            return true;
        }
    }
}
