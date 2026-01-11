using System.ComponentModel.DataAnnotations;

namespace BIKE.Models.ViewModels
{
    public class PaymentCheckoutViewModel
    {
        public Order Order { get; set; } = null!;
        
        public int RentalDays { get; set; }
        
        public decimal TotalAmount { get; set; }
        
        public decimal DepositAmount { get; set; }
        
        public decimal RemainingAmount { get; set; }
        
        public List<PaymentMethod> PaymentMethods { get; set; } = new List<PaymentMethod>();
        
        // Payment selection
        [Required(ErrorMessage = "Vui lòng chọn phương thức thanh toán")]
        [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn phương thức thanh toán")]
        public int SelectedPaymentMethodId { get; set; }
        
        public string? TransactionCode { get; set; }
    }
}

