using VictimStatistics.ViewModels;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Services;
using VictimStatistics.Models;
namespace VictimStatistics.Controllers
{

    public class RegisterController : Controller
    {
       private readonly IVictimService _victimService;

        // 3. التعديل: اسم الـ Constructor يجب أن يكون نفس اسم الكلاس
        public RegisterController(IVictimService victimService)
        {
            _victimService = victimService;
        }
        [HttpGet]
        public IActionResult CheckIdentity()
        {
            return View(); 
        }

        [HttpPost]
        public IActionResult ValidateIdentity(string nationalId, VictimStatus status)
        {
            //// 1. فحص الوجود في السجل المدني
            //if (!_victimService.CheckIdentityInCivilRegistry(nationalId))
            //{
            //    ModelState.AddModelError("", "رقم الهوية غير موجود في السجل المدني.");
            //    return View("CheckIdentity");
            //}

            // 2. فحص منع التكرار
            if (_victimService.IsAlreadyRegistered(nationalId))
            {
                ModelState.AddModelError("", "هذا الشخص مسجل مسبقاً في النظام.");
                return View("CheckIdentity");
            }

            // 3. التوجيه بناءً على الحالة (التعديل هنا)
            return status switch
            {
                VictimStatus.Martyr => RedirectToAction("CreateMartyr", "Martyr", new { id = nationalId }),
                VictimStatus.Prisoner => RedirectToAction("CreatePrisoner", "Prisoner", new { id = nationalId }),
                VictimStatus.Missing => RedirectToAction("CreateMissing", "Missing", new { id = nationalId }),
                _ => RedirectToAction("CheckIdentity")
            };
        
        
        }
        public IActionResult Success()
        {
            return View();
        }
    }
}
