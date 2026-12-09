using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Graphics;

namespace MauiMVVMbtDemo.Model;

public partial class SolarBoard : ObservableObject
{
    // ---------- [CONSTANTS] Hardware calibration values ----------
    public const double VrefMilliVolts = 1000;
    public const double R7Ohms = 20_000;
    public const double R8Ohms = 10_000;
    public const double ShuntOhms = 0.1;
    public const double Gain = 1.0 + R8Ohms / R7Ohms;
    public const double ZeroA5MilliVolts = 1242;

    // ---------- [CONSTANTS] Battery status thresholds ----------
    const double CurrentDeadzoneMilliAmps = 0.8;
    const double FullyChargedThreshold = 2.85;
    const double NominalChargedThreshold = 2.6;
    const double DepletedVoltageVolts = 1.0;


    // ---------- [FIELDS] Backing fields for observable properties ----------
    string batteryStatus = "IDLE";
    double currentMilliAmps;
    string currentDisplay = "";

    // ---------- [PROPERTIES] Battery status ----------
    // Status text used by the battery indicator on the main page.
    public string BatteryStatus
    {
        get => batteryStatus;
        private set => SetProperty(ref batteryStatus, value);
    }

    // Text binding for MainPage battery status label (from BatteryStatus)
    public string DirectionText
    {
        get => BatteryStatus;
    }

    // Indicator color changes to match the battery status.
    public Color DirectionColor
    {
        get
        {
            if (BatteryStatus == "CHARGING")
            {
                return Colors.Blue;
            }

            else if (BatteryStatus == "DISCHARGING")
            {
                return Colors.Orange;
            }

            else if (BatteryStatus == "DEPLETED")
            {
                return Colors.Red;
            }

            else if (BatteryStatus == "CHARGED")
            {
                return Colors.LimeGreen;
            }

            else
            {
                return Colors.Gray;
            }
        }
    }

    // Brush used for the indicator's glow.
    public Brush DirectionBrush
    {
        get => new SolidColorBrush(DirectionColor);
    }

    // ---------- [PROPERTIES] Battery current ----------
    // Calculated battery current in milliamps.
    public double CurrentMilliAmps
    {
        get => currentMilliAmps;
        private set => SetProperty(ref currentMilliAmps, value);
    }

    // Formatted current string for display.
    public string CurrentDisplay
    {
        get => currentDisplay;
        private set => SetProperty(ref currentDisplay, value);
    }

    // ---------- [METHODS] Update readings and battery status ----------
    // Converts the A5 reading to current, then determines the battery status.
    public void UpdateCurrent(double a5MilliVolts, double batteryVoltage)
    {
        CurrentMilliAmps = (a5MilliVolts - ZeroA5MilliVolts) / (Gain * 100 * ShuntOhms);
        CurrentDisplay = CurrentMilliAmps.ToString("0.0 mA");

        bool currentIsNearZero = Math.Abs(CurrentMilliAmps) <= CurrentDeadzoneMilliAmps;

        //If the current is below the negative threshold, indicate discharging
        if (CurrentMilliAmps < -CurrentDeadzoneMilliAmps)
        {
            BatteryStatus = "DISCHARGING";
        }

        //If the battery isnt COMPLETELY charged, and the current is above the positive threshold indicate charging
        else if (CurrentMilliAmps > CurrentDeadzoneMilliAmps && batteryVoltage <= FullyChargedThreshold)
        {
            BatteryStatus = "CHARGING";
        }

        //If the battery isnt still charging, and the voltage is above the fully charged threshold indicate charged
        else if (batteryVoltage > NominalChargedThreshold)
        {
            BatteryStatus = "CHARGED";
        }

        //If the current is near zero, and the voltage is below the depleted threshold indicate depleted
        else if (currentIsNearZero && batteryVoltage < DepletedVoltageVolts)
        {
            BatteryStatus = "DEPLETED";
        }

        //Go idle if there is no active status (like when board is disconnected)
        else
        {
            BatteryStatus = "IDLE";
        }

        OnPropertyChanged(nameof(DirectionText));
        OnPropertyChanged(nameof(DirectionColor));
        OnPropertyChanged(nameof(DirectionBrush));
    }
}

