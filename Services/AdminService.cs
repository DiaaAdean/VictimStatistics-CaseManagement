using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.ViewModels;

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

        // ════════════════════════════════════════════════
        //  لوحة القيادة
        // ════════════════════════════════════════════════
        public AdminDashboardViewModel GetDashboardStats()
        {
            var today = DateTime.Today;
            var since24 = DateTime.Now.AddHours(-24);

            // جلب جميع الضحايا مرة واحدة لتجنب تعدد الرحلات للقاعدة
//todo: تاكد من الية العمل
            var victims = _context.Victims.ToList();

            var vm = new AdminDashboardViewModel
            {
                TotalRegistered = victims.Count,
                TotalMartyrs = victims.Count(v => v.Status == VictimStatus.Martyr),
                TotalMissing = victims.Count(v => v.Status == VictimStatus.Missing),
                TotalPrisoners = victims.Count(v => v.Status == VictimStatus.Prisoner),
                Last24HoursCount = victims.Count(v => v.RecordedAt >= since24),
                MaleCount = victims.Count(v => v.Gender == GenderType.Male),
                FemaleCount = victims.Count(v => v.Gender == GenderType.Female),
            };

            // ── الفئات العمرية ────────────────────────────
            foreach (var v in victims.Where(v => v.BirthDate.HasValue))
            {
                var age = today.Year - v.BirthDate!.Value.Year;
                if (v.BirthDate.Value.Date > today.AddYears(-age)) age--;

                if (age < 18) vm.AgeUnder18++;
                else if (age <= 60) vm.Age18To60++;
                else vm.AgeOver60++;
            }

            // ── آخر 7 أيام ───────────────────────────────
            for (int i = 6; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                vm.Last7DaysLabels.Add(date.ToString("dd/MM"));
                vm.Last7DaysData.Add(victims.Count(v => v.RecordedAt.Date == date));
            }

            return vm;
        }

        // ════════════════════════════════════════════════
        //  إدارة الحالات – صفحات + فلاتر
        // ════════════════════════════════════════════════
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
                case Missing missing:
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

        // ════════════════════════════════════════════════
        //  الحذف
        // ════════════════════════════════════════════════
        public bool DeleteCase(string nationalId)
        {
            try
            {
                var victim = _context.Victims.FirstOrDefault(v => v.NationalId == nationalId);
                if (victim == null) return false;

                // حذف الأزواج المرتبطين يدوياً (احتياطاً إذا لم يُعَد Cascade Delete)
                var spouses = _context.Spouses
                    .Where(s => s.VictimId == victim.VictimId)
                    .ToList();
                if (spouses.Any()) _context.Spouses.RemoveRange(spouses);

                _context.Victims.Remove(victim);
                return _context.SaveChanges() > 0;
            }
            catch
            {
                return false;
            }
        }

        // ════════════════════════════════════════════════
        //  التصدير CSV – مع BOM لدعم Arabic في Excel
        // ════════════════════════════════════════════════
        public byte[] ExportToCsv(string? typeFilter = null)
        {
            var query = _context.Victims.AsQueryable();

            if (!string.IsNullOrWhiteSpace(typeFilter)
                && Enum.TryParse<VictimStatus>(typeFilter, out var st))
                query = query.Where(v => v.Status == st);

            var victims = query.OrderByDescending(v => v.RecordedAt).ToList();

            var sb = new StringBuilder();
            sb.AppendLine("رقم الهوية,الاسم الرباعي,الجنس,نوع الحالة,منطقة السكن,الحالة الاجتماعية,رقم الهاتف,تاريخ التسجيل");

            foreach (var v in victims)
            {
                var gender = v.Gender == GenderType.Male ? "ذكر" : "أنثى";
                var fields = new[]
                {
                    v.NationalId,
                    v.FullName,
                    gender,
                    GetStatusAr(v.Status),
                    GetAddressAr(v.Address),
                    GetMaritalAr(v.MaritalStatus),
                    v.PhoneNumber,
                    v.RecordedAt.ToString("yyyy/MM/dd")
                };
                sb.AppendLine(string.Join(",", fields.Select(EscapeCsv)));
            }

            // UTF-8 BOM ضروري لكي يقرأ Excel العربية صح
            return Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
        }

        // ════════════════════════════════════════════════
        //  Helpers – تحويل Enum لعربي
        // ════════════════════════════════════════════════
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

        private static string EscapeCsv(string? value)
        {
            value ??= string.Empty;

            var firstContentIndex = 0;
            while (firstContentIndex < value.Length
                && (char.IsWhiteSpace(value[firstContentIndex])
                    || char.IsControl(value[firstContentIndex])
                    || value[firstContentIndex] == '\uFEFF'))
            {
                firstContentIndex++;
            }

            if (firstContentIndex < value.Length
                && "=+-@".IndexOf(value[firstContentIndex]) >= 0)
            {
                value = "'" + value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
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
                case Missing missing:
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
                VictimStatus.Missing => victim is Missing,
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
                    ? new MartyrSnapshot(martyr.MartyrId, martyr.MartyrdomDate, martyr.GuardianName, martyr.GuardianId, martyr.GuardianPhone)
                    : null,
                victim is Missing missing
                    ? new MissingSnapshot(missing.MissingId, missing.DisappearanceDate, missing.LastKnownLocation)
                    : null,
                victim is Prisoner prisoner
                    ? new PrisonerSnapshot(prisoner.PrisonerId, prisoner.ArrestDate, prisoner.CurrentPrisonName, prisoner.HealthStatusAfterArrest)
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

        private sealed record MissingSnapshot(int Id, DateTime? DisappearanceDate, string LastKnownLocation);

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
    }
}
