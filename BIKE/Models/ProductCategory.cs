using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_ProductCategory")]
public partial class ProductCategory
{
    [Column("ProductCategoryId")]
    public int ProductCategoryID { get; set; }

    [Column("Title")]
    public string CategoryName { get; set; } = null!;

    public string? Alias { get; set; }

    public string? Description { get; set; }

    public string? Icon { get; set; }

    public int? Position { get; set; }

    [Column("CreatedDate")]
    public DateTime? CreatedDate { get; set; }

    [Column("ModifiedDate")]
    public DateTime? ModifiedDate { get; set; }

    public bool IsActive { get; set; } = true;

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
