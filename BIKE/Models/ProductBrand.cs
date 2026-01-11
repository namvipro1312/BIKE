using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_ProductBrand")]
public partial class ProductBrand
{
    [Column("BrandId")]
    public int BrandID { get; set; }

    [Column("Title")]
    public string BrandName { get; set; } = null!;

    public string? Alias { get; set; }

    public string? Description { get; set; }

    public string? Logo { get; set; }

    public int? Position { get; set; }

    public string? SeoTitle { get; set; }

    [Column("CreatedDate")]
    public DateTime? CreatedDate { get; set; }

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    // Navigation property
    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}

