using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Services;

namespace VictimStatistics.Controllers
{
    //[Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly IAdminService _adminService;
        private const int PAGE_SIZE = 25;

        public AdminController(IAdminService adminService)
        {
            _adminService = adminService;
        }

        // ── GET /Admin  → لوحة القيادة ──────────────────
        [HttpGet]
        public IActionResult Index()
        {
            var vm = _adminService.GetDashboardStats();
            return View(vm);
        }

        // ── GET /Admin/GetCases  → AJAX جدول الحالات ────
        [HttpGet]
        public IActionResult GetCases(
            int page = 1,
            string? name = null,
            string? id = null,
            string? type = null)
        {
            if (page < 1) page = 1;

            var (cases, total) = _adminService.GetCasesPage(page, PAGE_SIZE, name, id, type);

            return Json(new
            {
                cases,
                totalPages = (int)Math.Ceiling(total / (double)PAGE_SIZE),
                currentPage = page,
                totalCount = total
            });
        }

        // ── POST /Admin/DeleteCase  → AJAX حذف ──────────
        [HttpPost]
        //[ValidateAntiForgeryToken]
        public IActionResult DeleteCase([FromBody] DeleteCaseRequest req)
        {
            if (string.IsNullOrWhiteSpace(req?.NationalId))
                return BadRequest(new { success = false, message = "رقم الهوية مطلوب" });

            var ok = _adminService.DeleteCase(req.NationalId);
            return Json(new
            {
                success = ok,
                message = ok ? "تم حذف الحالة بنجاح" : "حدث خطأ أثناء الحذف. يرجى المحاولة مرة أخرى."
            });
        }

        // ── GET /Admin/Export?type=  → تنزيل CSV ────────
        [HttpGet]
        public IActionResult Export(string? type = null)
        {
            var bytes = _adminService.ExportToCsv(type);

            var fileName = type switch
            {
                "Martyr" => "كشف_الشهداء.csv",
                "Missing" => "كشف_المفقودين.csv",
                "Prisoner" => "كشف_الأسرى.csv",
                _ => "جميع_الحالات.csv"
            };

            return File(bytes, "text/csv; charset=utf-8", fileName);
        }
    }

    /// <summary>نموذج طلب الحذف عبر AJAX</summary>
    public class DeleteCaseRequest
    {
        public string? NationalId { get; set; }
    }
}
