using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_ProductImage")]
public partial class ProductImage
{
    [Column("ImageId")]
    public int ProductImageID { get; set; }

    [Column("ProductId")]
    public int ProductID { get; set; }

    [Column("Image")]
    public string ImageUrl { get; set; } = null!;

    [Column("Position")]
    public int? ImageOrder { get; set; }

    [Column("IsDefault")]
    public bool? IsPrimary { get; set; } = false;

    public virtual Product? Product { get; set; }
}

