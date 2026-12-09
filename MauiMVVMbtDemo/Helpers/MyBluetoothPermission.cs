using static Microsoft.Maui.ApplicationModel.Permissions;

namespace MauiMVVMbtDemo.Helpers;

// Handles Bluetooth runtime permissions for Android 12+
internal class MyBluetoothPermission : BasePlatformPermission
{
#if ANDROID
    // Required permissions: Scan and Connect
    public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
    new (string, bool)[]
    {
        ("android.permission.BLUETOOTH_SCAN", true),
        ("android.permission.BLUETOOTH_CONNECT", true)
    };
#endif

    // Request Bluetooth permissions (Android 12+) or location (older versions)
    public static async Task<bool> RequestAsync()
    {
        if (DeviceInfo.Platform != DevicePlatform.Android)
            return true;

        PermissionStatus status;
        if (DeviceInfo.Version.Major >= 12)
            status = await Permissions.RequestAsync<MyBluetoothPermission>();
        else
            status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

        return status == PermissionStatus.Granted;
    }
}