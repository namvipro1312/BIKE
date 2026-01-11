using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_BlogComment")]
public partial class BlogComment
{
    [Column("CommentId")]
    public int CommentID { get; set; }

    [Column("BlogId")]
    public int BlogID { get; set; }

    [Column("Name")]
    public string Name { get; set; } = null!;

    public string? Phone { get; set; }

    public string? Email { get; set; }

    [Column("Detail")]
    public string Content { get; set; } = null!;

    [Column("CreatedDate")]
    public DateTime CommentDate { get; set; } = DateTime.Now;

    [Column("IsActive")]
    public bool IsApproved { get; set; } = false;

    public virtual Blog Blog { get; set; } = null!;
}
