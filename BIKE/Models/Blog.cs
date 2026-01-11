using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Blog")]
public partial class Blog
{
    [Column("BlogId")]
    public int BlogID { get; set; }

    public string Title { get; set; } = null!;

    [Column("Alias")]
    public string? Slug { get; set; }

    [Column("CategoryId")]
    public int? CategoryID { get; set; }

    public virtual Category? Category { get; set; }

    [Column("Description")]
    public string? Summary { get; set; }

    [Column("Detail")]
    public string? Content { get; set; }

    [Column("Image")]
    public string? Thumbnail { get; set; }

    public string? SeoTitle { get; set; }

    [Column("CreatedDate")]
    public DateTime? PostedDate { get; set; }

    [Column("IsActive")]
    public bool IsPublished { get; set; } = true;

    [NotMapped]
    public int AuthorID { get; set; }

    [NotMapped]
    public Account? AuthorAccount { get; set; }

    public virtual ICollection<BlogComment> BlogComments { get; set; } = new List<BlogComment>();
}
