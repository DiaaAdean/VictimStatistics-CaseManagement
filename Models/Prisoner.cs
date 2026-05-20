using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VictimStatistics.Models
{
    [Table("Prisoners")]
    public class Prisoner : Victim
    {

        public Prisoner()
        {
            Status = VictimStatus.Prisoner;
            RecordedAt = DateTime.Now;

        }
        public int PrisonerId { get; set; }
        [Required(ErrorMessage = "تاريخ الاعتقال مطلوب")]
        [DataType(DataType.Date)]
        public DateTime? ArrestDate { get; set; }

        [Display(Name = "اسم السجن الحالي")]
        public string CurrentPrisonName { get; set; } = string.Empty;

        [Required(ErrorMessage = "يرجى وصف الحالة الصحية بعد الأسر")]
        [Display(Name = "الحالة الصحية بعد الأسر")]
        public string HealthStatusAfterArrest { get; set; } = string.Empty;
    }
}
