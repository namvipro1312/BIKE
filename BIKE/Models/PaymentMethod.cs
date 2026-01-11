using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_PaymentMethod")]
public partial class PaymentMethod
{
    [Column("PaymentMethodId")]
    public int PaymentMethodID { get; set; }

    [Column("Name")]
    public string PaymentMethodName { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();
}

