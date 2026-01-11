using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_OrderStatus")]
public partial class OrderStatus
{
    [Column("OrderStatusId")]
    public int StatusID { get; set; }

    [Column("Name")]
    public string StatusName { get; set; } = null!;

    public string? Description { get; set; }

    [NotMapped]
    public bool IsActive { get; set; } = true;

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    [NotMapped]
    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
