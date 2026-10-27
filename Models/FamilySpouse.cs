using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace VictimStatistics.Models
{
    [Table("FamilySpouses")]
    public class FamilySpouse
    {
        [Key]
        public int Id { get; set; }

        // الربط مع المعرف الرقمي للضحية (الرقم التسلسلي)
        [Required]
        public int VictimId { get; set; }

        [ForeignKey("VictimId")]
        public virtual Victim? Victim { get; set; }

        [Required(ErrorMessage = "رقم هوية الزوج/الزوجة مطلوب")]
        [RegularExpression(@"^[1-9]\d{8}$", ErrorMessage = "يجب أن يتكون من 9 أرقام ولا يبدأ بصفر")]
        public string SpouseNationalId { get; set; } = string.Empty;

        [Required(ErrorMessage = "الاسم مطلوب")]
        public string SpouseName { get; set; } = string.Empty;

        [DataType(DataType.Date)]
        [Display(Name = "تاريخ عقد الزواج")]
        [Column(TypeName = "date")]
        public DateTime? MarriageContractDate { get; set; }
    }
}