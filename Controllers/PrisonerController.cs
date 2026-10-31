using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Controllers
{
    public class PrisonerController : Controller
    {
        private readonly IPrisonerService _prisonerService;
        private readonly IVictimService _victimService;

        public PrisonerController(IPrisonerService prisonerService, IVictimService victimService)
        {
            _prisonerService = prisonerService;
            _victimService = victimService;
        }

        [HttpGet]
        public IActionResult CreatePrisoner(string? id = null)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                TempData[RegisterController.NationalIdTempDataKey] = LocalizedDigits.ToAscii(id);
                return RedirectToAction(nameof(CreatePrisoner));
            }

            var nationalId = TempData[RegisterController.NationalIdTempDataKey] as string;
            if (string.IsNullOrEmpty(nationalId)) return RedirectToAction("CheckIdentity", "Register");
            var vm = new PrisonerViewModel
            {
                NationalId = nationalId,
            };

            return View(vm);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SavePrisoner(PrisonerViewModel model)
        {
            if (model.ArrestDate > DateTime.Now)
            {
                ModelState.AddModelError("ArrestDate", "تاريخ الاعتقال لا يمكن أن يكون في المستقبل.");
            }
            if (!ModelState.IsValid)
            {
                return View("CreatePrisoner", model);
            }
            try
            {
                if (!_victimService.CheckIdentityInCivilRegistry(model.NationalId))
                {
                    ModelState.AddModelError(nameof(model.NationalId), "رقم الهوية غير موجود في السجل المدني.");
                    return View("CreatePrisoner", model);
                }

                if (_victimService.IsAlreadyRegistered(model.NationalId))
                {
                    ModelState.AddModelError(nameof(model.NationalId), "هذا الشخص مسجل مسبقاً في النظام.");
                    return View("CreatePrisoner", model);
                }

                var result = _prisonerService.SavePrisonerData(model);
                if (result)
                {
                    return RedirectToAction("Success", "Register");
                }

               

            }
            catch (DbUpdateException ex) // إذا كنت تستخدم Entity Framework
            {
                ModelState.AddModelError("", "خطأ في قاعدة البيانات: قد يكون الرقم القومي مكرراً أو بيانات غير صالحة.");
                return View("CreatePrisoner", model);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "حدث خطأ غير متوقع. يرجى المحاولة لاحقاً.");
                return View("CreatePrisoner", model);

            }
            ModelState.AddModelError(string.Empty, "حدث خطأ أثناء حفظ البيانات. يرجى المحاولة مرة أخرى.");
            return View("CreatePrisoner", model);
        }
    }
}
