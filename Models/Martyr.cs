using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VictimStatistics.Models
{
    [Table("Martyrs")]
    public class Martyr : Victim
    {

        public Martyr()
        {
            Status = VictimStatus.Martyr;
            RecordedAt = DateTime.Now;
        }
        public int MartyrId { get; set; }
        [Required(ErrorMessage = "تاريخ الاستشهاد مطلوب")]
        [Display(Name = "تاريخ الاستشهاد")]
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
