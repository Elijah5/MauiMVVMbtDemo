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

    // Load current display (milliamps)
    [ObservableProperty]
    string loadCurrent = "";

    // ---------- [FIELDS] Raw Data Storage ----------
    // Raw analog voltage readings in millivolts (A00-A05)
    public double[] analogVoltage = new double[6];

    // Packet format: ###[32 chars data][3 char checksum]
    // Checksum = sum of characters 3 to 33, mod 1000

    // Computed voltage and current values
    public double SolarV, BatteryV, LoadA;

    // ---------- [CALIBRATION] Hardware-Specific Configuration ----------
    // Edit these values to match your circuit schematic

    // PCB channel map: A0 solar voltage, A1 battery voltage, A3/A4 LED sense, A5 shunt current.
    const int CH_SOLAR_V = 0;
    const int CH_BATT_V = 1;
    const int CH_LED1_SENSE = 4;
    const int CH_LED2_SENSE = 3;

    // Voltage divider gains: (Rtop + Rbottom) / Rbottom
    const double SOLAR_V_GAIN = 1.0;
    const double BATT_V_GAIN = 1.0;

    // PCB guide: R9 and R10 are 100 Ω LED series resistors
    const double LED_SENSE_RESISTOR_OHMS = 100.0;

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

        // A3 and A4 measure voltage drops across the LED series resistors.
        double led1MilliAmps = Math.Max(0, (analogVoltage[CH_BATT_V] - analogVoltage[CH_LED1_SENSE]) / LED_SENSE_RESISTOR_OHMS);
        double led2MilliAmps = Math.Max(0, (analogVoltage[CH_BATT_V] - analogVoltage[CH_LED2_SENSE]) / LED_SENSE_RESISTOR_OHMS);
        LoadA = (led1MilliAmps + led2MilliAmps) / 1000.0;

        // Format for display
        SolarVoltage = SolarV.ToString("0.00 V");
        BatteryVoltage = BatteryV.ToString("0.00 V");
        LoadCurrent = (LoadA * 1000).ToString("0 mA");
    }

    // ---------- [METHOD] Format Millivolts to Voltage String ----------
    public string GetVoltage(double milliVolts) => (milliVolts / 1000.0).ToString("0.00 V");
}