using System;
using System.Linq;
using System.Collections.Generic;
using VictimStatistics.Models;
using VictimStatistics.Data;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public class VictimService : IVictimService
    {
        private readonly ApplicationDbContext _context;

        public VictimService(ApplicationDbContext context)
        {
            _context = context;
        }

        // فحص السجل المدني: نجعله يرجع true دائماً مؤقتاً إذا كان الطول 9
        public bool CheckIdentityInCivilRegistry(string nationalId)
        {
            return !string.IsNullOrEmpty(nationalId) && nationalId.Length == 9;
        }

        // فحص منع التكرار: البحث في جدول الضحايا الأساسي
        public bool IsAlreadyRegistered(string nationalId)
        {
            // نفترض أن جدول الضحايا هو الأساسي لجميع الأنواع
            return _context.Victims.Any(v => v.NationalId == nationalId);
        }

        public bool SaveMartyrData(MartyrViewModel model)
        {
            try
            {
                var martyr = new Martyr
                {
                    FullName = model.FullName,   // <-- أضف هذا السطر

                    NationalId = model.NationalId,
                    BirthDate = model.BirthDate,
                    Gender = model.Gender,
                    //Status = model.Status,
                    PhoneNumber = model.PhoneNumber,
                    PhoneNumber2 = model.PhoneNumber2,
                    Address = model.Address,
                    IsDisplaced = model.IsDisplaced,
                    DisplaceLocation = model.DisplaceLocation,
                    ProviderType = model.ProviderType,
                    SelectedBank = model.SelectedBank,
                    SelectedWallet = model.SelectedWallet,
                    FinancialAccountNumber = model.FinancialAccountNumber,
                    MaritalStatus = model.MaritalStatus,
                    HasLivingChildren = model.HasLivingChildren,
                    LivingChildrenCount = model.LivingChildrenCount,
                    HasChildrenUnder15 = model.HasChildrenUnder15,
                    ChildrenUnder15Count = model.ChildrenUnder15Count,



                    // بيانات الشهيد الخاصة
                    MartyrdomDate = model.MartyrdomDate,
                    GuardianName = model.GuardianName,
                    GuardianId = model.GuardianId,
                    GuardianPhone = model.GuardianPhone
                };

                // الربط مع جدول FamilySpouses
                if (model.Spouses != null && model.Spouses.Count > 0)
                {
                    martyr.Spouses = model.Spouses.Select(s => new FamilySpouse
                    {
                        SpouseName = s.Name, // لاحظ التغيير لاسم الحقل في الموديل
                        SpouseNationalId = s.NationalId, // لاحظ التغيير لاسم الحقل في الموديل
                        MarriageContractDate = s.MarriageDate // لاحظ التغيير لاسم الحقل في الموديل
                    }).ToList();
                }

                _context.Martyrs.Add(martyr);
                return _context.SaveChanges() > 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                // يمكنك طباعة ex.InnerException لرؤية الخطأ بدقة
                return false;
            }
        }
    }
}