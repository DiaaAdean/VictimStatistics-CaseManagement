using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using VictimStatistics.Models;

namespace VictimStatistics.ViewModels;

public sealed class AdminEditVictimViewModel
{
    private string nationalId = string.Empty;
    private string phoneNumber = string.Empty;
    private string? phoneNumber2;
    private string? guardianId;
    private string? guardianPhone;

    [Required(ErrorMessage = "رقم الهوية مطلوب")]
    [RegularExpression(@"^[1-9]\d{8}$", ErrorMessage = "رقم الهوية يجب أن يبدأ بـ 1-9 ويتكون من 9 أرقام")]
    public string NationalId
    {
        get => nationalId;
        set => nationalId = LocalizedDigits.ToAscii(value) ?? string.Empty;
    }

    [Required(ErrorMessage = "الاسم الرباعي مطلوب")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "تاريخ الميلاد مطلوب")]
    [DataType(DataType.Date)]
    public DateTime? BirthDate { get; set; }

    [Required(ErrorMessage = "نوع الحساب مطلوب")]
    [Range(1, int.MaxValue, ErrorMessage = "اختر نوع الحساب")]
    public FinancialProviderType ProviderType { get; set; }

    public BankName? SelectedBank { get; set; }
    public WalletProvider? SelectedWallet { get; set; }

    [Required(ErrorMessage = "رقم الحساب أو المحفظة مطلوب")]
    public string FinancialAccountNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "منطقة السكن الأصلية مطلوبة")]
    [Range(1, int.MaxValue, ErrorMessage = "اختر السكن الأصلي")]
    [EnumDataType(typeof(AddressArea), ErrorMessage = "اختر منطقة سكن صحيحة")]
    public AddressArea Address { get; set; }

    public bool IsDisplaced { get; set; }
    public string? DisplaceLocation { get; set; }

    public bool HasLivingChildren { get; set; }

    [Range(1, 40, ErrorMessage = "يرجى إدخال عدد صحيح للأبناء الأحياء")]
    public int? LivingChildrenCount { get; set; }

    public bool HasChildrenUnder15 { get; set; }

    [Range(1, 40, ErrorMessage = "يرجى إدخال عدد صحيح للأبناء الأقل من 15 سنة")]
    public int? ChildrenUnder15Count { get; set; }

    [Required(ErrorMessage = "رقم التواصل مطلوب")]
    [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الهاتف يجب أن يبدأ بـ 059 أو 056 ويتكون من 10 أرقام")]
    public string PhoneNumber
    {
        get => phoneNumber;
        set => phoneNumber = LocalizedDigits.ToAscii(value) ?? string.Empty;
    }

    [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الهاتف يجب أن يبدأ بـ 059 أو 056 ويتكون من 10 أرقام")]
    public string? PhoneNumber2
    {
        get => phoneNumber2;
        set => phoneNumber2 = LocalizedDigits.ToAscii(value);
    }

    [BindNever]
    public GenderType Gender { get; set; }

    [BindNever]
    public SocialStatus MaritalStatus { get; set; }

    [BindNever]
    public VictimStatus Status { get; set; }

    [BindNever]
    public int SpouseCount { get; set; }

    public DateTime? MartyrdomDate { get; set; }
    public string? GuardianName { get; set; }

    [RegularExpression(@"^[1-9]\d{8}$", ErrorMessage = "رقم هوية الوصي غير صحيح")]
    public string? GuardianId
    {
        get => guardianId;
        set => guardianId = LocalizedDigits.ToAscii(value);
    }

    [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم جوال الوصي غير صحيح")]
    public string? GuardianPhone
    {
        get => guardianPhone;
        set => guardianPhone = LocalizedDigits.ToAscii(value);
    }

    public DateTime? DisappearanceDate { get; set; }
    public string? LastKnownLocation { get; set; }
    public DateTime? ArrestDate { get; set; }
    public string? CurrentPrisonName { get; set; }
    public string? HealthStatusAfterArrest { get; set; }

    [Required]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public enum AdminEditOutcome
{
    Success,
    NotFound,
    WrongType,
    InvalidConcurrencyToken,
    ConcurrencyConflict,
    InvalidData
}

public sealed record AdminEditLookupResult(
    AdminEditOutcome Outcome,
    AdminEditVictimViewModel? Model = null);

public sealed record AdminEditUpdateResult(
    AdminEditOutcome Outcome,
    IReadOnlyList<ValidationResult>? Errors = null);
