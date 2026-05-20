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

        /// <summary>يحذف حالة بناءً على رقم الهوية</summary>
        bool DeleteCase(string nationalId);

        /// <summary>يصدّر الحالات كـ CSV مع BOM لدعم العربية في Excel</summary>
        byte[] ExportToCsv(string? typeFilter = null);
    }
}
