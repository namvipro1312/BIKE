using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Menu")]
public partial class Menu
{
    [Column("MenuId")]
    public int MenuID { get; set; }

    [Column("Title")]
    public string MenuName { get; set; } = null!;

    [Column("Alias")]
    public string? MenuUrl { get; set; }

    [Column("Position")]
    public int DisplayOrder { get; set; } = 0;

    [Column("ParentId")]
    public int? ParentMenuID { get; set; }

    [Column("CreatedDate")]
    public DateTime? CreatedAt { get; set; }

    public bool IsActive { get; set; } = true;

    public virtual Menu? ParentMenu { get; set; }

    public virtual ICollection<Menu> SubMenus { get; set; } = new List<Menu>();
}
