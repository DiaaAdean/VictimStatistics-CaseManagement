using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            SignInManager<IdentityUser> signInManager,
            ILogger<AccountController> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        // ── GET /Account/Login ───────────────────────────
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            // إذا كان المستخدم مسجلاً بالفعل، أعده مباشرة للداشبورد
            if (_signInManager.IsSignedIn(User))
                return RedirectToAction("Index", "Admin");

            ViewBag.ReturnUrl = returnUrl ?? "/Admin/Index"; return View(new LoginViewModel());
        }

        // ── POST /Account/Login ──────────────────────────
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            returnUrl = returnUrl ?? "/Admin";

            // منع Open Redirect
            if (!Url.IsLocalUrl(returnUrl))
                returnUrl = "/Admin/Index";

            if (!ModelState.IsValid)
                return View(model);

            // تسجيل الدخول مع تفعيل Lockout تلقائياً
            var result = await _signInManager.PasswordSignInAsync(
                userName: model.Username,
                password: model.Password,
                isPersistent: false,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                _logger.LogInformation("تم تسجيل دخول المستخدم: {Username}", model.Username);
                return LocalRedirect(returnUrl);
            }

            // تأمين الحساب – رسالة مختلفة لإعلام المستخدم الشرعي فقط
            if (result.IsLockedOut)
            {
                _logger.LogWarning("تم تأمين حساب المستخدم: {Username}", model.Username);
                ModelState.AddModelError(string.Empty,
                    "تم تأمين الحساب مؤقتاً بسبب محاولات متعددة. يرجى المحاولة بعد 15 دقيقة.");
                return View(model);
            }

            // رسالة موحدة – لا تكشف السبب (أمان ضد Enumeration)
                _logger.LogWarning("محاولة دخول فاشلة للمستخدم: {Username}", model.Username);
                ModelState.AddModelError(string.Empty, "بيانات الدخول غير صحيحة");
                return View(model);
        }

        // ── POST /Account/Logout ─────────────────────────
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            _logger.LogInformation("تم تسجيل الخروج");
            return RedirectToAction("Login", "Account");
        }
    }
}
