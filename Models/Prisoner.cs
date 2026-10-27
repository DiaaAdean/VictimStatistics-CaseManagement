using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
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

        [DataType(DataType.Date)]
        [Column(TypeName = "date")]
        public DateTime? ArrestDate { get; set; }

        [Display(Name = "اسم السجن الحالي")]
        public string CurrentPrisonName { get; set; } = string.Empty;

        [Display(Name = "الحالة الصحية بعد الأسر")]
        public string HealthStatusAfterArrest { get; set; } = string.Empty;
    }
}
