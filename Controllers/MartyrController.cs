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
        public IActionResult CreateMartyr(string id)
        {
            if (string.IsNullOrEmpty(id)) return RedirectToAction("CheckIdentity", "Register");

            var vm = new MartyrViewModel
            {
                NationalId = id,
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
            if (model.HasChildrenUnder15)
            {
                if (string.IsNullOrWhiteSpace(model.GuardianName))
                {
                    ModelState.AddModelError("GuardianName", "يجب إدخال اسم الوصي لأن الشهيد لديه أطفال.");
                }

                if (string.IsNullOrWhiteSpace(model.GuardianId))
                {
                    ModelState.AddModelError("GuardianId", "يجب إدخال رقم هوية الوصي.");
                }

                if (string.IsNullOrWhiteSpace(model.GuardianPhone))
                {
                    ModelState.AddModelError("GuardianPhone", "يجب إدخال رقم تواصل الوصي.");
                }
            }
            try { 
            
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

 