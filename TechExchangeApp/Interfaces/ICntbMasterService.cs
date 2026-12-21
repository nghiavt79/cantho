using TechExchangeApp.Areas.Cms.Models;

namespace TechExchangeApp.Interfaces
{
    public interface ICntbMasterService
    {
        Task<List<LookupDto>> GetXuatXuAsync();
        void ClearXuatXuCache();
        Task<List<LookupDto>> GetMucDoAsync();
        Task<List<LookupDto>> GetLinhVucAsync();
        Task<List<LookupDto>> GetRootSitesAsync();
        Task<List<LookupDto>> GetStatusesAsync();
        Task<List<LookupDto>> GetNhaCungUngAsync();
        Task<List<LookupDto>> GetDichVuAsync();
    }
}
