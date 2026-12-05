using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VictimStatistics.Models;
using VictimStatistics.Services;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    [AutoValidateAntiforgeryToken]

    public class CasesController : ControllerBase
    {
        private readonly IAdminService _adminService;
        private readonly ILogger<CasesController> _logger;

        public CasesController(IAdminService adminService, ILogger<CasesController> logger)
        {
            _adminService = adminService;
            _logger = logger;
        }

        // GET: /api/cases
        [HttpGet]
        public IActionResult GetCases(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? nameFilter = null,
            [FromQuery] string? idFilter = null,
            [FromQuery] string? typeFilter = null)
        {
            try
            {
                if (page < 1) page = 1;
                if (pageSize < 1) pageSize = 10;

                var (cases, totalCount) = _adminService.GetCasesPage(
                    page, pageSize, nameFilter, idFilter, typeFilter);

                return Ok(new
                {
                    success = true,
                    data = cases,
                    totalCount,
                    pageSize,
                    currentPage = page,
                    totalPages = (totalCount + pageSize - 1) / pageSize
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve cases.");
                return StatusCode(500, new
                {
                    success = false,
                    message = "تعذر تحميل الحالات حالياً."
                });
            }
        }

        // GET: /api/cases/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetCaseDetails(int id)
        {
            try
            {
                if (id <= 0)
                    return BadRequest(new { success = false, message = "الرقم التعريفي مطلوب" });

                var caseDetails = await _adminService.GetCaseDetailsAsync(id);

                if (caseDetails == null)
                    return NotFound(new { success = false, message = "الحالة غير موجودة" });

                return Ok(new
                {
                    success = true,
                    data = caseDetails
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve case details.");
                return StatusCode(500, new
                {
                    success = false,
                    message = "تعذر تحميل تفاصيل الحالة حالياً."
                });
            }
        }

        // PUT: /api/cases/{id}
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateCase(int id, [FromBody] PersonDetailsViewModel model)
        {
            try
            {
                if (model == null)
                { return BadRequest(new { success = false, message = "بيانات غير صحيحة" }); }

                if (model.VictimId != id)
                { return BadRequest(new { success = false, message = "رقم التعريف غير متطابق" }); }

                RemoveIrrelevantValidation(model.Status);
                AddBusinessValidationErrors(model);

          
                if (!ModelState.IsValid)
                    return BadRequest(new
                    {
                        success = false,
                        message = "توجد أخطاء في البيانات",
                        errors = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage))
                    });

                var result = await _adminService.UpdatePersonAsync(model);

                if (!result)
                    return BadRequest(new { success = false, message = "فشل تحديث البيانات" });

                var updatedCase = await _adminService.GetCaseDetailsAsync(id);
                if (updatedCase == null)
                {
                    return StatusCode(500, new
                    {
                        success = false,
                        message = "تم تحديث البيانات، لكن تعذر إعادة تحميل تفاصيل الحالة."
                    });
                }

                return Ok(new
                {
                    success = true,
                    message = "تم تحديث البيانات بنجاح",
                    data = updatedCase
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to update case.");
                return StatusCode(500, new
                {
                    success = false,
                    message = "تعذر تحديث بيانات الحالة حالياً."
                });
            }
        }

        private void AddBusinessValidationErrors(PersonDetailsViewModel model)
        {
            model.Spouses ??= new List<FamilySpouse>();

            if (model.Status != VictimStatus.Martyr
                && model.Status != VictimStatus.Missing
                && model.Status != VictimStatus.Prisoner)
            {
                ModelState.AddModelError(nameof(model.Status), "يرجى اختيار حالة الضحية (شهيد، مفقود، أو أسير)");
            }

            if (model.Gender == GenderType.Female && model.MaritalStatus == SocialStatus.Polygamous)
                ModelState.AddModelError(nameof(model.MaritalStatus), "حالة متعدد متاحة للذكور فقط.");

            if (string.IsNullOrWhiteSpace(model.FullName))
                ModelState.AddModelError(nameof(model.FullName), "الاسم الرباعي مطلوب");

            if (model.Status == VictimStatus.Martyr)
            {
                if (!model.MartyrdomDate.HasValue)
                    ModelState.AddModelError(nameof(model.MartyrdomDate), "تاريخ الاستشهاد مطلوب");

                if (model.HasChildrenUnder15)
                {
                    if (string.IsNullOrWhiteSpace(model.GuardianName))
                        ModelState.AddModelError(nameof(model.GuardianName), "اسم الولي مطلوب");

                    if (string.IsNullOrWhiteSpace(model.GuardianId))
                        ModelState.AddModelError(nameof(model.GuardianId), "رقم هوية الولي مطلوب");

                    if (string.IsNullOrWhiteSpace(model.GuardianPhone))
                        ModelState.AddModelError(nameof(model.GuardianPhone), "هاتف الولي مطلوب");
                }
            }

            if (model.Status == VictimStatus.Missing)
            {
                if (!model.DisappearanceDate.HasValue)
                    ModelState.AddModelError(nameof(model.DisappearanceDate), "تاريخ الاختفاء مطلوب");

                if (string.IsNullOrWhiteSpace(model.LastKnownLocation))
                    ModelState.AddModelError(nameof(model.LastKnownLocation), "آخر مكان معروف مطلوب");
            }

            if (model.ProviderType == FinancialProviderType.Bank && !model.SelectedBank.HasValue)
                ModelState.AddModelError(nameof(model.SelectedBank), "اختر البنك");

            if (model.ProviderType == FinancialProviderType.Wallet && !model.SelectedWallet.HasValue)
                ModelState.AddModelError(nameof(model.SelectedWallet), "اختر المحفظة");

            if (model.IsDisplaced && string.IsNullOrWhiteSpace(model.DisplaceLocation))
                ModelState.AddModelError(nameof(model.DisplaceLocation), "مكان النزوح مطلوب عند تحديد أن العائلة نازحة");

            foreach (var childError in RegistrationFormValidation.ValidateChildData(
                         model.HasLivingChildren,
                         model.LivingChildrenCount,
                         model.HasChildrenUnder15,
                         model.ChildrenUnder15Count))
            {
                ModelState.AddModelError(
                    childError.MemberNames.FirstOrDefault() ?? string.Empty,
                    childError.ErrorMessage ?? "بيانات الأبناء غير متوافقة.");
            }

            var spousesCount = model.Spouses.Count(s =>
                !string.IsNullOrWhiteSpace(s.SpouseName)
                || !string.IsNullOrWhiteSpace(s.SpouseNationalId)
                || s.MarriageContractDate.HasValue);

            var maritalDisallowsSpouse = model.MaritalStatus == SocialStatus.Single
                || model.MaritalStatus == SocialStatus.Divorced
                || model.MaritalStatus == SocialStatus.Widower
                || model.MaritalStatus == SocialStatus.None;

            if (maritalDisallowsSpouse && spousesCount > 0)
                ModelState.AddModelError(nameof(model.Spouses), "احذف الشريك أو غيّر الحالة الاجتماعية قبل الحفظ");

            if (model.Gender == GenderType.Female && spousesCount > 1)
                ModelState.AddModelError(nameof(model.Spouses), "لا يمكن إضافة أكثر من زوج واحد للأنثى");

            if (model.Gender == GenderType.Male && model.MaritalStatus == SocialStatus.Married && spousesCount > 1)
                ModelState.AddModelError(nameof(model.Spouses), "المتزوج يسمح له بزوجة واحدة فقط، اختر متعدد للسماح بأكثر من زوجة");

            if (model.Gender == GenderType.Male && model.MaritalStatus == SocialStatus.Polygamous && spousesCount > 4)
                ModelState.AddModelError(nameof(model.Spouses), "الحد الأقصى للتعدد هو 4 زوجات");

            if ((model.MaritalStatus == SocialStatus.Married
                    || (model.Gender == GenderType.Male && model.MaritalStatus == SocialStatus.Polygamous))
                && spousesCount == 0)
                ModelState.AddModelError(nameof(model.Spouses), "بيانات الشريك مطلوبة للحالة الاجتماعية المختارة");

            foreach (var spouse in model.Spouses.Where(s =>
                !string.IsNullOrWhiteSpace(s.SpouseName)
                || !string.IsNullOrWhiteSpace(s.SpouseNationalId)
                || s.MarriageContractDate.HasValue))
            {
                if (string.IsNullOrWhiteSpace(spouse.SpouseName))
                    ModelState.AddModelError(nameof(model.Spouses), "اسم الشريك مطلوب");

                if (string.IsNullOrWhiteSpace(spouse.SpouseNationalId))
                    ModelState.AddModelError(nameof(model.Spouses), "رقم هوية الشريك مطلوب");

                if (!spouse.MarriageContractDate.HasValue)
                    ModelState.AddModelError(nameof(model.Spouses), "تاريخ عقد الزواج مطلوب");
            }
        }

        private void RemoveIrrelevantValidation(VictimStatus status)
        {
            switch (status) 
            {
                case VictimStatus.Martyr:
                    ModelState.Remove(nameof(PersonDetailsViewModel.ArrestDate));
                    ModelState.Remove(nameof(PersonDetailsViewModel.DisappearanceDate));
                    ModelState.Remove(nameof(PersonDetailsViewModel.HealthStatusAfterArrest));
                    ModelState.Remove(nameof(PersonDetailsViewModel.CurrentPrisonName));
                    ModelState.Remove(nameof(PersonDetailsViewModel.LastKnownLocation));
                    break;
                case VictimStatus.Missing:
                    ModelState.Remove(nameof(PersonDetailsViewModel.ArrestDate));
                    ModelState.Remove(nameof(PersonDetailsViewModel.MartyrdomDate));
                    ModelState.Remove(nameof(PersonDetailsViewModel.HealthStatusAfterArrest));
                    ModelState.Remove(nameof(PersonDetailsViewModel.CurrentPrisonName));
                    ModelState.Remove(nameof(PersonDetailsViewModel.GuardianName));
                    ModelState.Remove(nameof(PersonDetailsViewModel.GuardianId));
                    ModelState.Remove(nameof(PersonDetailsViewModel.GuardianPhone));
                    break;
                case VictimStatus.Prisoner:
                    ModelState.Remove(nameof(PersonDetailsViewModel.DisappearanceDate));
                    ModelState.Remove(nameof(PersonDetailsViewModel.MartyrdomDate));
                    ModelState.Remove(nameof(PersonDetailsViewModel.LastKnownLocation));
                    ModelState.Remove(nameof(PersonDetailsViewModel.GuardianName));
                    ModelState.Remove(nameof(PersonDetailsViewModel.GuardianId));
                    ModelState.Remove(nameof(PersonDetailsViewModel.GuardianPhone));
                    break;
            }
        }

        // DELETE: /api/cases/{id}
        [HttpDelete("{id:int}")]
        public IActionResult DeleteCase(int id)
        {
            try
            {
                if (id <= 0)
                { return BadRequest(new { success = false, message = "الرقم التعريفي مطلوب" }); }

                var result = _adminService.DeleteCaseByVictimId(id);

                if (!result)
                {
                    return NotFound(new { success = false, message = "فشل الحذف أو الحالة غير موجودة" });
                }
                return Ok(new
                {
                    success = true,
                    message = "تم حذف الحالة بنجاح"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to delete case.");
                return StatusCode(500, new
                {
                    success = false,
                    message = "تعذر حذف الحالة حالياً."
                });
            }
        }

        // GET: /api/cases/stats/dashboard
        [HttpGet("stats/dashboard")]
        public IActionResult GetDashboardStats()
        {
            try
            {
                var stats = _adminService.GetDashboardStats();

                return Ok(new
                {
                    success = true,
                    data = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve dashboard statistics.");
                return StatusCode(500, new
                {
                    success = false,
                    message = "تعذر تحميل إحصائيات لوحة التحكم حالياً."
                });
            }
        }

        // GET: /api/cases/export/csv
        [HttpGet("export/csv")]
        public IActionResult ExportCsv([FromQuery] string? type = null)
        {
            try
            {
                var csvBytes = _adminService.ExportToCsv(type);

                var fileName = type switch
                {
                    "Martyr" => "martyrs.csv",
                    "Missing" => "missing.csv",
                    "Prisoner" => "prisoners.csv",
                    _ => "victims.csv"
                };

                return File(csvBytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to export case data.");
                return StatusCode(500, new
                {
                    success = false,
                    message = "تعذر تصدير البيانات حالياً."
                });
            }
        }
    }
}
