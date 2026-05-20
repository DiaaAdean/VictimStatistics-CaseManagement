using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public interface IPrisonerService
    {
        bool SavePrisonerData(MissingViewModel model);
        bool SavePrisonerData(PrisonerViewModel model);
    }
}
