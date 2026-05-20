using System.ComponentModel.DataAnnotations;
using VictimStatistics.Models;

namespace VictimStatistics.ViewModels
{
    public class MartyrViewModel
    {// بيانات الضحية الأساسية (نفس الحقول التي أرسلتها أنت)
        [Required(ErrorMessage = "رقم الهوية مطلوب")]
        [RegularExpression(@"^[1-9]\d{8}$", ErrorMessage = "رقم الهوية يجب أن يبدأ بـ 1-9 ويتكون من 9 أرقام")]
        public string NationalId { get; set; } = string.Empty;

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
        public string PhoneNumber { get; set; } = string.Empty;
        [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الهاتف يجب أن يبدأ بـ 059 أو 056 ويتكون من 10 أرقام")]
        public string? PhoneNumber2 { get; set; }

        // بيانات الشهيد الخاصة (التي ستذهب لجدول الشهداء)
        [Required(ErrorMessage = "تاريخ الاستشهاد مطلوب")]
        public DateTime? MartyrdomDate { get; set; }

        // قائمة الزوجات التي سيتم تعبئتها ديناميكياً في الصفحة
        // ستخزن في جدول FamilySpouses
        // الاجتماعية
        [Required(ErrorMessage = "الحالة الاجتماعية  مطلوب")]
        [Range(1, int.MaxValue, ErrorMessage = "اختر الحالة الاجتماعية")]
        public SocialStatus MaritalStatus { get; set; } = SocialStatus.None; // القيمة الافتراضية
        public List<SpouseInputModelMartyr> Spouses { get; set; } = new List<SpouseInputModelMartyr>(); // الزوجات ديناميكياً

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

        [StringLength(9, MinimumLength = 9, ErrorMessage = "رقم الهوية يجب أن يكون 9 أرقام")]
        public string? GuardianId { get; set; }

        [RegularExpression(@"^(059|056)\d{7}$", ErrorMessage = "رقم الجوال غير صحيح")]
        public string? GuardianPhone { get; set; }  


  
    }
    public class SpouseInputModelMartyr
    {
        public string? Name { get; set; } 
        public string? NationalId { get; set; } 

        [DataType(DataType.Date)]
        [Display(Name = "تاريخ عقد الزواج")]
        public DateTime? MarriageDate { get; set; } // جعلناه Nullable لمرونة الإدخال
    
    
    }
}