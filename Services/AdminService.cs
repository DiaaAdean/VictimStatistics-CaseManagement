using System.Data;
using DocumentFormat.OpenXml.Drawing.Diagrams;
using DocumentFormat.OpenXml.InkML;
using DocumentFormat.OpenXml.Math;
using DocumentFormat.OpenXml.Spreadsheet;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Reflection;
using System.Text;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.ViewModels;
using MissingVictim = VictimStatistics.Models.Missing;

namespace VictimStatistics.Services
{
    public class AdminService : IAdminService
    {
        private readonly ApplicationDbContext _context;
        private readonly IDataProtector _editProtector;

        public AdminService(ApplicationDbContext context, IDataProtectionProvider dataProtectionProvider)
        {
            _context = context;
            _editProtector = dataProtectionProvider.CreateProtector("VictimStatistics.AdminEdit.v1");
        }
        // --- الميثود العامة لتوليد القوائم (الخطوة الأساسية) ---
        public static SelectList GetEnumSelectList<TEnum>(object? selectedValue = null) where TEnum : struct
        {
            var values = Enum.GetValues(typeof(TEnum)).Cast<TEnum>()
                .Select(e =>
                {
                    var enumName = e.ToString() ?? string.Empty;
                    var member = e.GetType().GetMember(enumName).FirstOrDefault();
                    return new
                    {
                        Id = Convert.ToInt32(e),
                        Name = member?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? enumName
                    };
                });
            return new SelectList(values, "Id", "Name", selectedValue);
        }

        // ════════════════════════════════════════════════════════════════════════════
        // لوحة القيادة (Dashboard)
        // ════════════════════════════════════════════════════════════════════════════
        public AdminDashboardViewModel GetDashboardStats()
        {
            var today = DateTime.Today;
            var since24 = DateTime.Now.AddHours(-24);
            var sevenDaysAgo = today.AddDays(-6);

            var vm = new AdminDashboardViewModel
            {
                TotalRegistered = _context.Victims.Count(),
                TotalMartyrs = _context.Victims.Count(v => v.Status == VictimStatus.Martyr),
                TotalMissing = _context.Victims.Count(v => v.Status == VictimStatus.Missing),
                TotalPrisoners = _context.Victims.Count(v => v.Status == VictimStatus.Prisoner),
                Last24HoursCount = _context.Victims.Count(v => v.RecordedAt >= since24),
                MaleCount = _context.Victims.Count(v => v.Gender == GenderType.Male),
                FemaleCount = _context.Victims.Count(v => v.Gender == GenderType.Female),
            };

            var ageData = _context.Victims
                .Where(v => v.BirthDate != null)
                .Select(v => new
                {
                    BirthDate = v.BirthDate!.Value,
                    Status = v.Status,
                    MartyrdomDate = v is Martyr ? ((Martyr)v).MartyrdomDate : (DateTime?)null
                })
                .ToList();

            foreach (var item in ageData)
            {
                DateTime referenceDate = today;

                if (item.Status == VictimStatus.Martyr && item.MartyrdomDate.HasValue)
                {
                    referenceDate = item.MartyrdomDate.Value.Date;
                }

                var age = referenceDate.Year - item.BirthDate.Year;

                if (item.BirthDate.Date > referenceDate.AddYears(-age))
                    age--;

                if (age < 18) vm.AgeUnder18++;
                else if (age <= 60) vm.Age18To60++;
                else vm.AgeOver60++;
            }

            var recentDates = _context.Victims
                .Where(v => v.RecordedAt >= sevenDaysAgo)
                .Select(v => v.RecordedAt.Date)
                .ToList();

            for (int i = 6; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                vm.Last7DaysLabels.Add(date.ToString("dd/MM"));
                vm.Last7DaysData.Add(recentDates.Count(d => d == date));
            }

            return vm;
        }

        // ════════════════════════════════════════════════════════════════════════════
        // إدارة الحالات – صفحات + فلاتر
        // ════════════════════════════════════════════════════════════════════════════
        public (List<CaseRowViewModel> Cases, int TotalCount) GetCasesPage(
            int page, int pageSize,
            string? nameFilter, string? idFilter, string? typeFilter)
        {
           
                var query = _context.Victims.AsQueryable();

                if (!string.IsNullOrWhiteSpace(nameFilter))
                    query = query.Where(v => v.FullName.Contains(nameFilter));

                if (!string.IsNullOrWhiteSpace(idFilter))
                    query = query.Where(v => v.NationalId.Contains(idFilter));

                if (!string.IsNullOrWhiteSpace(typeFilter)
                    && Enum.TryParse<VictimStatus>(typeFilter, out var statusEnum))
                    query = query.Where(v => v.Status == statusEnum);

                var total = query.Count();

                var rows = query
                    .OrderByDescending(v => v.RecordedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList()
                    .Select(v => new CaseRowViewModel
                    {
                        VictimId = v.VictimId,
                        NationalId = v.NationalId,
                        FullName = v.FullName,
                        Gender = v.Gender switch
                        {
                            GenderType.Male => "ذكر",
                            GenderType.Female => "أنثى",
                            _ => "-"
                        },
                        CaseType = GetStatusAr(v.Status),
                        CaseTypeKey = v.Status.ToString(),
                        Address = GetAddressAr(v.Address),
                        MaritalStatus = GetMaritalAr(v.MaritalStatus),
                        RecordedAt = v.RecordedAt.ToString("yyyy/MM/dd")

                    })
                    .ToList();
                foreach (var v in query.Take(10))
                {
                    Console.WriteLine(
                        $"{v.VictimId} | {v.Gender} | {v.Address} | {v.MaritalStatus}");
                }
                return (rows, total);
            
        }

        public AdminEditLookupResult GetVictimForEdit(int victimId, VictimStatus expectedStatus)
        {
            var victim = _context.Victims
                .Include(v => v.Spouses)
                .AsNoTracking()
                .SingleOrDefault(v => v.VictimId == victimId);

            if (victim is null)
            {
                return new AdminEditLookupResult(AdminEditOutcome.NotFound);
            }

            if (!HasExpectedType(victim, expectedStatus))
            {
                return new AdminEditLookupResult(AdminEditOutcome.WrongType);
            }

            var model = MapToEditModel(victim);
            model.ConcurrencyToken = ProtectVersion(victim, expectedStatus);
            return new AdminEditLookupResult(AdminEditOutcome.Success, model);
        }

        public AdminEditUpdateResult UpdateVictim(
            int victimId,
            VictimStatus expectedStatus,
            AdminEditVictimViewModel model)
        {
            using var transaction = _context.Database.IsRelational()
                ? _context.Database.BeginTransaction(IsolationLevel.Serializable)
                : null;

            var victim = _context.Victims
                .Include(v => v.Spouses)
                .SingleOrDefault(v => v.VictimId == victimId);

            if (victim is null)
            {
                return new AdminEditUpdateResult(AdminEditOutcome.NotFound);
            }

            if (!HasExpectedType(victim, expectedStatus))
            {
                return new AdminEditUpdateResult(AdminEditOutcome.WrongType);
            }

            var versionResult = CheckVersion(model.ConcurrencyToken, victim, victimId, expectedStatus);
            if (versionResult != AdminEditOutcome.Success)
            {
                return new AdminEditUpdateResult(versionResult);
            }

            var errors = ValidateEditModel(model, victim, expectedStatus);
            if (_context.Victims.Any(v => v.VictimId != victimId && v.NationalId == model.NationalId))
            {
                errors.Add(new ValidationResult("رقم الهوية مسجل مسبقاً.", [nameof(model.NationalId)]));
            }

            if (errors.Count > 0)
            {
                return new AdminEditUpdateResult(AdminEditOutcome.InvalidData, errors);
            }

            victim.NationalId = model.NationalId;
            victim.FullName = model.FullName;
            victim.BirthDate = model.BirthDate;
            victim.ProviderType = model.ProviderType;
            victim.SelectedBank = model.ProviderType == FinancialProviderType.Bank ? model.SelectedBank : null;
            victim.SelectedWallet = model.ProviderType == FinancialProviderType.Wallet ? model.SelectedWallet : null;
            victim.FinancialAccountNumber = model.FinancialAccountNumber;
            victim.Address = model.Address;
            victim.IsDisplaced = model.IsDisplaced;
            victim.DisplaceLocation = model.IsDisplaced ? model.DisplaceLocation : null;
            victim.HasLivingChildren = model.HasLivingChildren;
            victim.LivingChildrenCount = model.HasLivingChildren ? model.LivingChildrenCount : null;
            victim.HasChildrenUnder15 = model.HasChildrenUnder15;
            victim.ChildrenUnder15Count = model.HasChildrenUnder15 ? model.ChildrenUnder15Count : null;
            victim.PhoneNumber = model.PhoneNumber;
            victim.PhoneNumber2 = model.PhoneNumber2;

            switch (victim)
            {
                case Martyr martyr:
                    martyr.MartyrdomDate = model.MartyrdomDate;
                    martyr.GuardianName = model.GuardianName;
                    martyr.GuardianId = model.GuardianId;
                    martyr.GuardianPhone = model.GuardianPhone;
                    break;
                case MissingVictim missing:
                    missing.DisappearanceDate = model.DisappearanceDate;
                    missing.LastKnownLocation = model.LastKnownLocation!;
                    break;
                case Prisoner prisoner:
                    prisoner.ArrestDate = model.ArrestDate;
                    prisoner.CurrentPrisonName = model.CurrentPrisonName ?? string.Empty;
                    prisoner.HealthStatusAfterArrest = model.HealthStatusAfterArrest!;
                    break;
            }

            try
            {
                _context.SaveChanges();
                transaction?.Commit();
                return new AdminEditUpdateResult(AdminEditOutcome.Success);
            }
            catch (DbUpdateConcurrencyException)
            {
                return new AdminEditUpdateResult(AdminEditOutcome.ConcurrencyConflict);
            }
        }

        // ════════════════════════════════════════════════════════════════════════════
        // الحذف الآمن للحالة وملحقاتها
        // ════════════════════════════════════════════════════════════════════════════
        public bool DeleteCase(string nationalId)
        {
            try
            {
                var victim = _context.Victims.FirstOrDefault(v => v.NationalId == nationalId);
                return DeleteVictim(victim);
            }
            catch
            {
                return false;
            }
        }

        public bool DeleteCaseByVictimId(int victimId)
        {
            try
            {
                var victim = _context.Victims.FirstOrDefault(v => v.VictimId == victimId);
                return DeleteVictim(victim);
            }
            catch
            {
                return false;
            }
        }

        private bool DeleteVictim(Victim? victim)
        {
            if (victim == null) return false;

            var spouses = _context.Spouses
                .Where(s => s.VictimId == victim.VictimId)
                .ToList();

            if (spouses.Any())
                _context.Spouses.RemoveRange(spouses);

            _context.Victims.Remove(victim);
            return _context.SaveChanges() > 0;
        }

        // ════════════════════════════════════════════════════════════════════════════
        // تصدير CSV صاروخي للملفات الضخمة (13,000+ سجل)
        // ════════════════════════════════════════════════════════════════════════════
        public byte[] ExportToCsv(string? typeFilter = null)
        {
            try
            {
                var victimStatus = ParseVictimStatus(typeFilter);

                // 🔥 السر هنا: AsNoTracking تمنع استهلاك الرام، و Include تمنع الـ N+1 Problem
                var query = _context.Victims
                    .AsNoTracking()
                    .Include(v => v.Spouses)
                    .AsQueryable();

                if (victimStatus.HasValue)
                {
                    query = query.Where(v => v.Status == victimStatus.Value);
                }

                // سحب الداتا للرام دفعة واحدة بفضل الـ AsNoTracking (سريع جداً لـ 13 ألف ريكورد)
                var victims = query.OrderByDescending(v => v.RecordedAt).ToList();

                var sb = new StringBuilder();

                // الترويسة الديناميكية
                sb.AppendLine(GetHeaderByType(victimStatus));

                foreach (var victim in victims)
                {
                    var csvLine = BuildCsvLine(victim, victimStatus);
                    sb.AppendLine(csvLine);
                }

                return Encoding.UTF8.GetPreamble()
                    .Concat(Encoding.UTF8.GetBytes(sb.ToString()))
                    .ToArray();
            }
            catch (Exception ex)
            {
                var errorCsv = Encoding.UTF8.GetBytes($"خطأ في التصدير: {ex.Message}");
                return Encoding.UTF8.GetPreamble().Concat(errorCsv).ToArray();
            }
        }

        // ════════════════════════════════════════════════════════════════════════════
        // بناء صف CSV واحد
        // ════════════════════════════════════════════════════════════════════════════
        private string BuildCsvLine(Victim victim, VictimStatus? typeFilter)
        {
            // ── البيانات الأساسية المشتركة ──
            var basicData = new[]
            {
                FormatAsText(victim.NationalId),
                EscapeCsv(victim.FullName),
                GetGenderAr(victim.Gender),
                victim.BirthDate?.Date.ToString("yyyy/MM/dd") ?? "",
                GetStatusAr(victim.Status),
                GetAddressAr(victim.Address),
                GetMaritalAr(victim.MaritalStatus),
                FormatAsText(victim.PhoneNumber),
                FormatAsText(victim.PhoneNumber2),
                victim.RecordedAt.Date.ToString("yyyy/MM/dd")
            };

            // ── حقول مالية مشتركة ──
            var financialData = new[]
            {
                GetProviderAr(victim.ProviderType),
                victim.ProviderType == FinancialProviderType.Bank ? GetBankAr(victim.SelectedBank) : "-",
                victim.ProviderType == FinancialProviderType.Wallet ? GetWalletAr(victim.SelectedWallet) : "-",
                FormatAsText(victim.FinancialAccountNumber)
            };

            // ── حقول السكن ──
            var housingData = new[]
            {
                victim.IsDisplaced ? "نعم" : "لا",
                EscapeCsv(victim.DisplaceLocation)
            };

            // ── حقول الأسرة ──
            var familyData = new[]
            {
                victim.HasLivingChildren ? "نعم" : "لا",
                victim.LivingChildrenCount?.ToString() ?? "",
                victim.HasChildrenUnder15 ? "نعم" : "لا",
                victim.ChildrenUnder15Count?.ToString() ?? ""
            };

            var line = string.Join(",", basicData);
            line += "," + string.Join(",", financialData);
            line += "," + string.Join(",", housingData);
            line += "," + string.Join(",", familyData);

            // إضافة بيانات النوع + بيانات الزوجات
            line += "," + GetTypeSpecificData(victim, typeFilter);
            line += "," + GetSpouseData(victim);

            return line;
        }

        // ════════════════════════════════════════════════════════════════════════════
        // الحقول الخاصة بنوع الحالة
        // ════════════════════════════════════════════════════════════════════════════
        private string GetTypeSpecificData(Victim victim, VictimStatus? typeFilter)
        {
            var fields = new List<string>();

            bool exportAll = typeFilter == null;

            if (typeFilter == VictimStatus.Martyr || exportAll)
            {
                if (victim is Martyr martyr)
                {
                    fields.Add(martyr.MartyrdomDate?.Date.ToString("yyyy/MM/dd") ?? "");
                    fields.Add(EscapeCsv(martyr.GuardianName));
                    fields.Add(FormatAsText(martyr.GuardianId));
                    fields.Add(FormatAsText(martyr.GuardianPhone));
                }
                else
                {
                    fields.AddRange(new[] { "", "", "", "" });
                }
            }

            if (typeFilter == VictimStatus.Missing || exportAll)
            {
                if (victim is VictimStatistics.Models.Missing missing)
                {
                    fields.Add(missing.DisappearanceDate?.Date.ToString("yyyy/MM/dd") ?? "");
                    fields.Add(EscapeCsv(missing.LastKnownLocation));
                }
                else
                {
                    fields.AddRange(new[] { "", "" });
                }
            }

            if (typeFilter == VictimStatus.Prisoner || exportAll)
            {
                if (victim is Prisoner prisoner)
                {
                    fields.Add(prisoner.ArrestDate?.Date.ToString("yyyy/MM/dd") ?? "");
                    fields.Add(EscapeCsv(prisoner.CurrentPrisonName));
                    fields.Add(EscapeCsv(prisoner.HealthStatusAfterArrest));
                }
                else
                {
                    fields.AddRange(new[] { "", "", "" });
                }
            }

            return string.Join(",", fields);
        }

        // ════════════════════════════════════════════════════════════════════════════
        // بيانات الزوجات
        // ════════════════════════════════════════════════════════════════════════════
        private string GetSpouseData(Victim victim)
        {
            // تم جلب الزوجات مسبقاً عبر Include، فلا حاجة للاتصال بقاعدة البيانات هنا!
            var spouses = victim.Spouses?
                .OrderBy(s => s.MarriageContractDate)
                .ToList() ?? new List<FamilySpouse>();

            var fields = new List<string>();

            for (int i = 0; i < 4; i++)
            {
                if (i < spouses.Count)
                {
                    var spouse = spouses[i];
                    fields.Add(EscapeCsv(spouse.SpouseName));
                    fields.Add(FormatAsText(spouse.SpouseNationalId));
                    fields.Add(spouse.MarriageContractDate?.Date.ToString("yyyy/MM/dd") ?? "");
                }
                else
                {
                    fields.Add("");
                    fields.Add("");
                    fields.Add("");
                }
            }

            return string.Join(",", fields);
        }

        // ════════════════════════════════════════════════════════════════════════════
        // الترويسة الديناميكية حسب النوع
        // ════════════════════════════════════════════════════════════════════════════
        private string GetHeaderByType(VictimStatus? typeFilter)
        {
            var headers = new List<string>
            {
                "رقم الهوية", "الاسم الرباعي", "الجنس", "تاريخ الميلاد", "نوع الحالة",
                "منطقة السكن", "الحالة الاجتماعية", "رقم الهاتف الأول", "رقم الهاتف الثاني",
                "تاريخ التسجيل",
                "المزود المالي", "اسم البنك", "اسم المحفظة", "رقم الحساب",
                "هل نزح؟", "مكان النزوح",
                "هل له أطفال أحياء؟", "عدد الأطفال الأحياء",
                "هل له أطفال دون 15 سنة؟", "عدد الأطفال دون 15"
            };

            if (typeFilter == VictimStatus.Martyr)
            {
                headers.AddRange(new[] { "تاريخ الاستشهاد", "اسم الوصي", "رقم هوية الوصي", "هاتف الوصي" });
            }
            else if (typeFilter == VictimStatus.Missing)
            {
                headers.AddRange(new[] { "تاريخ الاختفاء", "آخر موقع معروف" });
            }
            else if (typeFilter == VictimStatus.Prisoner)
            {
                headers.AddRange(new[] { "تاريخ الاعتقال", "اسم السجن الحالي", "الحالة الصحية بعد الأسر" });
            }
            else
            {
                headers.AddRange(new[]
                {
                    "تاريخ الاستشهاد", "اسم الوصي", "رقم هوية الوصي", "هاتف الوصي",
                    "تاريخ الاختفاء", "آخر موقع معروف",
                    "تاريخ الاعتقال", "اسم السجن الحالي", "الحالة الصحية بعد الأسر"
                });
            }

            // إضافة الترويسة لـ 4 زوجات
            for (int i = 1; i <= 4; i++)
            {
                headers.AddRange(new[] { $"اسم الزوجة {i}", $"رقم هوية الزوجة {i}", $"تاريخ عقد الزواج {i}" });
            }

            return string.Join(",", headers);
        }



        public async Task<PersonDetailsViewModel?> GetCaseDetailsAsync(int id)
        {
            // 1. نبحث في جدول الأب (الأساسي) - الـ EF سيعيد الكائن بنوعه الفعلي (شهيد، جريح، إلخ)
            var person = await _context.Victims
                                       .Include(v => v.Spouses) // إذا كان هناك علاقات مرتبطة بالأب
                                       .FirstOrDefaultAsync(v => v.VictimId == id);

            if (person == null)
            {
                return null;
            }

                // 2. تجهيز الـ ViewModel المشترك للبيانات الأساسية
                var model = new PersonDetailsViewModel
                {
                    VictimId = person.VictimId,
                    FullName = person.FullName,
                    NationalId = person.NationalId,
                    BirthDate = person.BirthDate,
                    Gender = person.Gender,

                    // تحديد نوع الكائن لتسهيل التحكم فيه بالـ View
                    Status = person.Status,
                    ProviderType = person.ProviderType,
                    SelectedBank = person.SelectedBank,
                    SelectedWallet = person.SelectedWallet,
                    FinancialAccountNumber = person.FinancialAccountNumber,
                    Address = person.Address,
                    IsDisplaced = person.IsDisplaced,
                    DisplaceLocation = person.DisplaceLocation,

                    MaritalStatus = person.MaritalStatus,

                    HasLivingChildren = person.HasLivingChildren,
                    LivingChildrenCount = person.LivingChildrenCount,
                    HasChildrenUnder15 = person.HasChildrenUnder15,
                    ChildrenUnder15Count = person.ChildrenUnder15Count,
                    PhoneNumber = person.PhoneNumber,
                    PhoneNumber2 = person.PhoneNumber2,
                    Spouses = person.Spouses?.Select(s => new FamilySpouse
                    {
                        Id = s.Id,
                        SpouseName = s.SpouseName,
                        SpouseNationalId = s.SpouseNationalId,
                        MarriageContractDate = s.MarriageContractDate
                    }).ToList() ?? new()
                };


                // جلب البيانات الخاصة حسب النوع
                switch (person.Status)
                {
                    case VictimStatus.Martyr:
                        var martyr = await _context.Martyrs
                            .FirstOrDefaultAsync(m => m.VictimId == person.VictimId);
                        if (martyr != null)
                        {
                            model.MartyrdomDate = martyr.MartyrdomDate;
                            model.GuardianName = martyr.GuardianName;
                            model.GuardianId = martyr.GuardianId;
                            model.GuardianPhone = martyr.GuardianPhone;
                        }
                        break;

                    case VictimStatus.Missing:
                        var missing = await _context.Missings
                            .FirstOrDefaultAsync(m => m.VictimId == person.VictimId);
                        if (missing != null)
                        {
                            model.DisappearanceDate = missing.DisappearanceDate;
                            model.LastKnownLocation = missing.LastKnownLocation ?? string.Empty;
                        }
                        break;

                    case VictimStatus.Prisoner:
                        var prisoner = await _context.Prisoners
                            .FirstOrDefaultAsync(p => p.VictimId == person.VictimId);
                        if (prisoner != null)
                        {
                            model.ArrestDate = prisoner.ArrestDate;
                            model.CurrentPrisonName = prisoner.CurrentPrisonName;
                            model.HealthStatusAfterArrest = prisoner.HealthStatusAfterArrest;
                        }
                        break;
                }

                return model;
            }

        /// <summary>
        /// تحديث بيانات الضحية وحفظها في قاعدة البيانات
        /// - تحديث البيانات الأساسية
        /// - تحديث الأزواج (إضافة/تعديل/حذف)
        /// - تحديث البيانات الخاصة بالنوع
        /// </summary>
        public async Task<bool> UpdatePersonAsync(PersonDetailsViewModel model)
        {
            model.Spouses ??= new List<FamilySpouse>();
            NormalizePersonForUpdate(model);

            await using var transaction = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                var victim = await _context.Victims
                    .Include(v => v.Spouses)
                    .FirstOrDefaultAsync(v => v.VictimId == model.VictimId);

                if (victim == null)
                {
                    return false;
                }

                await EnsureSubtypeMatchesStatusAsync(victim);

                // تحديث البيانات الأساسية
                victim.FullName = model.FullName;
                victim.BirthDate = model.BirthDate;
                victim.Gender = model.Gender;
                victim.ProviderType = model.ProviderType;
                victim.SelectedBank = model.SelectedBank;
                victim.SelectedWallet = model.SelectedWallet;
                victim.FinancialAccountNumber = model.FinancialAccountNumber;
                victim.Address = model.Address;
                victim.IsDisplaced = model.IsDisplaced;
                victim.DisplaceLocation = model.DisplaceLocation;
                victim.MaritalStatus = model.MaritalStatus;
                victim.HasLivingChildren = model.HasLivingChildren;
                victim.LivingChildrenCount = model.LivingChildrenCount;
                victim.HasChildrenUnder15 = model.HasChildrenUnder15;
                victim.ChildrenUnder15Count = model.ChildrenUnder15Count;
                victim.PhoneNumber = model.PhoneNumber;
                victim.PhoneNumber2 = model.PhoneNumber2;



                // تحديث الأزواج
                // حذف الأزواج الذين لم يعودوا موجودين
                var spousesToDelete = victim.Spouses
                    ?.Where(s => !model.Spouses.Any(ms => ms.Id == s.Id && ms.Id != 0)).ToList();
                if (spousesToDelete?.Any() == true)
                    _context.Spouses.RemoveRange(spousesToDelete);
                //لو الزوجة رقم 2  
                //todo:تاكد من قصة الزوجات 2 وغيرها
                foreach (var spouse in model.Spouses ?? new())
                {
                    if (spouse.Id == 0)
                    {
                        // إضافة زوج جديد
                        _context.Spouses.Add(new FamilySpouse
                        {
                            VictimId = victim.VictimId,
                            SpouseName = spouse.SpouseName,
                            SpouseNationalId = spouse.SpouseNationalId,
                            MarriageContractDate = spouse.MarriageContractDate
                        });
                    }
                    else
                    {

                        // تحديث زوج موجود
                        var existingSpouse = victim.Spouses?.FirstOrDefault(s => s.Id == spouse.Id);
                        if (existingSpouse != null)
                        {
                            existingSpouse.SpouseName = spouse.SpouseName;
                            existingSpouse.SpouseNationalId = spouse.SpouseNationalId;
                            existingSpouse.MarriageContractDate = spouse.MarriageContractDate;
                        }
                    }
                }


                var oldStatus = victim.Status;
                var typeChanged = model.Status != oldStatus;
                if (typeChanged)
                {
                    await RemoveSubtypeRecordAsync(victim.VictimId, oldStatus);

                    victim.Status = model.Status;
                    await CreateSubtypeRecordAsync(victim.VictimId, model);
                }
                else
                {
                    // تحديث البيانات الخاصة بالنوع
                    await UpdateSubtypeRecordAsync(victim.VictimId, model);
                }
                
                await _context.SaveChangesAsync();
                if (typeChanged)
                {
                    DetachTrackedVictimAndSpouses(model.VictimId);
                }

                if (transaction is not null)
                {
                    await transaction.CommitAsync();
                }

                return true;
            }
            catch (Exception operationException)
            {
                try
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }
                }
                catch (Exception rollbackException)
                {
                    DetachTrackedVictimAndSpouses(model.VictimId);
                    throw new AggregateException(
                        "Updating the victim failed, and rolling back the transaction also failed.",
                        operationException,
                        rollbackException);
                }

                DetachTrackedVictimAndSpouses(model.VictimId);

                throw;
            }

        }

        private async Task EnsureSubtypeMatchesStatusAsync(Victim victim)
        {
            var hasMartyr = await _context.Martyrs.AnyAsync(item => item.VictimId == victim.VictimId);
            var hasMissing = await _context.Missings.AnyAsync(item => item.VictimId == victim.VictimId);
            var hasPrisoner = await _context.Prisoners.AnyAsync(item => item.VictimId == victim.VictimId);

            var subtypeMatchesStatus = victim.Status switch
            {
                VictimStatus.Martyr => victim is Martyr && hasMartyr && !hasMissing && !hasPrisoner,
                VictimStatus.Missing => victim is MissingVictim && hasMissing && !hasMartyr && !hasPrisoner,
                VictimStatus.Prisoner => victim is Prisoner && hasPrisoner && !hasMartyr && !hasMissing,
                _ => false
            };

            if (!subtypeMatchesStatus)
            {
                throw new InvalidOperationException(
                    $"Victim Status does not match the actual TPT subtype for victim {victim.VictimId}.");
            }
        }

        private void DetachTrackedVictimAndSpouses(int? victimId)
        {

            if (victimId is not int id)
            {
                return;
            }

            var entries = _context.ChangeTracker.Entries()
                .Where(entry =>
                    entry.Entity is Victim victim && victim.VictimId == id ||
                    entry.Entity is FamilySpouse spouse && spouse.VictimId == id)
                .ToList();

            foreach (var entry in entries)
            {
                entry.State = EntityState.Detached;
            }
        }

        private async Task RemoveSubtypeRecordAsync(int victimId, VictimStatus status)
        {
            // A TPT derived entity shares its key with the base row; deleting it through DbSet also deletes the base entity.
            var affectedRows = status switch
            {
                VictimStatus.Martyr => await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM [Martyrs] WHERE [VictimId] = {victimId}"),
                VictimStatus.Missing => await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM [Missings] WHERE [VictimId] = {victimId}"),
                VictimStatus.Prisoner => await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM [Prisoners] WHERE [VictimId] = {victimId}"),
                _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported victim subtype.")
            };

            if (affectedRows != 1)
            {
                throw new InvalidOperationException(
                    $"Expected to remove one {status} subtype row for victim {victimId}, but removed {affectedRows}.");
            }
        }

        private async Task CreateSubtypeRecordAsync(int victimId, PersonDetailsViewModel model)
        {
            var affectedRows = model.Status switch
            {
                VictimStatus.Martyr => await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO [Martyrs] ([VictimId], [MartyrdomDate], [GuardianName], [GuardianId], [GuardianPhone])
                    VALUES ({victimId}, {model.MartyrdomDate}, {model.GuardianName ?? ""}, {model.GuardianId ?? ""}, {model.GuardianPhone ?? ""})"),
                VictimStatus.Missing => await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO [Missings] ([VictimId], [DisappearanceDate], [LastKnownLocation])
                    VALUES ({victimId}, {model.DisappearanceDate}, {model.LastKnownLocation ?? ""})"),
                VictimStatus.Prisoner => await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO [Prisoners] ([VictimId], [ArrestDate], [CurrentPrisonName], [HealthStatusAfterArrest])
                    VALUES ({victimId}, {model.ArrestDate}, {model.CurrentPrisonName ?? ""}, {model.HealthStatusAfterArrest ?? ""})"),
                _ => throw new ArgumentOutOfRangeException(nameof(model.Status), model.Status, "Unsupported victim subtype.")
            };

            if (affectedRows != 1)
            {
                throw new InvalidOperationException(
                    $"Expected to create one {model.Status} subtype row for victim {victimId}, but created {affectedRows}.");
            }
        }
    
        
        private async Task UpdateSubtypeRecordAsync(int victimId, PersonDetailsViewModel model)
        {
            switch (model.Status)
            {
                case VictimStatus.Martyr:
                    var martyr = await _context.Martyrs
                    .FirstOrDefaultAsync(m => m.VictimId == victimId);
                    if (martyr == null)
                    {
                        await CreateSubtypeRecordAsync(victimId, model);
                        return;
                    }
                    martyr.MartyrdomDate = model.MartyrdomDate;
                    martyr.GuardianName = model.GuardianName;
                    martyr.GuardianId = model.GuardianId;
                    martyr.GuardianPhone = model.GuardianPhone;
                    break;
                case VictimStatus.Missing:
                    var missing = await _context.Missings.FirstOrDefaultAsync(m => m.VictimId == victimId);
                    if (missing == null)
                    {
                        await CreateSubtypeRecordAsync(victimId, model);
                        return;
                    }
                    missing.DisappearanceDate = model.DisappearanceDate;
                    missing.LastKnownLocation = model.LastKnownLocation ?? string.Empty;
                    break;
                case VictimStatus.Prisoner:
                    var prisoner = await _context.Prisoners.FirstOrDefaultAsync(p => p.VictimId == victimId);
                    if (prisoner == null)
                    {
                        await CreateSubtypeRecordAsync(victimId, model);
                        return;
                    }
                    prisoner.ArrestDate = model.ArrestDate;
                    prisoner.CurrentPrisonName = model.CurrentPrisonName ?? string.Empty;
                    prisoner.HealthStatusAfterArrest = model.HealthStatusAfterArrest ?? string.Empty;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(model.Status), model.Status, "Unsupported victim subtype.");
            }
        }

        private static void NormalizePersonForUpdate(PersonDetailsViewModel model)
        {
            ClearInactiveStatusFields(model);

            if (model.ProviderType == FinancialProviderType.Bank)
            {
                model.SelectedWallet = null;
            }
            else if (model.ProviderType == FinancialProviderType.Wallet)
            {
                model.SelectedBank = null;
            }

            if (!model.IsDisplaced)
            {
                model.DisplaceLocation = null;
            }

            if (model.MaritalStatus == SocialStatus.Single
                || model.MaritalStatus == SocialStatus.None
                || model.MaritalStatus == SocialStatus.Widower
                || model.MaritalStatus == SocialStatus.Divorced)
            {
                model.Spouses = new List<FamilySpouse>();
                if (model.MaritalStatus == SocialStatus.Single || model.MaritalStatus == SocialStatus.None)
                {
                    model.HasLivingChildren = false;
                    model.HasChildrenUnder15 = false;
                    model.LivingChildrenCount = null;
                    model.ChildrenUnder15Count = null;
                }
            }

            if (!model.HasLivingChildren)
            {
                model.LivingChildrenCount = null;
                model.HasChildrenUnder15 = false;
                model.ChildrenUnder15Count = null;
            }

            if (!model.HasChildrenUnder15)
            {
                model.ChildrenUnder15Count = null;
            }

            var spouses = model.Spouses ?? new List<FamilySpouse>();

            model.Spouses = spouses
                .Where(s => !string.IsNullOrWhiteSpace(s.SpouseName)
                    || !string.IsNullOrWhiteSpace(s.SpouseNationalId)
                    || s.MarriageContractDate.HasValue)
                .ToList();

        }

        private static void ClearInactiveStatusFields(PersonDetailsViewModel model)
        {
            switch (model.Status)
            {
                case VictimStatus.Martyr:
                    model.ArrestDate = null;
                    model.DisappearanceDate = null;
                    model.HealthStatusAfterArrest = string.Empty;
                    model.CurrentPrisonName = string.Empty;
                    model.LastKnownLocation = string.Empty;
                    break;
                case VictimStatus.Missing:
                    model.ArrestDate = null;
                    model.MartyrdomDate = null;
                    model.HealthStatusAfterArrest = string.Empty;
                    model.CurrentPrisonName = string.Empty;
                    model.GuardianName = null;
                    model.GuardianId = null;
                    model.GuardianPhone = null;
                    break;
                case VictimStatus.Prisoner:
                    model.DisappearanceDate = null;
                    model.MartyrdomDate = null;
                    model.LastKnownLocation = string.Empty;
                    model.GuardianName = null;
                    model.GuardianId = null;
                    model.GuardianPhone = null;
                    break;
            }
        }




        // ════════════════════════════════════════════════════════════════════════════
        // دوال مساعدة أمنية وتحويل النصوص
        // ════════════════════════════════════════════════════════════════════════════

        private static string FormatAsText(string? value)
{
    if (string.IsNullOrEmpty(value)) return "";
    return EscapeCsv(value);
}

        private AdminEditVictimViewModel MapToEditModel(Victim victim)
        {
            var model = new AdminEditVictimViewModel
            {
                NationalId = victim.NationalId,
                FullName = victim.FullName,
                BirthDate = victim.BirthDate,
                ProviderType = victim.ProviderType,
                SelectedBank = victim.SelectedBank,
                SelectedWallet = victim.SelectedWallet,
                FinancialAccountNumber = victim.FinancialAccountNumber,
                Address = victim.Address,
                IsDisplaced = victim.IsDisplaced,
                DisplaceLocation = victim.DisplaceLocation,
                HasLivingChildren = victim.HasLivingChildren,
                LivingChildrenCount = victim.LivingChildrenCount,
                HasChildrenUnder15 = victim.HasChildrenUnder15,
                ChildrenUnder15Count = victim.ChildrenUnder15Count,
                PhoneNumber = victim.PhoneNumber,
                PhoneNumber2 = victim.PhoneNumber2,
                Gender = victim.Gender,
                MaritalStatus = victim.MaritalStatus,
                Status = victim.Status,
                SpouseCount = victim.Spouses?.Count ?? 0
            };

            switch (victim)
            {
                case Martyr martyr:
                    model.MartyrdomDate = martyr.MartyrdomDate;
                    model.GuardianName = martyr.GuardianName;
                    model.GuardianId = martyr.GuardianId;
                    model.GuardianPhone = martyr.GuardianPhone;
                    break;
                case MissingVictim missing:
                    model.DisappearanceDate = missing.DisappearanceDate;
                    model.LastKnownLocation = missing.LastKnownLocation;
                    break;
                case Prisoner prisoner:
                    model.ArrestDate = prisoner.ArrestDate;
                    model.CurrentPrisonName = prisoner.CurrentPrisonName;
                    model.HealthStatusAfterArrest = prisoner.HealthStatusAfterArrest;
                    break;
            }

            return model;
        }

        private static bool HasExpectedType(Victim victim, VictimStatus expectedStatus) =>
            victim.Status == expectedStatus
            && expectedStatus switch
            {
                VictimStatus.Martyr => victim is Martyr,
                VictimStatus.Missing => victim is MissingVictim,
                VictimStatus.Prisoner => victim is Prisoner,
                _ => false
            };

        private string ProtectVersion(Victim victim, VictimStatus expectedStatus)
        {
            var payload = new EditVersionToken(
                victim.VictimId,
                expectedStatus,
                GetFingerprint(victim));
            return _editProtector.Protect(JsonSerializer.Serialize(payload));
        }

        private AdminEditOutcome CheckVersion(
            string? protectedToken,
            Victim victim,
            int victimId,
            VictimStatus expectedStatus)
        {
            EditVersionToken? token;
            try
            {
                token = JsonSerializer.Deserialize<EditVersionToken>(
                    _editProtector.Unprotect(protectedToken ?? string.Empty));
            }
            catch (CryptographicException)
            {
                return AdminEditOutcome.InvalidConcurrencyToken;
            }
            catch (JsonException)
            {
                return AdminEditOutcome.InvalidConcurrencyToken;
            }

            if (token is null || token.VictimId != victimId || token.Type != expectedStatus)
            {
                return AdminEditOutcome.InvalidConcurrencyToken;
            }

            var currentFingerprint = Encoding.UTF8.GetBytes(GetFingerprint(victim));
            var submittedFingerprint = Encoding.UTF8.GetBytes(token.Fingerprint);
            return CryptographicOperations.FixedTimeEquals(currentFingerprint, submittedFingerprint)
                ? AdminEditOutcome.Success
                : AdminEditOutcome.ConcurrencyConflict;
        }

        private static string GetFingerprint(Victim victim)
        {
            var snapshot = new EditSnapshot(
                victim.VictimId,
                victim.GetType().Name,
                victim.Status,
                victim.NationalId,
                victim.FullName,
                victim.BirthDate,
                victim.Gender,
                victim.ProviderType,
                victim.SelectedBank,
                victim.SelectedWallet,
                victim.FinancialAccountNumber,
                victim.Address,
                victim.IsDisplaced,
                victim.DisplaceLocation,
                victim.MaritalStatus,
                victim.HasLivingChildren,
                victim.LivingChildrenCount,
                victim.HasChildrenUnder15,
                victim.ChildrenUnder15Count,
                victim.PhoneNumber,
                victim.PhoneNumber2,
                victim.RecordedAt,
                victim.Spouses?
                    .OrderBy(spouse => spouse.Id)
                    .Select(spouse => new SpouseSnapshot(
                        spouse.Id,
                        spouse.SpouseNationalId,
                        spouse.SpouseName,
                        spouse.MarriageContractDate))
                    .ToArray() ?? [],
                victim is Martyr martyr
                    ? new MartyrSnapshot(martyr.VictimId, martyr.MartyrdomDate, martyr.GuardianName, martyr.GuardianId, martyr.GuardianPhone)
                    : null,
                victim is MissingVictim missing
                    ? new MissingSnapshot(missing.VictimId, missing.DisappearanceDate, missing.LastKnownLocation)
                    : null,
                victim is Prisoner prisoner
                    ? new PrisonerSnapshot(prisoner.VictimId, prisoner.ArrestDate, prisoner.CurrentPrisonName, prisoner.HealthStatusAfterArrest)
                    : null);

            return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot)));
        }

        private static List<ValidationResult> ValidateEditModel(
            AdminEditVictimViewModel model,
            Victim victim,
            VictimStatus expectedStatus)
        {
            var errors = new List<ValidationResult>();
            Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true);

            errors.AddRange(RegistrationFormValidation.Validate(
                model.IsDisplaced,
                model.DisplaceLocation,
                model.HasLivingChildren,
                model.LivingChildrenCount,
                model.HasChildrenUnder15,
                model.ChildrenUnder15Count,
                model.ProviderType,
                model.SelectedBank,
                model.SelectedWallet,
                victim.Gender,
                victim.MaritalStatus,
                (victim.Spouses ?? []).Select(spouse =>
                    ((string?)spouse.SpouseName, (string?)spouse.SpouseNationalId, spouse.MarriageContractDate))));

            switch (expectedStatus)
            {
                case VictimStatus.Martyr:
                    if (model.MartyrdomDate is null)
                    {
                        errors.Add(new ValidationResult("تاريخ الاستشهاد مطلوب.", [nameof(model.MartyrdomDate)]));
                    }

                    if (model.HasChildrenUnder15)
                    {
                        if (string.IsNullOrWhiteSpace(model.GuardianName))
                        {
                            errors.Add(new ValidationResult("اسم الوصي مطلوب عند وجود أبناء دون 15 سنة.", [nameof(model.GuardianName)]));
                        }

                        if (string.IsNullOrWhiteSpace(model.GuardianId))
                        {
                            errors.Add(new ValidationResult("رقم هوية الوصي غير صحيح.", [nameof(model.GuardianId)]));
                        }

                        if (string.IsNullOrWhiteSpace(model.GuardianPhone))
                        {
                            errors.Add(new ValidationResult("رقم جوال الوصي غير صحيح.", [nameof(model.GuardianPhone)]));
                        }
                    }
                    break;
                case VictimStatus.Missing:
                    if (model.DisappearanceDate is null)
                    {
                        errors.Add(new ValidationResult("تاريخ الاختفاء مطلوب.", [nameof(model.DisappearanceDate)]));
                    }

                    if (string.IsNullOrWhiteSpace(model.LastKnownLocation))
                    {
                        errors.Add(new ValidationResult("مكان الفقد مطلوب.", [nameof(model.LastKnownLocation)]));
                    }

                    if (model.DisappearanceDate > DateTime.Now)
                    {
                        errors.Add(new ValidationResult("تاريخ الفقد لا يمكن أن يكون في المستقبل.", [nameof(model.DisappearanceDate)]));
                    }
                    break;
                case VictimStatus.Prisoner:
                    if (model.ArrestDate is null)
                    {
                        errors.Add(new ValidationResult("تاريخ الاعتقال مطلوب.", [nameof(model.ArrestDate)]));
                    }

                    if (string.IsNullOrWhiteSpace(model.HealthStatusAfterArrest))
                    {
                        errors.Add(new ValidationResult("يرجى وصف الحالة الصحية بعد الأسر.", [nameof(model.HealthStatusAfterArrest)]));
                    }

                    if (model.ArrestDate > DateTime.Now)
                    {
                        errors.Add(new ValidationResult("تاريخ الاعتقال لا يمكن أن يكون في المستقبل.", [nameof(model.ArrestDate)]));
                    }
                    break;
            }

            return errors;
        }

        private sealed record EditVersionToken(int VictimId, VictimStatus Type, string Fingerprint);

        private sealed record SpouseSnapshot(int Id, string NationalId, string Name, DateTime? MarriageDate);

        private sealed record MartyrSnapshot(
            int Id,
            DateTime? MartyrdomDate,
            string? GuardianName,
            string? GuardianId,
            string? GuardianPhone);

        private sealed record MissingSnapshot(int Id, DateTime? DisappearanceDate, string? LastKnownLocation);

        private sealed record PrisonerSnapshot(
            int Id,
            DateTime? ArrestDate,
            string CurrentPrisonName,
            string HealthStatusAfterArrest);

        private sealed record EditSnapshot(
            int VictimId,
            string RuntimeType,
            VictimStatus Status,
            string NationalId,
            string FullName,
            DateTime? BirthDate,
            GenderType Gender,
            FinancialProviderType ProviderType,
            BankName? SelectedBank,
            WalletProvider? SelectedWallet,
            string FinancialAccountNumber,
            AddressArea Address,
            bool IsDisplaced,
            string? DisplaceLocation,
            SocialStatus MaritalStatus,
            bool HasLivingChildren,
            int? LivingChildrenCount,
            bool HasChildrenUnder15,
            int? ChildrenUnder15Count,
            string PhoneNumber,
            string? PhoneNumber2,
            DateTime RecordedAt,
            SpouseSnapshot[] Spouses,
            MartyrSnapshot? Martyr,
            MissingSnapshot? Missing,
            PrisonerSnapshot? Prisoner);

private static string EscapeCsv(string? value)
{
    if (string.IsNullOrEmpty(value)) return "";
    var safeValue = value;
    var firstMeaningfulCharacter = value.TrimStart('\t', '\r', '\n', '\uFEFF', ' ');
    var neutralizedFormula = firstMeaningfulCharacter.Length > 0
        && firstMeaningfulCharacter[0] is '=' or '+' or '-' or '@';
    if (neutralizedFormula)
    {
        safeValue = "'" + value;
    }

    if (neutralizedFormula
        || safeValue.Contains(",")
        || safeValue.Contains("\"")
        || safeValue.Contains("\r")
        || safeValue.Contains("\n"))
    {
        return $"\"{safeValue.Replace("\"", "\"\"")}\"";
    }

    return safeValue;
}

private static VictimStatus? ParseVictimStatus(string? typeFilter)
{
    if (string.IsNullOrWhiteSpace(typeFilter)) return null;
    if (Enum.TryParse<VictimStatus>(typeFilter, ignoreCase: true, out var status)) return status;
    return null;
}

private static string GetStatusAr(VictimStatus s) => s switch
{
    VictimStatus.Martyr => "شهيد",
    VictimStatus.Missing => "مفقود",
    VictimStatus.Prisoner => "أسير",
    _ => "-"
};

private static string GetAddressAr(AddressArea a) => a switch
{
    AddressArea.CenterCity => "البلد",
    AddressArea.WesternSatar => "السطر الغربي",
    AddressArea.EasternSatar => "السطر الشرقي",
    AddressArea.AlKarara => "القرارة",
    AddressArea.MaanAndFukhari => "معن والفخاري",
    AddressArea.AlSharqiya => "الشرقية",
    AddressArea.HayAlAmal => "حي الأمل",
    AddressArea.AlAmalCamp => "المعسكر",
    AddressArea.AlMawasi => "المواصي",
    _ => "-"
};

private static string GetMaritalAr(SocialStatus s) => s switch
{
    SocialStatus.Single => "أعزب/ة",
    SocialStatus.Married => "متزوج/ة",
    SocialStatus.Polygamous => "متعدد",
    SocialStatus.Widower => "أرمل/ة",
    SocialStatus.Divorced => "مطلق/ة",
    _ => "-"
};

private static string GetGenderAr(GenderType g) => g switch
{
    GenderType.Male => "ذكر",
    GenderType.Female => "أنثى",
    _ => "-"
};

private static string GetProviderAr(FinancialProviderType p) => p switch
{
    FinancialProviderType.Bank => "بنك",
    FinancialProviderType.Wallet => "محفظة إلكترونية",
    _ => "-"
};

private static string GetBankAr(BankName? b) => b switch
{
    BankName.BankOfPalestine => "بنك فلسطين",
    BankName.IslamicBank => "البنك الإسلامي الفلسطيني",
    BankName.IslamicArabBank => "البنك الإسلامي العربي",
    BankName.QudsBank => "بنك القدس",
    BankName.ArabBank => "البنك العربي",
    BankName.CairoAmmanBank => "بنك القاهرة عمان",
    BankName.PalestineInvestmentBank => "بنك الاستثمار الفلسطيني",
    BankName.HousingBank => "بنك الإسكان للتجارة والتمويل",
    _ => "-"
};

private static string GetWalletAr(WalletProvider? w) => w switch
{
    WalletProvider.JawwalPay => "جوال بي",
    WalletProvider.PalPay => "بال بي",
    WalletProvider.maalchat => "مالتشات",

    _ => "-"
};

     
    }

  
    }
