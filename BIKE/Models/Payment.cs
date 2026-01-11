using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Payment")]
public partial class Payment
{
    [Column("PaymentId")]
    public int PaymentID { get; set; }

    [Column("OrderId")]
    public int OrderID { get; set; }

    public int PaymentMethodId { get; set; }

    public decimal Amount { get; set; }

    public string? TransactionCode { get; set; }

    public DateTime? PaymentDate { get; set; } = DateTime.Now;

    public string? Note { get; set; }

    public bool? Status { get; set; } = true;

    public virtual Order Order { get; set; } = null!;

    public virtual PaymentMethod? PaymentMethod { get; set; }
}
