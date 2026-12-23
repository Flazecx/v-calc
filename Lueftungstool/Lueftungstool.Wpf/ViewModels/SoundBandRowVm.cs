using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Utilities;

namespace Lueftungstool.Wpf.ViewModels;

public sealed class SoundBandRowVm : ObservableObject
{
    private readonly DeviceViewModel _dev;
    public int Hz { get; }

    public SoundBandRowVm(DeviceViewModel dev, int hz)
    {
        _dev = dev;
        Hz = hz;
    }

    public string? Lw
    {
        get => _dev.Params.TryGetValue($"lw_{Hz}", out var v) ? v : null;
        set
        {
            _dev.Params[$"lw_{Hz}"] = SoundValueSanitizer.SanitizeBandString(value, isInsertionLoss: false);
            _dev.NotifyParamsChanged(); // muss RecalcSound triggern
            OnPropertyChanged();
        }
    }

    public string? IL
    {
        get => _dev.Params.TryGetValue($"il_{Hz}", out var v) ? v : null;
        set
        {
            _dev.Params[$"il_{Hz}"] = SoundValueSanitizer.SanitizeBandString(value, isInsertionLoss: true);
            _dev.NotifyParamsChanged();
            OnPropertyChanged();
        }
    }
}
