using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Models;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Controllers
{
    [Authorize(Roles = "Admin")]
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

        // ── POST /Admin/GetCases  → AJAX جدول الحالات ───
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult GetCases(
            int page = 1,
            string? name = null,
            string? id = null,
            string? type = null)
        {
            if (page < 1) page = 1;
            id = LocalizedDigits.ToAscii(id);

            var (cases, total) = _adminService.GetCasesPage(page, PAGE_SIZE, name, id, type);

            return Json(new
            {
                cases,
                totalPages = (int)Math.Ceiling(total / (double)PAGE_SIZE),
                currentPage = page,
                totalCount = total
            });
        }

        [HttpGet("Admin/Edit/Martyr/{victimId:int}")]
        public IActionResult EditMartyr(int victimId) =>
            ShowEditPage(victimId, VictimStatus.Martyr);

        [HttpPost("Admin/Edit/Martyr/{victimId:int}")]
        [ValidateAntiForgeryToken]
        public IActionResult SaveMartyrEdit(int victimId, AdminEditVictimViewModel model) =>
            SaveEdit(victimId, VictimStatus.Martyr, model);

        [HttpGet("Admin/Edit/Missing/{victimId:int}")]
        public IActionResult EditMissing(int victimId) =>
            ShowEditPage(victimId, VictimStatus.Missing);

        [HttpPost("Admin/Edit/Missing/{victimId:int}")]
        [ValidateAntiForgeryToken]
        public IActionResult SaveMissingEdit(int victimId, AdminEditVictimViewModel model) =>
            SaveEdit(victimId, VictimStatus.Missing, model);

        [HttpGet("Admin/Edit/Prisoner/{victimId:int}")]
        public IActionResult EditPrisoner(int victimId) =>
            ShowEditPage(victimId, VictimStatus.Prisoner);

        [HttpPost("Admin/Edit/Prisoner/{victimId:int}")]
        [ValidateAntiForgeryToken]
        public IActionResult SavePrisonerEdit(int victimId, AdminEditVictimViewModel model) =>
            SaveEdit(victimId, VictimStatus.Prisoner, model);

        private IActionResult SaveEdit(
            int victimId,
            VictimStatus expectedStatus,
            AdminEditVictimViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return ShowEditPage(victimId, expectedStatus, model);
            }

            var result = _adminService.UpdateVictim(victimId, expectedStatus, model);
            switch (result.Outcome)
            {
                case AdminEditOutcome.Success:
                    TempData["SuccessMessage"] = "تم تحديث بيانات الحالة بنجاح.";
                    return RedirectToAction(nameof(Index));
                case AdminEditOutcome.NotFound:
                case AdminEditOutcome.WrongType:
                    return NotFound();
                case AdminEditOutcome.InvalidData:
                    foreach (var error in result.Errors ?? [])
                    {
                        ModelState.AddModelError(
                            string.Join(",", error.MemberNames),
                            error.ErrorMessage ?? "البيانات غير صالحة.");
                    }
                    return ShowEditPage(victimId, expectedStatus, model);
                case AdminEditOutcome.InvalidConcurrencyToken:
                    ModelState.AddModelError(string.Empty, "تعذر التحقق من نسخة النموذج. أعد تحميل صفحة التعديل.");
                    return ShowEditPage(victimId, expectedStatus, model);
                case AdminEditOutcome.ConcurrencyConflict:
                    ModelState.AddModelError(string.Empty, "تم تعديل السجل بواسطة مستخدم آخر. أعد تحميل الصفحة وراجع التغييرات قبل الحفظ.");
                    return ShowEditPage(victimId, expectedStatus, model);
                default:
                    throw new InvalidOperationException($"Unexpected edit outcome: {result.Outcome}");
            }
        }

        private IActionResult ShowEditPage(
            int victimId,
            VictimStatus expectedStatus,
            AdminEditVictimViewModel? model = null)
        {
            var lookup = _adminService.GetVictimForEdit(victimId, expectedStatus);
            if (lookup.Outcome is AdminEditOutcome.NotFound or AdminEditOutcome.WrongType)
            {
                return NotFound();
            }

            if (lookup.Outcome != AdminEditOutcome.Success || lookup.Model is null)
            {
                throw new InvalidOperationException($"Unexpected edit lookup outcome: {lookup.Outcome}");
            }

            if (model is null)
            {
                model = lookup.Model;
            }
            else
            {
                model.Gender = lookup.Model.Gender;
                model.MaritalStatus = lookup.Model.MaritalStatus;
                model.Status = lookup.Model.Status;
                model.SpouseCount = lookup.Model.SpouseCount;
                if (string.IsNullOrEmpty(model.ConcurrencyToken))
                {
                    model.ConcurrencyToken = lookup.Model.ConcurrencyToken;
                }
            }

            ViewData["VictimId"] = victimId;
            ViewData["EditType"] = expectedStatus switch
            {
                VictimStatus.Martyr => "الشهيد",
                VictimStatus.Missing => "المفقود",
                VictimStatus.Prisoner => "الأسير",
                _ => throw new ArgumentOutOfRangeException(nameof(expectedStatus))
            };
            ViewData["SaveAction"] = expectedStatus switch
            {
                VictimStatus.Martyr => nameof(SaveMartyrEdit),
                VictimStatus.Missing => nameof(SaveMissingEdit),
                VictimStatus.Prisoner => nameof(SavePrisonerEdit),
                _ => throw new ArgumentOutOfRangeException(nameof(expectedStatus))
            };
            ViewData["EditStatus"] = expectedStatus.ToString();
            return View("EditVictim", model);
        }

        // ── POST /Admin/DeleteCase  → AJAX حذف ──────────
        [HttpPost]
        [ValidateAntiForgeryToken]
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
