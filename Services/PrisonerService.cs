using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public class PrisonerService : IPrisonerService
    {
        private readonly ApplicationDbContext _context;
        public PrisonerService(ApplicationDbContext context)
        {
            _context = context;
        }

        public bool SavePrisonerData(PrisonerViewModel model)
        {
            try
            {
                
                var prisoner = new Prisoner
                {
                    NationalId = model.NationalId,

                    FullName = model.FullName,
                    BirthDate = model.BirthDate,
                    Gender = model.Gender,
                    // --- القسم المالي ---

                    ProviderType = model.ProviderType,
                    SelectedBank = model.SelectedBank,
                    SelectedWallet = model.SelectedWallet,
                    FinancialAccountNumber = model.FinancialAccountNumber,
                    // --- السكن والنزوح ---
                    Address = model.Address,
                    IsDisplaced = model.IsDisplaced,
                    DisplaceLocation = model.DisplaceLocation,
                    MaritalStatus = model.MaritalStatus,
                    HasLivingChildren = model.HasLivingChildren,
                    LivingChildrenCount = model.LivingChildrenCount,
                    HasChildrenUnder15 = model.HasChildrenUnder15,
                    ChildrenUnder15Count = model.ChildrenUnder15Count,
                    // --- بيانات التواصل والنظام ---
                    PhoneNumber = model.PhoneNumber,
                    PhoneNumber2 = model.PhoneNumber2,
                    ArrestDate = model.ArrestDate,  // يمكنك تعديل هذا حسب الحاجة
                    CurrentPrisonName = model.CurrentPrisonName,  // يمكنك تعديل هذا حسب الحاجة
                    HealthStatusAfterArrest = model.HealthStatusAfterArrest
                };

                // الربط مع جدول FamilySpouses
                if (model.Spouses != null && model.Spouses.Count > 0)
                {
                    prisoner.Spouses = model.Spouses.Select(s => new FamilySpouse
                    {
                        SpouseName = s.Name, // لاحظ التغيير لاسم الحقل في الموديل
                        SpouseNationalId = s.NationalId, // لاحظ التغيير لاسم الحقل في الموديل
                        MarriageContractDate = s.MarriageDate // لاحظ التغيير لاسم الحقل في الموديل
                    }).ToList();
                }

                _context.Prisoners.Add(prisoner);
                return _context.SaveChanges() > 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                // يمكنك طباعة ex.InnerException لرؤية الخطأ بدقة
                return false;
            }
        }

        public bool SavePrisonerData(MissingViewModel model)
        {
            throw new NotImplementedException();
        }
    }
}


