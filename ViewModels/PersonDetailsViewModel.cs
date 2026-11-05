using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using VictimStatistics.Models;

namespace VictimStatistics.ViewModels
{
    public class PersonDetailsViewModel
    {

        public int? VictimId { get; set; }
      

        [Required(ErrorMessage = "الاسم الرباعي مطلوب")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "رقم الهوية مطلوب")]
        [RegularExpression(@"^[1-9]\d{8}$", ErrorMessage = "رقم الهوية يجب أن يبدأ بـ 1-9 ويتكون من 9 أرقام")]
        public string NationalId { get; set; } = string.Empty;

        [Required(ErrorMessage = "تاريخ الميلاد مطلوب")]
        [DataType(DataType.Date)]
        [Column(TypeName = "date")]
        public DateTime? BirthDate { get; set; }
        [Range(1, int.MaxValue, ErrorMessage = "اختر الجنس")]
        public GenderType Gender { get; set; }
        [Required(ErrorMessage = "يرجى تحديد حالة الضحية")]
        public VictimStatus Status { get; set; }
        // --- القسم المالي ---
        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "اختر نوع الحساب")]
        public FinancialProviderType ProviderType { get; set; }
        public BankName? SelectedBank { get; set; }
        public WalletProvider? SelectedWallet { get; set; }

        [Required(ErrorMessage = "رقم الحساب أو المحفظة مطلوب")]
        public string FinancialAccountNumber { get; set; } = string.Empty;

        // --- السكن والنزوح ---

        [Required(ErrorMessage = "مكان السكن  مطلوب")]
        [Range(1, int.MaxValue, ErrorMessage = "اختر المنطقة")]
        public AddressArea Address { get; set; } // السكن قبل النزوح

        public bool IsDisplaced { get; set; } // هل العائلة نازحة؟
        public string? DisplaceLocation { get; set; } // مكان النزوح (nullable)

        // --- الحالة الاجتماعية والأسرة ---
        [Range(1, int.MaxValue, ErrorMessage = "اختر الحالة الاجتماعية")]

        public SocialStatus MaritalStatus { get; set; }

        // قائمة الشركاء (أزواج أو زوجات) - تدعم التعدد للرجل والزوج الواحد للمرأة
        public List<FamilySpouse>? Spouses { get; set; } = new List<FamilySpouse>();

        //----------بيانات الابناء-------------

        public bool HasLivingChildren { get; set; } = false; // هل لديه أبناء أحياء؟

        [Range(1, 40, ErrorMessage = "يرجى إدخال عدد صحيح للأبناء الأحياء")]
        public int? LivingChildrenCount { get; set; }  // عدد الأبناء الأحياء

        [Required(ErrorMessage = "يرجى تحديد ما إذا كان هناك أبناء أقل من 15 سنة")]
        public bool HasChildrenUnder15 { get; set; } = false;// هل لديه أبناء أقل من 15 سنة؟

        [Range(1, 40, ErrorMessage = "يرجى إدخال عدد صحيح للأبناء الأقل من 15 سنة")]
        public int? ChildrenUnder15Count { get; set; } // عدد الأبناء الأقل من 15 سنة


        // --- بيانات التواصل والنظام ---
        [Required(ErrorMessage = "رقم التواصل مطلوب")]
        [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الهاتف يجب أن يبدأ بـ 059 أو 056 ويتكون من 10 أرقام")]
        public string PhoneNumber { get; set; } = string.Empty;

        [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الهاتف يجب أن يبدأ بـ 059 أو 056 ويتكون من 10 أرقام")]
        public string? PhoneNumber2 { get; set; }
        public DateTime RecordedAt { get; set; } = DateTime.Now;




        [DataType(DataType.Date)]
        [Column(TypeName = "date")]
        public DateTime? ArrestDate { get; set; }

        [Display(Name = "اسم السجن الحالي")]
        public string CurrentPrisonName { get; set; } = string.Empty;

        [Display(Name = "الحالة الصحية بعد الأسر")]
        public string HealthStatusAfterArrest { get; set; } = string.Empty;

        [DataType(DataType.Date)]
        [Column(TypeName = "date")]
        public DateTime? DisappearanceDate { get; set; }

        public string LastKnownLocation { get; set; } = string.Empty;

        [Display(Name = "تاريخ الاستشهاد")]
        [Column(TypeName = "date")]
        [DataType(DataType.Date)]
        public DateTime? MartyrdomDate { get; set; }

        //public bool HasChildrenUnder15 { get; set; } // هل يوجد أبناء دون الـ 15؟
        public string? GuardianName { get; set; }

        [RegularExpression(@"^[1-9]\d{8}$", ErrorMessage = "رقم الهوية يجب أن يبدأ بـ 1-9 ويتكون من 9 أرقام")]
        public string? GuardianId { get; set; }



        [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الهاتف يجب أن يبدأ بـ 059 أو 056 ويتكون من 10 أرقام")]
        public string? GuardianPhone { get; set; }
    


    }
}
