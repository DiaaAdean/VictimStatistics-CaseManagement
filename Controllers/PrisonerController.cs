using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Models;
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
            AddPrisonerBusinessValidation(model);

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
            catch (DbUpdateException)
            {
                ModelState.AddModelError("", "خطأ في قاعدة البيانات: قد يكون الرقم القومي مكرراً أو بيانات غير صالحة.");
                return View("CreatePrisoner", model);
            }
            catch (Exception)
            {
                ModelState.AddModelError("", "حدث خطأ غير متوقع. يرجى المحاولة لاحقاً.");
                return View("CreatePrisoner", model);

            }
            ModelState.AddModelError(string.Empty, "حدث خطأ أثناء حفظ البيانات. يرجى المحاولة مرة أخرى.");
            return View("CreatePrisoner", model);
        }

        private void AddPrisonerBusinessValidation(PrisonerViewModel model)
        {
            if (model.ArrestDate > DateTime.Now)
            {
                ModelState.AddModelError(nameof(model.ArrestDate), "تاريخ الاعتقال لا يمكن أن يكون في المستقبل.");
            }

            if (model.ProviderType == FinancialProviderType.Bank && !model.SelectedBank.HasValue)
            {
                ModelState.AddModelError(nameof(model.SelectedBank), "اختر البنك");
            }

            if (model.ProviderType == FinancialProviderType.Wallet && !model.SelectedWallet.HasValue)
            {
                ModelState.AddModelError(nameof(model.SelectedWallet), "اختر المحفظة");
            }

            if (model.IsDisplaced && string.IsNullOrWhiteSpace(model.DisplaceLocation))
            {
                ModelState.AddModelError(nameof(model.DisplaceLocation), "مكان النزوح مطلوب عند تحديد أن العائلة نازحة");
            }

            if (model.HasLivingChildren && !model.LivingChildrenCount.HasValue)
            {
                ModelState.AddModelError(nameof(model.LivingChildrenCount), "عدد الأطفال الأحياء مطلوب");
            }

            if (model.HasChildrenUnder15 && !model.ChildrenUnder15Count.HasValue)
            {
                ModelState.AddModelError(nameof(model.ChildrenUnder15Count), "عدد الأطفال دون 15 سنة مطلوب");
            }

            var spouses = model.Spouses ?? new List<FamilySpouse>();
            var spousesCount = spouses.Count(s =>
                !string.IsNullOrWhiteSpace(s.SpouseName)
                || !string.IsNullOrWhiteSpace(s.SpouseNationalId)
                || s.MarriageContractDate.HasValue);

            var maritalDisallowsSpouse = model.MaritalStatus == SocialStatus.Single
                || model.MaritalStatus == SocialStatus.Divorced
                || model.MaritalStatus == SocialStatus.Widower
                || model.MaritalStatus == SocialStatus.None;

            if (maritalDisallowsSpouse && spousesCount > 0)
            {
                ModelState.AddModelError(nameof(model.Spouses), "احذف الشريك أو غيّر الحالة الاجتماعية قبل الحفظ");
            }

            if (model.Gender == GenderType.Female && spousesCount > 1)
            {
                ModelState.AddModelError(nameof(model.Spouses), "لا يمكن إضافة أكثر من زوج واحد للأنثى");
            }

            if (model.Gender == GenderType.Male && model.MaritalStatus == SocialStatus.Married && spousesCount > 1)
            {
                ModelState.AddModelError(nameof(model.Spouses), "المتزوج يسمح له بزوجة واحدة فقط، اختر متعدد للسماح بأكثر من زوجة");
            }

            if (model.Gender == GenderType.Male && model.MaritalStatus == SocialStatus.Polygamous && spousesCount > 4)
            {
                ModelState.AddModelError(nameof(model.Spouses), "الحد الأقصى للتعدد هو 4 زوجات");
            }

            if ((model.MaritalStatus == SocialStatus.Married
                    || (model.Gender == GenderType.Male && model.MaritalStatus == SocialStatus.Polygamous))
                && spousesCount == 0)
            {
                ModelState.AddModelError(nameof(model.Spouses), "بيانات الشريك مطلوبة للحالة الاجتماعية المختارة");
            }

            foreach (var spouse in spouses.Where(s =>
                !string.IsNullOrWhiteSpace(s.SpouseName)
                || !string.IsNullOrWhiteSpace(s.SpouseNationalId)
                || s.MarriageContractDate.HasValue))
            {
                if (string.IsNullOrWhiteSpace(spouse.SpouseName))
                {
                    ModelState.AddModelError(nameof(model.Spouses), "اسم الشريك مطلوب");
                }

                if (string.IsNullOrWhiteSpace(spouse.SpouseNationalId))
                {
                    ModelState.AddModelError(nameof(model.Spouses), "رقم هوية الشريك مطلوب");
                }
                else if (!System.Text.RegularExpressions.Regex.IsMatch(spouse.SpouseNationalId, @"^[1-9]\d{8}$"))
                {
                    ModelState.AddModelError(nameof(model.Spouses), "رقم هوية الشريك غير صحيح");
                }

                if (!spouse.MarriageContractDate.HasValue)
                {
                    ModelState.AddModelError(nameof(model.Spouses), "تاريخ عقد الزواج مطلوب");
                }
            }
        }
    }
}
