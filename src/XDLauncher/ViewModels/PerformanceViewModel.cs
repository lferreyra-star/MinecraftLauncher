using XdLauncher.Core;
using XdLauncher.Services;

namespace XdLauncher.ViewModels;

public sealed class PerformanceViewModel : ObservableObject
{
    private readonly SystemInfoService _system;
    private SystemSummary _summary;

    public PerformanceViewModel(SystemInfoService system)
    {
        _system = system;
        _summary = system.GetSummary();
        RefreshCommand = new RelayCommand(Refresh);
    }

    public RelayCommand RefreshCommand { get; }

    public string CpuName => _summary.CpuName;
    public string GpuName => _summary.GpuName;
    public string WindowsName => _summary.WindowsName;
    public string Architecture => _summary.OsArchitecture;
    public string TotalRamText => _summary.TotalRamText;
    public string AvailableRamText => _summary.AvailableRamText;
    public string RamUsageText => _summary.RamUsageText;
    public double RamUsagePercent => _summary.RamUsagePercent;
    public string LauncherMemoryText => $"{_system.GetLauncherMemoryBytes() / 1024d / 1024d:0.#} MB";
    public string DotNetVersion => _summary.DotNetVersion;

    private void Refresh()
    {
        _summary = _system.GetSummary();
        OnPropertyChanged(nameof(CpuName));
        OnPropertyChanged(nameof(GpuName));
        OnPropertyChanged(nameof(WindowsName));
        OnPropertyChanged(nameof(Architecture));
        OnPropertyChanged(nameof(TotalRamText));
        OnPropertyChanged(nameof(AvailableRamText));
        OnPropertyChanged(nameof(RamUsageText));
        OnPropertyChanged(nameof(RamUsagePercent));
        OnPropertyChanged(nameof(LauncherMemoryText));
        OnPropertyChanged(nameof(DotNetVersion));
    }
}
