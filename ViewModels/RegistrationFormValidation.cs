using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using VictimStatistics.Models;

namespace VictimStatistics.ViewModels;

internal static class RegistrationFormValidation
{
    private static readonly Regex NationalIdPattern = new("^[1-9][0-9]{8}$", RegexOptions.CultureInvariant);

    public static IEnumerable<ValidationResult> Validate(
        bool isDisplaced,
        string? displacementLocation,
        bool hasLivingChildren,
        int? livingChildrenCount,
        bool hasChildrenUnder15,
        int? childrenUnder15Count,
        FinancialProviderType providerType,
        BankName? selectedBank,
        WalletProvider? selectedWallet,
        GenderType gender,
        SocialStatus maritalStatus,
        IEnumerable<(string? Name, string? NationalId, DateTime? MarriageDate)> spouses)
    {
        if (!Enum.IsDefined(gender) || gender == GenderType.None)
        {
            yield return Error("اختر الجنس.", "Gender");
        }

        if (!Enum.IsDefined(maritalStatus) || maritalStatus == SocialStatus.None)
        {
            yield return Error("اختر الحالة الاجتماعية.", "MaritalStatus");
        }
        else if (gender == GenderType.Female && maritalStatus == SocialStatus.Polygamous)
        {
            yield return Error("حالة متعدد متاحة للذكور فقط.", "MaritalStatus");
        }

        if (providerType is not FinancialProviderType.Bank and not FinancialProviderType.Wallet)
        {
            yield return Error("اختر نوع الحساب.", "ProviderType");
        }

        if (isDisplaced && string.IsNullOrWhiteSpace(displacementLocation))
        {
            yield return Error("مكان النزوح مطلوب عند تحديد أن العائلة نازحة.", "DisplaceLocation");
        }
        else if (!isDisplaced && !string.IsNullOrWhiteSpace(displacementLocation))
        {
            yield return Error("لا يمكن إدخال مكان نزوح إذا لم تكن العائلة نازحة.", "DisplaceLocation");
        }

        if (maritalStatus == SocialStatus.Single && hasLivingChildren)
        {
            yield return Error("لا يمكن تسجيل أبناء لحالة أعزب أو عزباء.", "HasLivingChildren");
        }

        foreach (var childError in ValidateChildData(
                     hasLivingChildren,
                     livingChildrenCount,
                     hasChildrenUnder15,
                     childrenUnder15Count))
        {
            yield return childError;
        }

        if (providerType == FinancialProviderType.Bank)
        {
            if (!selectedBank.HasValue
                || selectedBank.Value == BankName.None
                || !Enum.IsDefined(selectedBank.Value))
            {
                yield return Error("اختر البنك.", "SelectedBank");
            }

            if (selectedWallet.HasValue && selectedWallet.Value != WalletProvider.None)
            {
                yield return Error("لا يمكن اختيار محفظة عند تحديد حساب بنكي.", "SelectedWallet");
            }
        }
        else if (providerType == FinancialProviderType.Wallet)
        {
            if (!selectedWallet.HasValue
                || selectedWallet.Value == WalletProvider.None
                || !Enum.IsDefined(selectedWallet.Value))
            {
                yield return Error("اختر المحفظة.", "SelectedWallet");
            }

            if (selectedBank.HasValue && selectedBank.Value != BankName.None)
            {
                yield return Error("لا يمكن اختيار بنك عند تحديد محفظة.", "SelectedBank");
            }
        }

        var spouseList = spouses.ToList();
        var requiresSpouse = (gender == GenderType.Male
                && maritalStatus is SocialStatus.Married or SocialStatus.Polygamous)
            || (gender == GenderType.Female && maritalStatus == SocialStatus.Married);
        var maxSpouses = gender == GenderType.Male && maritalStatus == SocialStatus.Polygamous ? 4 : 1;

        if (requiresSpouse && spouseList.Count == 0)
        {
            yield return Error("بيانات الزوج أو الزوجة مطلوبة للحالة الاجتماعية المحددة.", "Spouses");
        }

        if (!requiresSpouse && spouseList.Count > 0)
        {
            yield return Error("لا يمكن إدخال بيانات زوج أو زوجة للحالة الاجتماعية المحددة.", "Spouses");
        }

        if (spouseList.Count > maxSpouses)
        {
            yield return Error($"الحد الأقصى لعدد الأزواج أو الزوجات هو {maxSpouses}.", "Spouses");
        }

        for (var index = 0; index < spouseList.Count; index++)
        {
            var spouse = spouseList[index];
            if (string.IsNullOrWhiteSpace(spouse.Name))
            {
                yield return Error("اسم الزوج أو الزوجة مطلوب.", $"Spouses[{index}].SpouseName");
            }

            if (string.IsNullOrWhiteSpace(spouse.NationalId)
                || !NationalIdPattern.IsMatch(spouse.NationalId))
            {
                yield return Error("رقم هوية الزوج أو الزوجة غير صحيح.", $"Spouses[{index}].SpouseNationalId");
            }

            if (spouse.MarriageDate is null)
            {
                yield return Error("تاريخ عقد الزواج مطلوب.", $"Spouses[{index}].MarriageContractDate");
            }
        }
    }

    internal static IEnumerable<ValidationResult> ValidateChildData(
        bool hasLivingChildren,
        int? livingChildrenCount,
        bool hasChildrenUnder15,
        int? childrenUnder15Count)
    {
        if (hasLivingChildren && livingChildrenCount is null)
        {
            yield return Error("عدد الأبناء الأحياء مطلوب.", "LivingChildrenCount");
        }
        else if (!hasLivingChildren && livingChildrenCount.HasValue)
        {
            yield return Error("لا يمكن إدخال عدد الأبناء دون تحديد وجود أبناء أحياء.", "LivingChildrenCount");
        }

        if (hasChildrenUnder15 && !hasLivingChildren)
        {
            yield return Error("لا يمكن تحديد أبناء دون 15 سنة دون وجود أبناء أحياء.", "HasChildrenUnder15");
        }

        if (hasChildrenUnder15 && childrenUnder15Count is null)
        {
            yield return Error("عدد الأبناء دون 15 سنة مطلوب.", "ChildrenUnder15Count");
        }
        else if (!hasChildrenUnder15 && childrenUnder15Count.HasValue)
        {
            yield return Error("لا يمكن إدخال عدد الأبناء دون 15 سنة إذا لم يتم تحديد وجودهم.", "ChildrenUnder15Count");
        }
    }

    private static ValidationResult Error(string message, string memberName) =>
        new(message, [memberName]);
}
