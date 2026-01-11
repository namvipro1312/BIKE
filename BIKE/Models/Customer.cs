using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Customer")]
public partial class Customer
{
    [Column("CustomerId")]
    public int CustomerID { get; set; }

    [Column("Name")]
    public string FullName { get; set; } = null!;

    [NotMapped]
    public string? Gender { get; set; }

    [NotMapped]
    public DateOnly? BirthDate { get; set; }

    public string Phone { get; set; } = null!;

    public string? Email { get; set; }

    [Column("IdentityCard")]
    public string? IdentityCard { get; set; }

    [Column("DriverLicense")]
    public string? DriverLicenseNumber { get; set; }

    public string? Address { get; set; }

    public string? Username { get; set; }

    public string? Password { get; set; }

    [Column("CreatedDate")]
    public DateTime RegisterDate { get; set; } = DateTime.Now;

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    // Not in database - Customer is standalone
    [NotMapped]
    public int AccountID { get; set; }

    [NotMapped]
    public virtual Account? Account { get; set; }

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    [NotMapped]
    public virtual ICollection<ProductReview> ProductReviews { get; set; } = new List<ProductReview>();
}
