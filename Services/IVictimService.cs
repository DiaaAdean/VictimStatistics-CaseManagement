using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public interface IVictimService
    {// هذه هي الشروط: أي سيرفس ستنفذ هذا العقد يجب أن تحتوي على دالة فحص الهوية
        bool CheckIdentityInCivilRegistry(string nationalId);
        bool IsAlreadyRegistered(string nationalId);
        bool SaveMartyrData(MartyrViewModel model);
    }
}
