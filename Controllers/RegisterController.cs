using VictimStatistics.ViewModels;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Services;
using VictimStatistics.Models;
namespace VictimStatistics.Controllers
{

    public class RegisterController : Controller
    {
        public const string NationalIdTempDataKey = "RegistrationNationalId";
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
            nationalId = LocalizedDigits.ToAscii(nationalId) ?? string.Empty;

            // 1. فحص الوجود في السجل المدني
            if (!_victimService.CheckIdentityInCivilRegistry(nationalId))
            {
                ModelState.AddModelError("", "رقم الهوية غير موجود في السجل المدني.");
                ViewData["NationalId"] = nationalId;
                return View("CheckIdentity");
            }

            // 2. فحص منع التكرار
            if (_victimService.IsAlreadyRegistered(nationalId))
            {
                ModelState.AddModelError("", "هذا الشخص مسجل مسبقاً في النظام.");
                ViewData["NationalId"] = nationalId;
                return View("CheckIdentity");
            }

            var destination = status switch
            {
                VictimStatus.Martyr => (Action: "CreateMartyr", Controller: "Martyr"),
                VictimStatus.Prisoner => (Action: "CreatePrisoner", Controller: "Prisoner"),
                VictimStatus.Missing => (Action: "CreateMissing", Controller: "Missing"),
                _ => (Action: "CheckIdentity", Controller: "Register")
            };

            if (destination.Action == "CheckIdentity")
            {
                return RedirectToAction(destination.Action, destination.Controller);
            }

            TempData[NationalIdTempDataKey] = nationalId;
            return RedirectToAction(destination.Action, destination.Controller);
        }
        public IActionResult Success()
        {
            return View();
        }
    }
}
