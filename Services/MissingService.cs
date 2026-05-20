using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public class MissingService : IMissingService
    {
        private readonly ApplicationDbContext _context;
        public MissingService(ApplicationDbContext context)
        {
            _context = context;
        }

        public bool SaveMissingData(MissingViewModel model) {
            try
            {
            
                var missing = new Missing
                {
                    FullName = model.FullName,
                    NationalId = model.NationalId,
                    BirthDate = model.BirthDate,
                    DisappearanceDate = model.DisappearanceDate,
                    Gender = model.Gender,
              
                    ProviderType = model.ProviderType,
                    SelectedBank = model.SelectedBank,
                    SelectedWallet = model.SelectedWallet,
                    FinancialAccountNumber = model.FinancialAccountNumber,
                    Address = model.Address,
                    IsDisplaced = model.IsDisplaced,
                    DisplaceLocation = model.DisplaceLocation,
                    PhoneNumber = model.PhoneNumber,
                    PhoneNumber2 = model.PhoneNumber2,
                    LastKnownLocation = model.LastKnownLocation,
                    MaritalStatus = model.MaritalStatus,
                    HasLivingChildren = model.HasLivingChildren,
                    LivingChildrenCount = model.LivingChildrenCount,
                    HasChildrenUnder15=model.HasChildrenUnder15,
                    ChildrenUnder15Count=model.ChildrenUnder15Count
                        




    };


                // الربط مع جدول FamilySpouses
                if (model.Spouses != null && model.Spouses.Count > 0)
                {
                    missing.Spouses = model.Spouses.Select(s => new FamilySpouse
                    {
                        SpouseName = s.Name, // لاحظ التغيير لاسم الحقل في الموديل
                        SpouseNationalId = s.NationalId, // لاحظ التغيير لاسم الحقل في الموديل
                        MarriageContractDate = s.MarriageDate // لاحظ التغيير لاسم الحقل في الموديل
                    }).ToList();
                }

                _context.Missings.Add(missing);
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

