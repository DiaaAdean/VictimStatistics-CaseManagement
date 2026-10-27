using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Services;
using Microsoft.Extensions.Logging;

namespace VictimStatistics.Controllers
{
    // تحديد الصلاحيات: الكنترولر هذا مسموح فقط للمستخدمين اللي عندهم رول "Admin"
    [Authorize(Roles = "Admin")]
    // حماية إضافية (CSRF): بيطلب توكن التحقق تلقائياً مع أي طلب من نوع POST/PUT/DELETE
    // عشان يمنع أي هجمات تزوير للطلبات من مواقع خارجية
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

        // ── GET /Admin/Case ──────────────────────────────
        // صفحة تفاصيل الحالة. البيانات نفسها تُجلب من CasesController عبر AJAX.
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Case(int id)
        {
            if (id <= 0)
                return RedirectToAction(nameof(Index));

            return View(id);
        }

        // ── GET /Admin/GetCases ──────────────────────────
        // API لجلب بيانات الحالات (للجدول) مع دعم الفلترة والتقسيم لصفحات
        [HttpGet]
        // منع الكاش عشان البيانات دائماً تكون حديثة (Fresh)
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        // تأكيد إن الرد رح يكون JSON، وهذا بيمنع ثغرات الـ Content-Type Sniffing
        [Produces("application/json")]
        public IActionResult GetCases(
            int page = 1,
            string? name = null,
            string? id = null,
            string? type = null)
        {
            // حماية بسيطة: لو الصفحة انبعثت أقل من 1، بنرجعها للصفحة الأولى
            if (page < 1) page = 1;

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

        // ── POST /Admin/DeleteCase ───────────────────────
        // API لحذف حالة من النظام
        [HttpPost]
        // تأكيد الحماية من هجمات الـ CSRF (رغم إنها موجودة على مستوى الكلاس، وضعها هنا يوضح النية ويوثقها)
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
