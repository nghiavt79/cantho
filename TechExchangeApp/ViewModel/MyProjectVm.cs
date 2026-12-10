namespace TechExchangeApp.ViewModel
{
    public class MyProjectVm
    {
        public int Id { get; set; }
        public string Code { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string Role { get; set; } = null!;
        public int RoleId { get; set; }
        public int CurrentStep { get; set; }
        public int ProgressPercent { get; set; }
        /// <summary>Đã xong mọi bước đang hiển thị (Projects.StatusId không được cập nhật theo bước nên không dùng).</summary>
        public bool IsCompleted { get; set; }
        public int TotalDisplaySteps { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
