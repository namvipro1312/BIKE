using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_OrderDetail")]
public partial class OrderDetail
{
    [Column("OrderDetailId")]
    public int OrderDetailID { get; set; }

    [Column("OrderId")]
    public int OrderID { get; set; }

    [Column("ProductId")]
    public int ProductID { get; set; }

    [Column("Price")]
    public decimal? UnitPrice { get; set; }

    public int? Quantity { get; set; } = 1;

    // Computed properties - not in database
    [NotMapped]
    public DateTime StartDate { get; set; }

    [NotMapped]
    public DateTime EndDate { get; set; }

    [NotMapped]
    public DateTime? ActualReturnDate { get; set; }

    [NotMapped]
    public int Days { get; set; } = 1;

    [NotMapped]
    public decimal? LateFee { get; set; }

    [NotMapped]
    public string? ReturnCondition { get; set; }

    [NotMapped]
    public string? Note { get; set; }

    // Computed property: UnitPrice * Quantity
    [NotMapped]
    public decimal Subtotal => (UnitPrice ?? 0) * (Quantity ?? 1);

    public virtual Order Order { get; set; } = null!;

    public virtual Product Product { get; set; } = null!;
}
