namespace MauiMVVMbtDemo.Utils;

// Bluetooth and application configuration constants
public static class BleConstants
{
    // Device identification
    public const string DEVICE_NAME_FILTER = "ElijahMeadowSolar"; //The name of the Bluetooth device to filter for during scanning. Name is set in bluetooth meadow firmware.
    public const ushort SERVICE_ID = 125;
    public const string PACKET_CHARACTERISTIC = "5a5a5a56-69ab-4a49-a2f2-de5b292458f3";

    // Scan timing
    public const int SCAN_TIMEOUT_MS = 5000;

    // Connection timing (Android delays)
    public const int CONNECT_DELAY_MS = 500;
    public const int CONNECT_ATTEMPTS = 3;
    public const int CONNECT_RETRY_DELAY_MS = 1000;

    // MTU and packet sizing
    public const int REQUESTED_MTU = 100;
    public const int MAX_WRITE_LENGTH = 40;
}