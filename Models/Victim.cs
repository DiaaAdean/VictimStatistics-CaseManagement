using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using VictimStatistics.Models;
using System.ComponentModel.DataAnnotations.Schema;

namespace VictimStatistics.Models
{

    public abstract class Victim
    {
        public int VictimId { get; set; }
        [Required(ErrorMessage = "الاسم رباعي مطلوب")]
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




    }
    public enum VictimStatus
    {
        [Display(Name = "-- اختر الحالة --")]
        None = 0,

        [Display(Name = "شهيد")]
        Martyr = 1,

        [Display(Name = "مفقود")]
        Missing = 2,

        [Display(Name = "أسير")]
        Prisoner = 3
    }
    public enum SocialStatus
    {
        [Display(Name = "-- اختر الحالة --")]
        None = 0,

        [Display(Name = "أعزب/عزباء")]
        Single = 1,

        [Display(Name = "متزوج/ة")]
        Married = 2,

        [Display(Name = "متعدد (للزوج فقط)")]
        Polygamous = 3,

        [Display(Name = "أرمل/ة")]
        Widower = 4,

        [Display(Name = "مطلق/ة")]
        Divorced = 5
    }

    public enum FinancialProviderType
    {
        [Display(Name = "-- اختر نوع الحساب --")]
        None = 0,

        [Display(Name = "بنك")]
        Bank = 1,

        [Display(Name = "محفظة إلكترونية")]
        Wallet = 2
    }
    public enum BankName
    {
        [Display(Name = "-- اختر البنك --")]
        None = 0,

        [Display(Name = "بنك فلسطين")]
        BankOfPalestine = 1,

        [Display(Name = "البنك الإسلامي الفلسطيني")]
        IslamicBank = 2,

        [Display(Name = "البنك الإسلامي العربي")]
        IslamicArabBank = 3,

        [Display(Name = "بنك القدس")]
        QudsBank = 4,

        [Display(Name = "البنك العربي")]
        ArabBank = 5,

        [Display(Name = "بنك القاهرة عمان")]
        CairoAmmanBank = 6,

        [Display(Name = "بنك الاستثمار الفلسطيني")]
        PalestineInvestmentBank = 7,

        [Display(Name = "بنك الإسكان للتجارة والتمويل")]
        HousingBank = 8
    }
    public enum WalletProvider
    {
        [Display(Name = "-- اختر المحفظة --")]
        None = 0,

        [Display(Name = "جوال بي (Jawwal Pay)")]
        JawwalPay = 1,

        [Display(Name = "بال بي (PalPay)")]
        PalPay = 2,
        [Display(Name = "مالتشات (maalchat)")]
        maalchat = 3

    }
    public enum AddressArea
    {
        [Display(Name = "-- اختر المنطقة --")]
        None = 0,

        [Display(Name = "البلد")]
        CenterCity = 1,

        [Display(Name = "السطر الغربي")]
        WesternSatar = 2,

        [Display(Name = "السطر الشرقي")]
        EasternSatar = 3,

        [Display(Name = "القرارة")]
        AlKarara = 4,

        [Display(Name = "معن والفخاري")]
        MaanAndFukhari = 5,

        [Display(Name = "الشرقية")]
        AlSharqiya = 6,

        [Display(Name = "حي الأمل")]
        HayAlAmal = 7,

        [Display(Name = "المعسكر")]
        AlAmalCamp = 8,

        [Display(Name = "المواصي")]
        AlMawasi = 9
    }
    public enum GenderType
    {
        [Display(Name = "-- اختر الجنس --")]
        None = 0,

        [Display(Name = "ذكر")]
        Male = 1,

        [Display(Name = "أنثى")]
        Female = 2
    }
}