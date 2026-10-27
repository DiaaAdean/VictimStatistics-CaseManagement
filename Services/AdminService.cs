using DocumentFormat.OpenXml.Drawing.Diagrams;
using DocumentFormat.OpenXml.InkML;
using DocumentFormat.OpenXml.Math;
using DocumentFormat.OpenXml.Spreadsheet;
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

namespace VictimStatistics.Services
{
    public class AdminService : IAdminService
    {
        private readonly ApplicationDbContext _context;

        public AdminService(ApplicationDbContext context)
        {
            _context = context;
        }
        // --- الميثود العامة لتوليد القوائم (الخطوة الأساسية) ---
        public static SelectList GetEnumSelectList<TEnum>(object selectedValue = null) where TEnum : struct
        {
            var values = Enum.GetValues(typeof(TEnum)).Cast<TEnum>()
                .Select(e => new {
                    Id = Convert.ToInt32(e),
                    Name = e.GetType().GetMember(e.ToString()).First()
                            .GetCustomAttribute<DisplayAttribute>()?.GetName() ?? e.ToString()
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



        public async Task<PersonDetailsViewModel> GetCaseDetailsAsync(int id)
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
                            model.LastKnownLocation = missing.LastKnownLocation;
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
            try
            {
                model.Spouses ??= new List<FamilySpouse>();
                NormalizePersonForUpdate(model);

                var victim = await _context.Victims
                    .Include(v => v.Spouses)
                    .FirstOrDefaultAsync(v => v.VictimId == model.VictimId);

                if (victim == null)
                {
                    return false;
                }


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
                if (model.Status != oldStatus)
                {
                    await RemoveSubtypeRecordAsync(victim.VictimId, oldStatus);

                    victim.Status = model.Status;
                    await CreateSubtypeRecordAsync(model);

                }
                else
                {
                    // تحديث البيانات الخاصة بالنوع
                    await UpdateSubtypeRecordAsync(victim.VictimId, model);
                }
                //return await _context.SaveChangesAsync() > 0;
                return await _context.SaveChangesAsync()>=0;




            }


            catch (Exception ex)
            {
                var inner = ex.InnerException;
                while (inner != null)
                {
                    Console.WriteLine($"Inner Exception: {inner.Message}");
                    // الـ SqlException تحتوي على حقل اسمه Errors
                    if (inner is Microsoft.Data.SqlClient.SqlException sqlEx)
                    {
                        foreach (var error in sqlEx.Errors)
                        {
                            Console.WriteLine($"SQL Error: {error.ToString()}  -----------------------------");
                        }
                    }
                    inner = inner.InnerException;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private async Task RemoveSubtypeRecordAsync(int victimId, VictimStatus status)
        {
            try
            {
                switch (status)
                {
                    case VictimStatus.Martyr:
                        var martyr = await _context.Martyrs.FirstOrDefaultAsync(m => m.VictimId == victimId);
                        if (martyr != null) _context.Martyrs.Remove(martyr);
                        break;
                    case VictimStatus.Missing:
                        var missing = await _context.Missings.FirstOrDefaultAsync(m => m.VictimId == victimId);
                        if (missing != null) _context.Missings.Remove(missing);
                        break;
                    case VictimStatus.Prisoner:
                        var prisoner = await _context.Prisoners.FirstOrDefaultAsync(p => p.VictimId == victimId);
                        if (prisoner != null) _context.Prisoners.Remove(prisoner);
                        break;
                }
            }catch(Exception ex)
            {
                Console.WriteLine(ex);
            }

        }

        private async Task CreateSubtypeRecordAsync(PersonDetailsViewModel model)
        {
            //    try
            //    {
            //        var victimId = model.VictimId!.Value;
            //        switch (model.Status)
            //        {
            //            case VictimStatus.Martyr:
            //                _context.Martyrs.Add(new Martyr
            //                {
            //                    //0001
            //                    VictimId = victimId,
            //                    MartyrdomDate = model.MartyrdomDate,
            //                    GuardianName = model.GuardianName,
            //                    GuardianId = model.GuardianId,
            //                    GuardianPhone = model.GuardianPhone
            //                });
            //                break;
            //            case VictimStatus.Missing:
            //                var missing = new Models.Missing
            //                {
            //                    VictimId = victimId,
            //                    DisappearanceDate = model.DisappearanceDate,
            //                    LastKnownLocation = model.LastKnownLocation ?? string.Empty

            //                };
            //                _context.Missings.Add(missing);


            //                break;
            //            case VictimStatus.Prisoner:
            //                _context.Prisoners.Add(new Prisoner
            //                {
            //                    VictimId = victimId,
            //                    ArrestDate = model.ArrestDate,
            //                    CurrentPrisonName = model.CurrentPrisonName ?? string.Empty,
            //                    HealthStatusAfterArrest = model.HealthStatusAfterArrest ?? string.Empty
            //                });
            //                break;
            //        }
            //        await Task.CompletedTask;
            //    }catch(Exception ex)
            //    {
            //        Console.WriteLine(ex);
            //    }


            try {

                var victimId = model.VictimId!.Value;

                switch (model.Status)
                {
                    case VictimStatus.Martyr:
                        await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO Martyrs (VictimId, MartyrdomDate, GuardianName, GuardianId, GuardianPhone) 
                    VALUES ({victimId}, {model.MartyrdomDate}, {model.GuardianName ?? ""}, {model.GuardianId ?? ""}, {model.GuardianPhone ?? ""})");
                        break;

                    case VictimStatus.Missing:
                        await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO Missings (VictimId, DisappearanceDate, LastKnownLocation) 
                    VALUES ({victimId}, {model.DisappearanceDate}, {model.LastKnownLocation ?? ""})");
                        break;

                    case VictimStatus.Prisoner:
                        await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO Prisoners (VictimId, ArrestDate, CurrentPrisonName, HealthStatusAfterArrest) 
                    VALUES ({victimId}, {model.ArrestDate}, {model.CurrentPrisonName ?? ""}, {model.HealthStatusAfterArrest ?? ""})");
                        break;} }



            catch (Exception ex)
            {
                Console.WriteLine(ex); } }
    
        
        private async Task UpdateSubtypeRecordAsync(int victimId, PersonDetailsViewModel model)
        {
            switch (model.Status)
            {
                case VictimStatus.Martyr:
                    var martyr = await _context.Martyrs
                    .FirstOrDefaultAsync(m => m.VictimId == victimId);
                    if (martyr == null)
                    {
                        await CreateSubtypeRecordAsync(model);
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
                        await CreateSubtypeRecordAsync(model);
                        return;
                    }
                    missing.DisappearanceDate = model.DisappearanceDate;
                    missing.LastKnownLocation = model.LastKnownLocation ?? string.Empty;
                    break;
                case VictimStatus.Prisoner:
                    var prisoner = await _context.Prisoners.FirstOrDefaultAsync(p => p.VictimId == victimId);
                    if (prisoner == null)
                    {
                        await CreateSubtypeRecordAsync(model);
                        return;
                    }
                    prisoner.ArrestDate = model.ArrestDate;
                    prisoner.CurrentPrisonName = model.CurrentPrisonName ?? string.Empty;
                    prisoner.HealthStatusAfterArrest = model.HealthStatusAfterArrest ?? string.Empty;
                    break;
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
    // تحمي الأرقام (مثل رقم الهوية أو الجوال) من أن تتشوه في Excel 
    return $"=\"{value}\"";
}

private static string EscapeCsv(string? value)
{
    if (string.IsNullOrEmpty(value)) return "";
    if (value.Contains(",") || value.Contains("\"") || value.Contains("\n"))
        return $"\"{value.Replace("\"", "\"\"")}\"";
    return value;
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
