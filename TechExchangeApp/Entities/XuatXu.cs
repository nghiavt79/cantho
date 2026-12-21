using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechExchangeApp.Entities
{
    [Table("XuatXu")]
    public class XuatXu
    {
        [Key]
        public int Id { get; set; }
        [MaxLength(50)]
        public string? Code { get; set; }
        [MaxLength(200)]
        public string? Title { get; set; }
        /// <summary>Tên tiếng Anh.</summary>
        [MaxLength(1000)]
        public string? Description { get; set; }
        public int? LanguageId { get; set; }
        public int? ParentId { get; set; }
        public int? SiteId { get; set; }
    }
}
