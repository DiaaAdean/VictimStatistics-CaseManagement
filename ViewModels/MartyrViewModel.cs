using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using VictimStatistics.Models;

namespace VictimStatistics.ViewModels
{
    public class MartyrViewModel : IValidatableObject
    {// بيانات الضحية الأساسية (نفس الحقول التي أرسلتها أنت)
        private string nationalId = string.Empty;
        private string phoneNumber = string.Empty;
        private string? phoneNumber2;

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

        [Required(ErrorMessage = "نوع الجنس مطلوب")]
        [Range(1, int.MaxValue, ErrorMessage = "اختر نوع الجنس")]
        public GenderType Gender { get; set; }

        // المالي
            [Required(ErrorMessage = "نوع الحساب مطلوب")]
            [Range(1, int.MaxValue, ErrorMessage = "اختر نوع الحساب")]
        public FinancialProviderType ProviderType { get; set; }

        public BankName? SelectedBank { get; set; }
        public WalletProvider? SelectedWallet { get; set; }
            [Required(ErrorMessage = "رقم الحساب أو المحفظة مطلوب")]
        public string FinancialAccountNumber { get; set; } = string.Empty;

        // السكن
        [Required(ErrorMessage = "منطقة السكن الاصلية مطلوبة")]
        [Range(1, int.MaxValue, ErrorMessage = "اختر السكن الاصلي")]
        public AddressArea Address { get; set; }
        public bool IsDisplaced { get; set; }
        public string? DisplaceLocation { get; set; }


        // التواصل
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

        // بيانات الشهيد الخاصة (التي ستذهب لجدول الشهداء)
        [Required(ErrorMessage = "تاريخ الاستشهاد مطلوب")]
        public DateTime? MartyrdomDate { get; set; }

        // قائمة الزوجات التي سيتم تعبئتها ديناميكياً في الصفحة
        // ستخزن في جدول FamilySpouses
        // الاجتماعية
        [Required(ErrorMessage = "الحالة الاجتماعية  مطلوب")]
        [Range(1, int.MaxValue, ErrorMessage = "اختر الحالة الاجتماعية")]
        public SocialStatus MaritalStatus { get; set; } = SocialStatus.None; // القيمة الافتراضية
        public List<FamilySpouse> Spouses { get; set; } = new List<FamilySpouse>();

        // أضف هذه الحقول الآن لحل المشكلة:
        //public bool HasChildren { get; set; }


        //000000000الابناء00000000000
        public bool HasLivingChildren { get; set; } = false; // هل لديه أبناء أحياء؟

        [Range(1, 40, ErrorMessage = "يرجى إدخال عدد صحيح للأبناء الأحياء")]
        public int? LivingChildrenCount { get; set; }  // عدد الأبناء الأحياء

        public bool HasChildrenUnder15 { get; set; } = false;// هل لديه أبناء أقل من 15 سنة؟

        [Range(1, 40, ErrorMessage = "يرجى إدخال عدد صحيح للأبناء الأقل من 15 سنة")]
        public int? ChildrenUnder15Count { get; set; } // عدد الأبناء الأقل من 15 سنة

        // الوصي
        public string? GuardianName { get; set; }

        private string? guardianId;
        [StringLength(9, MinimumLength = 9, ErrorMessage = "رقم الهوية يجب أن يكون 9 أرقام")]
        public string? GuardianId
        {
            get => guardianId;
            set => guardianId = LocalizedDigits.ToAscii(value);
        }

        private string? guardianPhone;
        [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الجوال غير صحيح")]
        public string? GuardianPhone
        {
            get => guardianPhone;
            set => guardianPhone = LocalizedDigits.ToAscii(value);
        }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var result in RegistrationFormValidation.Validate(
                IsDisplaced,
                DisplaceLocation,
                HasLivingChildren,
                LivingChildrenCount,
                HasChildrenUnder15,
                ChildrenUnder15Count,
                ProviderType,
                SelectedBank,
                SelectedWallet,
                Gender,
                MaritalStatus,
                (Spouses ?? []).Select(spouse => (
                    (string?)spouse.SpouseName,
                    (string?)spouse.SpouseNationalId,
                    spouse.MarriageContractDate))))
            {
                yield return result;
            }

            if (HasChildrenUnder15)
            {
                if (string.IsNullOrWhiteSpace(GuardianName))
                {
                    yield return new ValidationResult("اسم الوصي مطلوب عند وجود أبناء دون 15 سنة.", [nameof(GuardianName)]);
                }

                if (string.IsNullOrWhiteSpace(GuardianId)
                    || !Regex.IsMatch(GuardianId, "^[1-9][0-9]{8}$", RegexOptions.CultureInvariant))
                {
                    yield return new ValidationResult("رقم هوية الوصي غير صحيح.", [nameof(GuardianId)]);
                }

                if (string.IsNullOrWhiteSpace(GuardianPhone)
                    || !Regex.IsMatch(GuardianPhone, "^(059|056)[0-9]{7}$", RegexOptions.CultureInvariant))
                {
                    yield return new ValidationResult("رقم جوال الوصي غير صحيح.", [nameof(GuardianPhone)]);
                }
            }
        }
    }
    public class SpouseInputModelMartyr
    {
        private string? nationalId;

        public string? Name { get; set; } 
        public string? NationalId
        {
            get => nationalId;
            set => nationalId = LocalizedDigits.ToAscii(value);
        }

        [DataType(DataType.Date)]
        [Display(Name = "تاريخ عقد الزواج")]
        public DateTime? MarriageDate { get; set; } // جعلناه Nullable لمرونة الإدخال
    
    
    }
}