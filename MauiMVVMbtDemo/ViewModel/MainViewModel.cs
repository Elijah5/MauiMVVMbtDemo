using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plugin.BLE;
using Plugin.BLE.Abstractions.Contracts;
namespace MauiMVVMbtDemo.ViewModel;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    string bleStatus = "Not connected";
    int clickCount;
    [RelayCommand]
    void Test()
    {
        clickCount++;
        BleStatus = $"Test button pressed {clickCount} times";
    }

    // ---------- [BLUETOOTH] ----------
    readonly IBluetoothLE bluetoothLE = CrossBluetoothLE.Current;
    public MainViewModel()
    {
        BleStatus = $"Bluetooth: {bluetoothLE.State}";
        bluetoothLE.StateChanged += (s, e) =>
        MainThread.BeginInvokeOnMainThread(() => BleStatus = $"Bluetooth: {e.NewState}");
    }


}