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
    public const double ZeroA5MilliVolts = 1242; //Measured zero reading to calibrate the current sensor

    // ---------- [CONSTANTS] Battery status thresholds ----------
    const double CurrentDeadzoneMilliAmps = 0.8; //This is the threshold for the current to be considered "near zero" to avoid jitter in the UI. Any current below this value is treated as zero.
    const double FullyChargedThreshold = 2.85;  //This is the voltage threshold for the battery to be considered fully charged. Any voltage above this value is treated as fully charged.
    const double NominalChargedThreshold = 2.6; //This is the voltage threshold for the battery to be considered nominally charged. Any voltage above this value is treated as nominally charged.
    const double DepletedVoltageVolts = 1.8; //This is the voltage threshold for the battery to be considered depleted. Any voltage below this value is treated as depleted.
    //Under this voltage threshold, the status is set to DEPLEATED, and loads are disabled to prevent damage to the battery.


    // ---------- [FIELDS] Backing fields for observable properties ----------
    string batteryStatus = "IDLE"; //Default battery status is IDLE, which is used when the board is disconnected or not charging/discharging.
    string pendingBatteryStatus = "";
    double currentMilliAmps;
    string currentDisplay = "";
    readonly Stopwatch pendingStatusTimer = new(); //Used to delay status updates to avoid flickering between statuses when the current is near zero.

    // ---------- [FIELDS] Session charge tracking ----------
    readonly Stopwatch sessionTimer = Stopwatch.StartNew(); //Used to track the elapsed time since the SolarBoard session started.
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
        get => $"{sessionMilliAmpHours:+0.0000;-0.0000;0.0000} mAh"; //Displays the net charge accumulated this session in mAh, with a sign indicating charging or discharging.
    }

    // Numeric signed net mAh value used by the session graph.
    public double SessionMilliAmpHours => sessionMilliAmpHours;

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
    double powerMilliWatts;

    public string PowerDisplay
    {
        get => powerDisplay;
        private set => SetProperty(ref powerDisplay, value);
    }

    // Numeric power value in mW used by the power graph.
    public double PowerMilliWatts
    {
        get => powerMilliWatts;
        private set => SetProperty(ref powerMilliWatts, value);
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
        OnPropertyChanged(nameof(SessionMilliAmpHours));

        string candidateBatteryStatus; //This holds the CURRENT battery status based on the readings below. It only updates to the UI if it is held for 0.5 seconds to debounce.

        //If the voltage is below the depleted threshold indicate depleted
        if (batteryVoltage < DepletedVoltageVolts)
        {
            candidateBatteryStatus = "DEPLETED";
        }

        //If the current is below the negative threshold, indicate discharging
        else if (CurrentMilliAmps < -CurrentDeadzoneMilliAmps)
        {
            candidateBatteryStatus = "DISCHARGING";
        }

        //If the battery isnt COMPLETELY charged, and the current is above the positive threshold indicate charging
        else if (CurrentMilliAmps > CurrentDeadzoneMilliAmps && batteryVoltage <= FullyChargedThreshold)
        {
            candidateBatteryStatus = "CHARGING";
        }

        //If the battery isnt still charging, and the voltage is above the fully charged threshold indicate charged
        else if (batteryVoltage > NominalChargedThreshold)
        {
            candidateBatteryStatus = "CHARGED";
        }

        //Go idle if there is no active status (like when board is disconnected)
        else
        {
            candidateBatteryStatus = "IDLE";
        }

        //To avoid flickering between statuses, wait for the new status to be held for 0.5 seconds before updating
        //If the candidate status is the same as the current status, reset the pending status and timer
        if (candidateBatteryStatus == BatteryStatus)
        {
            pendingBatteryStatus = "";
            pendingStatusTimer.Reset();
        }

        else if (candidateBatteryStatus != pendingBatteryStatus)
        {
            pendingBatteryStatus = candidateBatteryStatus;
            pendingStatusTimer.Restart();
        }

        //Wait 0.5 seconds before updating status
        else if (pendingStatusTimer.Elapsed >= TimeSpan.FromSeconds(0.5))
        {
            BatteryStatus = pendingBatteryStatus;
            pendingBatteryStatus = "";
            pendingStatusTimer.Reset();
        }

        //Calculate battery charge/discharge power in watts and update the display string
        // Volts multiplied by milliamps gives power in milliwatts.
        PowerMilliWatts = batteryVoltage * Math.Abs(CurrentMilliAmps);
        PowerDisplay = PowerMilliWatts.ToString("0.0 mW");

        OnPropertyChanged(nameof(SessionElapsedDisplay));

        OnPropertyChanged(nameof(DirectionText));
        OnPropertyChanged(nameof(DirectionColor));
    }

    // [SOLAR] [SEND] build "###bbbb" + checksum for D06-D09.
    // ControlPacket(true, true) returns "###0011194" (both LEDs on).
    public static string ControlPacket(bool led1On, bool led2On, bool d08High = true, bool d09High = true)
    {
        string bits = $"{(led1On ? '0' : '1')}{(led2On ? '0' : '1')}{(d08High ? '1' : '0')}{(d09High ? '1' : '0')}";
        int checksum = 0;
        foreach (char c in bits)
            checksum += c;                    // adds each character's ASCII code
        return $"###{bits}{checksum % 1000:D3}";
    }
}