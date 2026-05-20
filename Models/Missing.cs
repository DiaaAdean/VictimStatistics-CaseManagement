using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VictimStatistics.Models
{
    [Table("Missings")]
    public class Missing : Victim
    {
        public Missing()
        {
            // تعيين الحالة تلقائياً (تأكد أن VictimStatus يحتوي على Missing)
            Status = VictimStatus.Missing;
            RecordedAt = DateTime.Now;

        }
        public int MissingId { get; set; }

        [DataType(DataType.Date)]
        [Required(ErrorMessage = "تاريخ الاختفاء مطلوب")]
        public DateTime? DisappearanceDate { get; set; }

        public string LastKnownLocation { get; set; } = string.Empty;
    }
}
