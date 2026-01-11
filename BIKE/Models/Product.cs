using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Product")]
public partial class Product
{
    [Column("ProductId")]
    public int ProductID { get; set; }

    [Column("Title")]
    public string ProductName { get; set; } = null!;

    public string? Alias { get; set; }

    [Column("ProductCategoryId")]
    public int? ProductCategoryID { get; set; }

    [Column("BrandId")]
    public int? BrandID { get; set; }

    public string LicensePlate { get; set; } = null!;

    [Column("Color")]
    public string? Color { get; set; }

    [NotMapped]
    public string? ChassisNumber { get; set; }

    [NotMapped]
    public int? EngineCapacity { get; set; }

    public string? Image { get; set; }

    public string? Description { get; set; }

    public string? Detail { get; set; }

    [Column("Price")]
    public decimal? PricePerDay { get; set; }

    [Column("PriceDeposit")]
    public decimal? Deposit { get; set; }

    public int? Quantity { get; set; } = 1;

    public bool? IsHome { get; set; } = false;

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    public string? Status { get; set; }

    [Column("CreatedDate")]
    public DateTime? CreatedAt { get; set; }

    public string? CreatedBy { get; set; }

    [Column("ModifiedDate")]
    public DateTime? UpdatedAt { get; set; }

    public string? ModifiedBy { get; set; }

    [NotMapped]
    public int? StatusID { get; set; }

    public virtual ProductBrand? Brand { get; set; }

    public virtual ProductCategory? ProductCategory { get; set; }

    [NotMapped]
    public virtual OrderStatus? StatusNavigation { get; set; }

    public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();

    public virtual ICollection<ProductReview> ProductReviews { get; set; } = new List<ProductReview>();

    public virtual ICollection<ProductImage> ProductImages { get; set; } = new List<ProductImage>();
}
