using System.Text;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public class AdminService : IAdminService
    {
        private readonly ApplicationDbContext _context;

        public AdminService(ApplicationDbContext context)
        {
            _context = context;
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
                var line = $"{v.NationalId},{EscapeCsv(v.FullName)},{gender}," +
                           $"{GetStatusAr(v.Status)},{GetAddressAr(v.Address)}," +
                           $"{GetMaritalAr(v.MaritalStatus)},{v.PhoneNumber}," +
                           $"{v.RecordedAt:yyyy/MM/dd}";
                sb.AppendLine(line);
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

        private static string EscapeCsv(string val)
            => val.Contains(',') ? $"\"{val}\"" : val;
    }
}
