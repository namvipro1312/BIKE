using System.ComponentModel.DataAnnotations.Schema;

namespace BIKE.Models;

[Table("tb_Contact")]
public partial class Contact
{
    [Column("ContactId")]
    public int ContactID { get; set; }

    public string? Name { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    [NotMapped]
    public string? Subject { get; set; }

    public string? Message { get; set; }

    [Column("CreatedDate")]
    public DateTime SentDate { get; set; } = DateTime.Now;

    public bool IsRead { get; set; } = false;

    [NotMapped]
    public string? ReplyMessage { get; set; }

    [NotMapped]
    public DateTime? ReplyDate { get; set; }

    [NotMapped]
    public int? RepliedBy { get; set; }

    [NotMapped]
    public virtual Account? RepliedByAccount { get; set; }
}
