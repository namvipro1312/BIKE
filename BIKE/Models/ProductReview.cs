using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_ProductReview")]
public partial class ProductReview
{
    [Column("ProductReviewId")]
    public int ReviewID { get; set; }

    [Column("ProductId")]
    public int ProductID { get; set; }

    [Column("Name")]
    public string CustomerName { get; set; } = null!;

    public string? Phone { get; set; }

    [Column("Detail")]
    public string? Comment { get; set; }

    [Column("Star")]
    public int Rating { get; set; }

    [Column("CreatedDate")]
    public DateTime ReviewDate { get; set; } = DateTime.Now;

    [Column("IsActive")]
    public bool IsApproved { get; set; } = true;

    // Not in database
    [NotMapped]
    public int CustomerID { get; set; }

    [NotMapped]
    public int? OrderID { get; set; }

    public virtual Product Product { get; set; } = null!;

    [NotMapped]
    public virtual Customer? Customer { get; set; }

    [NotMapped]
    public virtual Order? Order { get; set; }
}
