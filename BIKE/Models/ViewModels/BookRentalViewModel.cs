using System.ComponentModel.DataAnnotations;

namespace BIKE.Models.ViewModels
{
    public class BookRentalViewModel
    {
        [Required]
        public int BikeId { get; set; }

        [Required(ErrorMessage = "Ngày nhận xe là bắt buộc")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày nhận xe")]
        public DateTime RentDate { get; set; }

        [Required(ErrorMessage = "Ngày trả xe là bắt buộc")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày trả xe")]
        public DateTime ReturnDate { get; set; }

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự")]
        [Display(Name = "Ghi chú")]
        public string? Notes { get; set; }

        // Payment step data (filled after order creation)
        public int? OrderId { get; set; }
        public string? OrderCode { get; set; }
        public decimal? TotalAmount { get; set; }
        public int? RentalDays { get; set; }
        public bool ShowPaymentStep { get; set; } = false;
    }
}

