using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Order")]
public partial class Order
{
    [Column("OrderId")]
    public int OrderID { get; set; }

    [Column("Code")]
    public string OrderCode { get; set; } = null!;

    public string CustomerName { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public string? Address { get; set; }

    [Column("StartDate")]
    public DateTime RentDate { get; set; }

    [Column("EndDate")]
    public DateTime ReturnDate { get; set; }

    public decimal? TotalAmount { get; set; } = 0;

    public decimal? DepositAmount { get; set; } = 0;

    public int? Quantity { get; set; } = 1;

    [Column("OrderStatusId")]
    public int OrderStatusID { get; set; }

    [Column("CustomerId")]
    public int? CustomerID { get; set; }

    public int? PaymentStatus { get; set; } = 0;

    public int? PaymentMethodId { get; set; }

    [Column("CreatedDate")]
    public DateTime OrderDate { get; set; } = DateTime.Now;

    public string? CreatedBy { get; set; }

    [Column("ModifiedDate")]
    public DateTime? ModifiedDate { get; set; }

    public string? ModifiedBy { get; set; }

    public string? Note { get; set; }

    // Not in database
    [NotMapped]
    public int? AdminID { get; set; }

    [NotMapped]
    public DateTime? ActualReturnDate { get; set; }

    [NotMapped]
    public DateTime? CancelledDate { get; set; }

    [NotMapped]
    public string? CancelledReason { get; set; }

    public virtual Customer? Customer { get; set; }

    [NotMapped]
    public virtual Account? AdminAccount { get; set; }

    public virtual OrderStatus OrderStatus { get; set; } = null!;

    public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

    [NotMapped]
    public virtual ICollection<ProductReview> ProductReviews { get; set; } = new List<ProductReview>();
}
