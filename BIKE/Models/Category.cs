using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Category")]
public partial class Category
{
    [Column("CategoryId")]
    public int CategoryID { get; set; }

    [Column("Title")]
    public string CategoryName { get; set; } = null!;

    public string? Alias { get; set; }

    public string? Description { get; set; }

    public int? Position { get; set; }

    public string? SeoTitle { get; set; }

    [Column("CreatedDate")]
    public DateTime? CreatedDate { get; set; }

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    public virtual ICollection<Blog> Blogs { get; set; } = new List<Blog>();
}
