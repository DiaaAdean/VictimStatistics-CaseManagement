using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Models;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;
namespace VictimStatistics.Controllers
{
    public class MissingController : Controller
    {

        private readonly IMissingService _missingService;

        public MissingController(IMissingService missingService)
        {
            _missingService = missingService;
        }
        [HttpGet]
        public IActionResult CreateMissing(string id)
        {
            if (string.IsNullOrEmpty(id)) return RedirectToAction("CheckIdentity", "Register");
            var vm = new MissingViewModel
            {
                NationalId = id,


            };

            return View(vm);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveMissing(MissingViewModel model)
        {
            // التحقق من أن تاريخ الفقد ليس في المستقبل
            if (model.DisappearanceDate > DateTime.Now)
            {
                ModelState.AddModelError("DisappearanceDate", "تاريخ الفقد لا يمكن أن يكون في المستقبل.");
            }

            // إذا كان هناك أبناء أقل من 15، يمكن إضافة تحقق إضافي (لا يوجد وصي هنا، يمكن تخصيصه حسب حاجتك)
            // ...

         
            if (!ModelState.IsValid)
            {
                // إعادة عرض الصفحة مع الأخطاء (رسائل الـ Validation ستظهر عبر asp-validation-for)
                return View("CreateMissing", model);
            }

            try
            {


                var result = _missingService.SaveMissingData(model);

                if (result)
                {
                    // التوجيه لصفحة النجاح في كنترولر التسجيل
                    return RedirectToAction("Success", "Register");
                }
            }
            catch (DbUpdateException ex) // إذا كنت تستخدم Entity Framework
            {
                ModelState.AddModelError("", "خطأ في قاعدة البيانات: قد يكون الرقم القومي مكرراً أو بيانات غير صالحة.");
                return View("CreateMissing", model);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "حدث خطأ غير متوقع. يرجى المحاولة لاحقاً.");
                return View("CreateMissing", model);

            }
            ModelState.AddModelError("", "حدث خطأ أثناء محاولة حفظ البيانات (خدمة الحفظ أعادت false).");
                return View("CreateMissing", model);
            
       
        } 




    }
}
