using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Models;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Controllers
{
    public class MartyrController : Controller
    {
        private readonly IVictimService _victimService;

        public MartyrController(IVictimService victimService)
        {
            _victimService = victimService;
        }

        // عرض صفحة الإدخال
        [HttpGet]
        public IActionResult CreateMartyr(string? id = null)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                TempData[RegisterController.NationalIdTempDataKey] = LocalizedDigits.ToAscii(id);
                return RedirectToAction(nameof(CreateMartyr));
            }

            var nationalId = TempData[RegisterController.NationalIdTempDataKey] as string;
            if (string.IsNullOrEmpty(nationalId)) return RedirectToAction("CheckIdentity", "Register");

            var vm = new MartyrViewModel
            {
                NationalId = nationalId,
                GuardianName = string.Empty,
                GuardianId = string.Empty,
                GuardianPhone = string.Empty,
                MaritalStatus = SocialStatus.None
            };

            return View(vm); // سيبحث عن ملف Views/Martyr/Create.cshtml
        }

        // استقبال بيانات الحفظ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveMartyr(MartyrViewModel model)
        {
            if (!ModelState.IsValid)
            {
                // إعادة عرض الصفحة مع الأخطاء (رسائل الـ Validation ستظهر عبر asp-validation-for)
                return View("CreateMartyr", model);
            }
            try
            {
                if (!_victimService.CheckIdentityInCivilRegistry(model.NationalId))
                {
                    ModelState.AddModelError(nameof(model.NationalId), "رقم الهوية غير موجود في السجل المدني.");
                    return View("CreateMartyr", model);
                }

                if (_victimService.IsAlreadyRegistered(model.NationalId))
                {
                    ModelState.AddModelError(nameof(model.NationalId), "هذا الشخص مسجل مسبقاً في النظام.");
                    return View("CreateMartyr", model);
                }

                var result = _victimService.SaveMartyrData(model);
                if (result)
                {
                    return RedirectToAction("Success", "Register");
                }

                ModelState.AddModelError("", "حدث خطأ أثناء محاولة حفظ البيانات (خدمة الحفظ أعادت false).");
                return View("CreateMartyr", model);
            }
            catch (DbUpdateException ex) // إذا كنت تستخدم Entity Framework
            {
                // تسجيل الخطأ في ملف اللوق (يفضل استخدام ILogger)
                ModelState.AddModelError("", "خطأ في قاعدة البيانات: قد يكون الرقم القومي مكرراً أو بيانات غير صالحة.");
                return View("CreateMartyr", model);
            }
            catch (Exception ex)
            {
                // سجل الخطأ
                ModelState.AddModelError("", "حدث خطأ غير متوقع. يرجى المحاولة لاحقاً.");
                return View("CreateMartyr", model);
            }
        }
    }
}

 