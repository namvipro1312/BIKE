using System.ComponentModel.DataAnnotations;

namespace BIKE.Models.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Email hoặc số điện thoại là bắt buộc")]
        [Display(Name = "Email hoặc Số điện thoại")]
        public string EmailOrPhone { get; set; } = null!;

        [Required(ErrorMessage = "Mật khẩu là bắt buộc")]
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu")]
        public string Password { get; set; } = null!;

        [Display(Name = "Ghi nhớ đăng nhập")]
        public bool RememberMe { get; set; }
    }
}

