using System.ComponentModel.DataAnnotations;

namespace VictimStatistics.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "اسم المستخدم مطلوب")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "يجب أن يكون بين 3 و 100 حرف")]
        [Display(Name = "اسم المستخدم")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "كلمة المرور مطلوبة")]
        [DataType(DataType.Password)]
        [StringLength(128, MinimumLength = 6, ErrorMessage = "يجب أن تكون بين 6 و 128 حرف")]
        [Display(Name = "كلمة المرور")]
        public string Password { get; set; } = string.Empty;
    }
}
