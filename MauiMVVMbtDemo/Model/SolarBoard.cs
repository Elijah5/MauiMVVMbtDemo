using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Graphics;
using System.Diagnostics;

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

    // ---------- [FIELDS] Session charge tracking ----------
    readonly Stopwatch sessionTimer = Stopwatch.StartNew();
    double lastSessionElapsedHours;
    double sessionMilliAmpHours;

    // ---------- [PROPERTIES] Battery status ----------
    // Status text used by the battery indicator on the main page.
    public string BatteryStatus
    {
        get => batteryStatus;
        private set => SetProperty(ref batteryStatus, value);
    }

    // ---------- [PROPERTIES] Net charge accumulated this app session ----------
    public string SessionChargeDisplay
    {
        get => $"{sessionMilliAmpHours:+0.0000;-0.0000;0.0000} mAh";
    }

    // Displays the time elapsed since the SolarBoard session timer started
    public string SessionElapsedDisplay
    {
        get
        {
            TimeSpan elapsed = sessionTimer.Elapsed;
            return $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        }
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

    // Brush used for the indicator's glow
    public Brush DirectionBrush
    {
        get => new SolidColorBrush(DirectionColor);
    }

    // ---------- [PROPERTIES] Battery current ----------
    // Calculated battery current in milliamps
    public double CurrentMilliAmps
    {
        get => currentMilliAmps;
        private set => SetProperty(ref currentMilliAmps, value);
    }

    // Formatted current string for display
    public string CurrentDisplay
    {
        get => currentDisplay;
        private set => SetProperty(ref currentDisplay, value);
    }

    // ---------- [PROPERTIES] Battery power ----------
    string powerDisplay = "";

    public string PowerDisplay
    {
        get => powerDisplay;
        private set => SetProperty(ref powerDisplay, value);
    }

    // ---------- [METHODS] Update readings and battery status ----------
    // Converts the A5 reading to current, then determines the battery status.
    public void UpdateCurrent(double a5MilliVolts, double batteryVoltage)
    {
        CurrentMilliAmps = (a5MilliVolts - ZeroA5MilliVolts) / (Gain * 100 * ShuntOhms);
        CurrentDisplay = CurrentMilliAmps.ToString("0.0 mA");

        //Calculate if the current is close to zero, so that noise doesnt make the UI elements jitter
        bool currentIsNearZero = Math.Abs(CurrentMilliAmps) <= CurrentDeadzoneMilliAmps;

        //Get every current reading over the time since the last update
        double currentElapsedHours = sessionTimer.Elapsed.TotalHours;
        double elapsedHours = currentElapsedHours - lastSessionElapsedHours;
        lastSessionElapsedHours = currentElapsedHours;

        sessionMilliAmpHours += CurrentMilliAmps * elapsedHours;
        OnPropertyChanged(nameof(SessionChargeDisplay));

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

        //Calculate battery charge/discharge power in watts and update the display string
        double powerWatts = batteryVoltage * Math.Abs(CurrentMilliAmps);
        PowerDisplay = powerWatts.ToString("0.0 mW");

        OnPropertyChanged(nameof(SessionElapsedDisplay));

        OnPropertyChanged(nameof(DirectionText));
        OnPropertyChanged(nameof(DirectionColor));
        OnPropertyChanged(nameof(DirectionBrush));
    }
}