using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Role")]
public partial class Role
{
    [Column("RoleId")]
    public int RoleID { get; set; }

    public string RoleName { get; set; } = null!;

    public string? Description { get; set; }

    public virtual ICollection<Account> Accounts { get; set; } = new List<Account>();
}
