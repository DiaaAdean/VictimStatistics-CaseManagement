using VictimStatistics.Models;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public interface IAdminService
    {
        /// <summary>يجلب إحصائيات لوحة القيادة الكاملة</summary>
        AdminDashboardViewModel GetDashboardStats();

        /// <summary>يعيد صفحة واحدة من الحالات مع عدد الإجمالي</summary>
        (List<CaseRowViewModel> Cases, int TotalCount) GetCasesPage(
            int page, int pageSize,
            string? nameFilter, string? idFilter, string? typeFilter);

        AdminEditLookupResult GetVictimForEdit(int victimId, VictimStatus expectedStatus);

        AdminEditUpdateResult UpdateVictim(
            int victimId,
            VictimStatus expectedStatus,
            AdminEditVictimViewModel model);

        /// <summary>يحذف حالة بناءً على رقم الهوية</summary>
        bool DeleteCase(string nationalId);

        /// <summary>يحذف حالة بناءً على المعرف الأساسي الداخلي</summary>
        bool DeleteCaseByVictimId(int victimId);

        /// <summary>يصدّر الحالات كـ CSV مع BOM لدعم العربية في Excel</summary>
        byte[] ExportToCsv(string? typeFilter = null);
        Task<PersonDetailsViewModel?> GetCaseDetailsAsync(int id);
         Task<bool> UpdatePersonAsync(PersonDetailsViewModel model) ;
    }
}
