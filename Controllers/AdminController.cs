using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Models;
using VictimStatistics.Services;
using Microsoft.Extensions.Logging;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Controllers
{
    [Authorize(Roles = "Admin")]
    [AutoValidateAntiforgeryToken]
    public class AdminController : Controller
    {
        private readonly IAdminService _adminService;

       
        private readonly ILogger<AdminController> _logger;

        // تحديد عدد العناصر في كل صفحة (Pagination) كثابت عشان يسهل تعديله لو لزم الأمر
        private const int PAGE_SIZE = 25;

        // حقن التبعيات (Dependency Injection) للخدمات اللي بنحتاجها
        // تم إضافة ILogger عشان نسجل العمليات الحساسة (زي الحذف والتصدير) لأغراض المراقبة (Audit)
        public AdminController(IAdminService adminService, ILogger<AdminController> logger)
        {
            _adminService = adminService;
            _logger = logger;
        }

        // ── GET /Admin ───────────────────────────────────
        // صفحة الداشبورد الرئيسية للإدمن
        [HttpGet]
        // أمان الداشبورد: منع المتصفح أو أي بروكسي وسيط من تخزين (Cache) هذه الصفحة
        // عشان لو الإدمن عمل تسجيل خروج، ما يقدر شخص ثاني يرجع للصفحة من الـ History
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Index()
        {
            // جلب إحصائيات الداشبورد (أرقام وملخصات) وإرسالها للـ View
            var vm = _adminService.GetDashboardStats();
            return View(vm);
        }

        // صفحة تفاصيل الحالة. البيانات نفسها تُجلب من CasesController عبر AJAX.
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Case(int id)
        {
            if (id <= 0)
                return RedirectToAction(nameof(Index));

            return View(id);
        }

        // API لجلب بيانات الحالات (للجدول) مع دعم الفلترة والتقسيم لصفحات
        [HttpGet]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [Produces("application/json")]
        public IActionResult GetCases(
            int page = 1,
            string? name = null,
            string? id = null,
            string? type = null)
        {
            // حماية بسيطة: لو الصفحة انبعثت أقل من 1، بنرجعها للصفحة الأولى
            if (page < 1) page = 1;
            id = LocalizedDigits.ToAscii(id);

            // جلب البيانات بناءً على الفلاتر والصفحة الحالية
            var (cases, total) = _adminService.GetCasesPage(page, PAGE_SIZE, name, id, type);

            // تغليف البيانات مع معلومات الـ Pagination في ملف JSON واحد
            return Json(new
            {
                cases,
                totalPages = (int)Math.Ceiling(total / (double)PAGE_SIZE), // حساب إجمالي الصفحات
                currentPage = page,
                totalCount = total // إجمالي عدد الحالات اللي طابقت الفلتر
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
            // التحقق من صحة المدخلات (Validation)
            if (string.IsNullOrWhiteSpace(req?.NationalId))
                return BadRequest(new { success = false, message = "رقم الهوية مطلوب" });

            // Audit Trail: تسجيل عملية الحذف في اللوجز
            // مفيد جداً لمعرفة "مين حذف إيش" في حال صارت مشكلة
            _logger.LogWarning("حذف حالة: {NationalId} | منفذ بواسطة: {User}",
                req.NationalId, User.Identity?.Name ?? "unknown");

            // تنفيذ الحذف عن طريق الـ Service
            var ok = _adminService.DeleteCase(req.NationalId);

            // إرجاع النتيجة للواجهة الأمامية (Frontend)
            return Json(new
            {
                success = ok,
                message = ok
                    ? "تم حذف الحالة بنجاح"
                    : "حدث خطأ أثناء الحذف. يرجى المحاولة مرة أخرى."
            });
        }

        // ── GET /Admin/Export ────────────────────────────
        // API لتصدير البيانات إلى ملف Excel/CSV
        [HttpGet]
        // منع الكاش نهائياً لأن هذه ملفات حساسة جداً وما بصير تتخزن في المتصفح
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Export(string? type = null)
        {
            // أمان: تطبيق نظام "القائمة البيضاء" (Whitelist) للقيم المسموحة فقط
            // هذا بيمنع أي محاولة لتمرير قيم خبيثة أو غير متوقعة للـ Service
            var allowed = new HashSet<string?> { null, "Martyr", "Missing", "Prisoner" };
            if (!allowed.Contains(type))
                return BadRequest(new { message = "نوع التصدير غير صالح" });

            // Audit Trail: تسجيل مين اللي سحب البيانات ونوع البيانات اللي سحبها
            _logger.LogInformation("تصدير بيانات: type={Type} | منفذ بواسطة: {User}",
                type ?? "All", User.Identity?.Name ?? "unknown");

            // جلب البيانات كبايتات (Bytes) لتجهيزها للتحميل
            var bytes = _adminService.ExportToCsv(type);

            // تحديد اسم الملف ديناميكياً بناءً على نوع التصدير اللي طلبه المستخدم
            var fileName = type switch
            {
                "Martyr" => "كشف_الشهداء.csv",
                "Missing" => "كشف_المفقودين.csv",
                "Prisoner" => "كشف_الأسرى.csv",
                _ => "جميع_الحالات.csv"
            };

            // إرجاع الملف بصيغة CSV مع تحديد الـ Encoding لدعم اللغة العربية (utf-8)
            return File(bytes, "text/csv; charset=utf-8", fileName);
        }
        //[HttpGet]
        //public IActionResult GetDetails( int itemId)
        //{
          
        //}

    // كلاس لنقل البيانات (DTO) الخاصة بطلب الحذف
    public class DeleteCaseRequest
    {
        public string? NationalId { get; set; }
    }

}}
