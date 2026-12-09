using CommunityToolkit.Mvvm.ComponentModel;

namespace MauiMVVMbtDemo.Model;

// Solar data packet model with parsing, validation, and display formatting
public partial class SolarData : ObservableObject
{
    // ---------- [PROPERTIES] Observable - Display Strings ----------
    // Validation status indicator
    [ObservableProperty]
    string validPacket = "";

    // Solar voltage display
    [ObservableProperty]
    string solarVoltage = "";

    // Battery voltage display
    [ObservableProperty]
    string batteryVoltage = "";

    // Battery current display (milliamps)
    [ObservableProperty]
    string batteryCurrent = "";

    // Load current display (milliamps)
    [ObservableProperty]
    string loadCurrent = "";

    // ---------- [FIELDS] Raw Data Storage ----------
    // Raw analog voltage readings in millivolts (A00-A05)
    public double[] analogVoltage = new double[6];

    // Packet format: ###[32 chars data][3 char checksum]
    // Checksum = sum of characters 3 to 33, mod 1000

    // Computed voltage and current values
    public double SolarV, BatteryV, BatteryA, LoadA;

    // ---------- [CALIBRATION] Hardware-Specific Configuration ----------
    // Edit these values to match your circuit schematic

    // Analog channel assignments (0-5 = A00-A05)
    const int CH_SOLAR_V = 0;
    const int CH_BATT_V = 1;
    const int CH_BATT_I = 2;
    const int CH_LOAD_I = 3;

    // Voltage divider gains: (Rtop + Rbottom) / Rbottom
    const double SOLAR_V_GAIN = 1.0;
    const double BATT_V_GAIN = 1.0;

    // Current sense calibration: shunt resistance × amplifier gain
    const double BATT_I_VOLTS_PER_AMP = 1.0;
    const double BATT_I_ZERO_V = 0.0;    // Pin voltage at zero current
    const double LOAD_I_VOLTS_PER_AMP = 1.0;
    const double LOAD_I_ZERO_V = 0.0;

    // ---------- [METHOD] Validate Packet Checksum ----------
    // Verifies packet format and checksum validity
    public bool IsValidPacket(string packet)
    {
        // Check minimum length and "###" header
        if (packet.Length < 37 || !packet.StartsWith("###"))
            return false;

        // Calculate checksum from characters 3-33
        int calChkSum = 0;
        for (int i = 3; i < 34; i++)
            calChkSum += (byte)packet[i];
        calChkSum %= 1000;

        // Compare with received checksum at characters 34-36
        return int.TryParse(packet.Substring(34, 3), out int recChkSum) && recChkSum == calChkSum;
    }

    // ---------- [METHOD] Parse Packet Data ----------
    // Extracts analog readings and applies calibration gains
    public void ParseSolarData(string packet)
    {
        // Extract 6 analog channel values (4 chars each, starting at position 6)
        for (int i = 0; i < 6; i++)
            analogVoltage[i] = double.Parse(packet.Substring(6 + i * 4, 4));

        // Convert millivolts to volts and apply calibration gains
        SolarV = analogVoltage[CH_SOLAR_V] / 1000.0 * SOLAR_V_GAIN;
        BatteryV = analogVoltage[CH_BATT_V] / 1000.0 * BATT_V_GAIN;

        // Convert current sensor voltage to amperes using zero offset
        BatteryA = (analogVoltage[CH_BATT_I] / 1000.0 - BATT_I_ZERO_V) / BATT_I_VOLTS_PER_AMP;
        LoadA = (analogVoltage[CH_LOAD_I] / 1000.0 - LOAD_I_ZERO_V) / LOAD_I_VOLTS_PER_AMP;

        // Format for display
        SolarVoltage = SolarV.ToString("0.00 V");
        BatteryVoltage = BatteryV.ToString("0.00 V");
        BatteryCurrent = (BatteryA * 1000).ToString("0 mA");
        LoadCurrent = (LoadA * 1000).ToString("0 mA");
    }

    // ---------- [METHOD] Format Millivolts to Voltage String ----------
    public string GetVoltage(double milliVolts) => (milliVolts / 1000.0).ToString("0.00 V");
}