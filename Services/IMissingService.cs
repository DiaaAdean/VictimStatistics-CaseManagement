using VictimStatistics.ViewModels;

namespace VictimStatistics.Services
{
    public interface IMissingService
    {
        bool SaveMissingData(MissingViewModel model);

    }
}
