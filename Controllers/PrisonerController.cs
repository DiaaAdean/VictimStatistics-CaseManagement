using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Controllers
{
    public class PrisonerController : Controller
    {
        private readonly IPrisonerService _prisonerService;
        public PrisonerController(IPrisonerService prisonerService)
        {
            _prisonerService = prisonerService;
        }

        [HttpGet]
        public IActionResult CreatePrisoner(string id)
        {
            if (string.IsNullOrEmpty(id)) return RedirectToAction("CheckIdentity", "Register");
            var vm = new PrisonerViewModel
            {
                NationalId = id,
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
                var result = _prisonerService.SavePrisonerData(model);
                if (result)
                {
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
            ModelState.AddModelError(string.Empty, "حدث خطأ أثناء حفظ البيانات. يرجى المحاولة مرة أخرى.");
            return View("CreatePrisoner", model);
        }
    }
}
