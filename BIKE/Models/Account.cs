using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Account")]
public partial class Account
{
    [Column("AccountId")]
    public int AccountID { get; set; }

    public string Username { get; set; } = null!;

    [Column("Password")]
    public string PasswordHash { get; set; } = null!;

    public string? FullName { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    [Column("RoleId")]
    public int? RoleID { get; set; }

    public DateTime? LastLogin { get; set; }

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    public virtual Role? Role { get; set; }

    [NotMapped]
    public virtual Customer? Customer { get; set; }

    [NotMapped]
    public virtual ICollection<Blog> Blogs { get; set; } = new List<Blog>();

    [NotMapped]
    public virtual ICollection<BlogComment> BlogComments { get; set; } = new List<BlogComment>();

    [NotMapped]
    public virtual ICollection<Contact> ContactReplies { get; set; } = new List<Contact>();

    [NotMapped]
    public virtual ICollection<Order> OrdersAsAdmin { get; set; } = new List<Order>();
}
