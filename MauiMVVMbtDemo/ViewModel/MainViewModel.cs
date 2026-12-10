using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plugin.BLE;
using Plugin.BLE.Abstractions.Contracts;
using MauiMVVMbtDemo.Helpers;
using MauiMVVMbtDemo.Utils;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.EventArgs;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using MauiMVVMbtDemo.Model;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
namespace MauiMVVMbtDemo.ViewModel;

// Bluetooth and UI state management with MVVM Toolkit
public partial class MainViewModel : ObservableObject
{
    // ---------- [PROPERTIES] Observable - Bluetooth Status ----------
    [ObservableProperty]
    string bleStatus = "Not connected";

    // ---------- [PROPERTIES] Observable - Device Selection ----------
    [ObservableProperty]
    int selectedDeviceIndex = -1;

    // ---------- [PROPERTIES] Observable - Scan State ----------
    [ObservableProperty]
    bool isScanning;

    // ---------- [PROPERTIES] Observable - Connection State ----------
    [ObservableProperty]
    bool isConnected;

    [ObservableProperty]
    string connectText = "Connect";

    [ObservableProperty]
    string rawPacket = "";

    [ObservableProperty]
    int packetCount;

    [ObservableProperty]
    int goodPackets;

    [ObservableProperty]
    int badPackets;

    [ObservableProperty]
    int skippedPackets;

    [ObservableProperty]
    int duplicatePackets;

    [ObservableProperty]
    double packetsPerSecond;

    [ObservableProperty]
    string sendText = "###1111196";

    [ObservableProperty]
    string sendStatus = "";

    // ---------- [PROPERTIES] Collections - Device Names ----------
    public ObservableCollection<string> DeviceNames { get; } = new();

    // ---------- [FIELDS] Bluetooth - Adapter & LE ----------
    readonly IBluetoothLE bluetoothLE = CrossBluetoothLE.Current;
    readonly IAdapter adapter = CrossBluetoothLE.Current.Adapter;

    // ---------- [FIELDS] Bluetooth - Device List ----------
    readonly List<IDevice> devices = new();

    // ---------- [FIELDS] Bluetooth - Connected Device ----------
    IDevice? connectedDevice;
    ICharacteristic? packetCharacteristic;
    bool notificationsOn;
    int lastPacketNumber = -1;
    int packetsThisSecond;
    readonly Stopwatch rateTimer = new();

    // ---------- [GRAPHICS] Live sensor lines; A2 is intentionally excluded ----------
    readonly int[] graphChannels = { 0, 1, 3, 4, 5 };
    readonly string[] graphNames =
    {
        "Solar voltage (A0)",
        "Battery voltage (A1)",
        "LED 2 sense (A3)",
        "LED 1 sense (A4)",
        "Shunt amplifier output (A5)"
    };
    readonly ObservableCollection<double>[] channelData =
        new ObservableCollection<double>[5];
    readonly SKColor[] channelColors =
    {
        SKColors.Red,
        SKColors.Green,
        SKColors.Orange,
        SKColors.Gold,
        SKColors.Purple
    };

    // Session mAh and power mW use separate Y-axes because they have different units
    readonly ObservableCollection<double> sessionChargeData = new();
    readonly ObservableCollection<double> powerData = new();

    [ObservableProperty]
    int numberOfPoints = 1000; // 100 seconds of data at 10 points per second

    public ISeries[] SeriesCollection { get; private set; } = Array.Empty<ISeries>();
    public ISeries[] SessionSeries { get; private set; } = Array.Empty<ISeries>();

    // The upper sensor graph plots the raw analog readings in millivolts
    public Axis[] SensorYAxes { get; } =
    {
        new Axis { Name = "Voltage (mV)" }
    };

    // The second axis is assigned to power; session charge uses the default left axis
    public Axis[] SessionPowerYAxes { get; } =
    {
        new Axis { Name = "Session charge (mAh)" },
        new Axis { Name = "Power (mW)", Position = AxisPosition.End }
    };

    void SetupGraphView()
    {
        var series = new ISeries[graphChannels.Length];

        for (int i = 0; i < graphChannels.Length; i++)
        {
            channelData[i] = new ObservableCollection<double>();
            series[i] = new LineSeries<double>
            {
                Name = graphNames[i],
                Values = channelData[i],
                Stroke = new SolidColorPaint(channelColors[i])
                {
                    StrokeThickness = 3
                },
                GeometryFill = null,
                GeometryStroke = null,
                Fill = null
            };
        }

        SeriesCollection = series;

        // Set up the second chart for net session charge and instantaneous power.
        SessionSeries = new ISeries[]
        {
            new LineSeries<double>
            {
                Name = "Session charge (mAh)",
                Values = sessionChargeData,
                Stroke = new SolidColorPaint(SKColors.Cyan) { StrokeThickness = 3 },
                GeometryFill = null,
                GeometryStroke = null,
                Fill = null
            },
            new LineSeries<double>
            {
                Name = "Power (mW)",
                Values = powerData,
                ScalesYAt = 1,
                Stroke = new SolidColorPaint(SKColors.Magenta) { StrokeThickness = 3 },
                GeometryFill = null,
                GeometryStroke = null,
                Fill = null
            }
        };
    }

    void UpdateGraph()
    {
        for (int i = 0; i < graphChannels.Length; i++)
        {
            channelData[i].Add(SolarData.analogVoltage[graphChannels[i]]);

            while (channelData[i].Count > NumberOfPoints)
            {
                channelData[i].RemoveAt(0);
            }
        }

        // Append one matching session/power sample for each accepted sensor packet.
        sessionChargeData.Add(SolarBoard.SessionMilliAmpHours);
        powerData.Add(SolarBoard.PowerMilliWatts);

        while (sessionChargeData.Count > NumberOfPoints)
        {
            sessionChargeData.RemoveAt(0);
            powerData.RemoveAt(0);
        }
    }

    public SolarData SolarData { get; } = new();
    public SolarBoard SolarBoard { get; } = new();

    public bool CanControlSolarLeds => IsConnected && SolarBoard.BatteryStatus != "DEPLETED";

    // ---------- [CONSTRUCTOR] MainViewModel ----------
    public MainViewModel()
    {
        SetupGraphView();
        SolarBoard.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SolarBoard.BatteryStatus))
                OnPropertyChanged(nameof(CanControlSolarLeds));
        };
        BleStatus = $"Bluetooth: {bluetoothLE.State}";
        bluetoothLE.StateChanged += (s, e) =>
            MainThread.BeginInvokeOnMainThread(() => BleStatus = $"Bluetooth: {e.NewState}");

        adapter.ScanTimeout = BleConstants.SCAN_TIMEOUT_MS;
        adapter.ScanMode = ScanMode.LowLatency;
        adapter.DeviceDiscovered += Adapter_DeviceDiscovered;
        adapter.DeviceDisconnected += Adapter_DeviceDisconnected;
        adapter.DeviceConnectionLost += Adapter_DeviceConnectionLost;
        InitMqtt(); //Initialize MQTT client and event handlers
    }

    partial void OnIsConnectedChanged(bool value)
    {
        OnPropertyChanged(nameof(CanControlSolarLeds));
    }

    // ---------- [COMMAND] Bluetooth Scan ----------
    [RelayCommand]
    async Task ScanAsync()
    {
        if (IsScanning || IsConnected)
            return;

        if (!await MyBluetoothPermission.RequestAsync())
        {
            BleStatus = "Bluetooth permission was not granted";
            return;
        }

        if (!bluetoothLE.IsOn)
        {
            BleStatus = "Bluetooth is off";
            return;
        }

        devices.Clear();
        DeviceNames.Clear();
        SelectedDeviceIndex = -1;
        IsScanning = true;
        BleStatus = "Scanning...";

        try
        {
            // returns after ScanTimeout, or when StopScanningForDevicesAsync is called
            await adapter.StartScanningForDevicesAsync();
        }
        catch (Exception ex)
        {
            BleStatus = $"Scan failed: {ex.Message}";
            return;
        }
        finally
        {
            IsScanning = false;
        }

        BleStatus = SelectedDeviceIndex >= 0
            ? $"Found {DeviceNames[SelectedDeviceIndex]} - press Connect"
            : $"Found {devices.Count} device(s)";
    }

    // ---------- [COMMAND] Bluetooth Connect/Disconnect Toggle ----------
    [RelayCommand]
    async Task ConnectDisconnectAsync()
    {
        // the button is a toggle: when already connected, this press means "Disconnect"
        if (IsConnected)
        {
            await DisconnectAsync("Disconnected");
            return;
        }
        // no device picked yet (the picker's index is -1): there is nothing to connect to
        IDevice? device = devices.ElementAtOrDefault(SelectedDeviceIndex);
        if (device == null)
        {
            BleStatus = "Scan and pick a device first";
            return;
        }
        try
        {
            // a scan may still be running: stop it, because Android can't scan and connect reliably at once
            if (adapter.IsScanning)
                await adapter.StopScanningForDevicesAsync();
            await Task.Delay(BleConstants.CONNECT_DELAY_MS); // Android: connecting right after a scan often fails
            await ConnectWithRetryAsync(device);
            connectedDevice = device;
            // a notification carries at most MTU - 3 bytes; Android starts at 23, so ask for more
            // (Windows negotiates the MTU by itself)
            await device.RequestMtuAsync(BleConstants.REQUESTED_MTU);
            // connected, but this isn't a Meadow running meadowBTport: give up cleanly
            packetCharacteristic = await FindPacketCharacteristicAsync(device);
            if (packetCharacteristic == null)
            {
                await DisconnectAsync("Packet characteristic not found");
                return;
            }

            if (!packetCharacteristic.CanUpdate)
            {
                await DisconnectAsync("No Notify on the Meadow - deploy the latest meadowBTport");
                return;
            }

            ResetCounters();
            await StartNotificationsAsync();
            IsConnected = true;
            ConnectText = "Disconnect";
            BleStatus = $"Connected to {device.Name}";
        }
        catch (Exception ex)
        {
            await DisconnectAsync($"Connect failed: {ex.Message}");
        }
    }

    // ---------- [METHOD] Bluetooth Connect with Retry Logic ----------
    async Task ConnectWithRetryAsync(IDevice device)
    {
        // Android: Retry on error 133
        var parameters = new ConnectParameters(autoConnect: false, forceBleTransport: true);
        for (int attempt = 1; attempt <= BleConstants.CONNECT_ATTEMPTS; attempt++)
        {
            try
            {
                BleStatus = $"Connecting to {device.Name} (try {attempt} of {BleConstants.CONNECT_ATTEMPTS})...";
                await adapter.ConnectToDeviceAsync(device, parameters);
                return; // connected
            }
            catch (Exception)
            {
                // out of tries: pass the error up, so ConnectDisconnectAsync shows "Connect failed"
                if (attempt == BleConstants.CONNECT_ATTEMPTS)
                    throw;
                await Task.Delay(BleConstants.CONNECT_RETRY_DELAY_MS); // Android error 133 is often a one-off
            }
        }
    }

    // ---------- [METHOD] Bluetooth Find Packet Characteristic ----------
    async Task<ICharacteristic?> FindPacketCharacteristicAsync(IDevice device)
    {
        // Service 125 contains the packet characteristic
        Guid packetId = Guid.Parse(BleConstants.PACKET_CHARACTERISTIC);
        foreach (IService service in await device.GetServicesAsync())
        {
            int shortId = int.Parse(service.Id.ToString().Substring(4, 4), System.Globalization.NumberStyles.HexNumber);
            if (shortId == BleConstants.SERVICE_ID)
                return await service.GetCharacteristicAsync(packetId);
        }
        return null;
    }

    // ---------- [METHOD] Bluetooth Disconnect ----------
    async Task DisconnectAsync(string status)
    {
        await StopNotificationsAsync();
        IDevice? device = connectedDevice;
        ClearConnection(status);
        // the connect never got that far (for example, all tries failed): there is no link to close
        if (device == null)
            return;
        try
        {
            await adapter.DisconnectDeviceAsync(device);
        }
        catch (Exception) { } // the link may already be gone
    }

    // ---------- [METHOD] Bluetooth Clear Connection State ----------
    void ClearConnection(string status)
    {
        DetachNotifications();
        connectedDevice = null;
        packetCharacteristic = null;
        IsConnected = false;
        ConnectText = "Connect";
        BleStatus = status;
    }

    // ---------- [METHOD] Bluetooth Start Packet Notifications ----------
    async Task StartNotificationsAsync()
    {
        ICharacteristic? characteristic = packetCharacteristic;
        if (characteristic == null)
            return;

        characteristic.ValueUpdated += PacketCharacteristic_ValueUpdated;
        await characteristic.StartUpdatesAsync();
        notificationsOn = true;
    }

    // ---------- [METHOD] Bluetooth Stop Packet Notifications ----------
    async Task StopNotificationsAsync()
    {
        if (packetCharacteristic == null || !notificationsOn)
            return;

        try
        {
            await packetCharacteristic.StopUpdatesAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StopUpdates failed: {ex.Message}");
        }
    }

    // ---------- [METHOD] Bluetooth Detach Packet Notification Handler ----------
    void DetachNotifications()
    {
        if (packetCharacteristic != null)
            packetCharacteristic.ValueUpdated -= PacketCharacteristic_ValueUpdated;

        notificationsOn = false;
    }

    // ---------- [EVENT HANDLER] Bluetooth Packet Notification ----------
    void PacketCharacteristic_ValueUpdated(object? sender, CharacteristicUpdatedEventArgs e)
    {
        byte[] data = e.Characteristic.Value;
        if (data == null || data.Length == 0)
            return;

        string packet = Encoding.UTF8.GetString(data);
        MainThread.BeginInvokeOnMainThread(() => ProcessPacket(packet));
    }

    // ---------- [COMMAND] Send Control Text to Meadow ----------
    [RelayCommand]
    public async Task<bool> SendPacketAsync(string messageOut)
    {
        ICharacteristic? characteristic = packetCharacteristic;
        if (characteristic == null)
        {
            SendStatus = "Not connected - connect first";
            return false;
        }
        if (string.IsNullOrWhiteSpace(messageOut))
        {
            SendStatus = "Nothing to send";
            return false;
        }

        messageOut = messageOut.Trim() + "\r\n";
        byte[] messageBytes = Encoding.ASCII.GetBytes(messageOut);
        if (messageBytes.Length > BleConstants.MAX_WRITE_LENGTH)
        {
            SendStatus = $"Too long - the Meadow accepts up to {BleConstants.MAX_WRITE_LENGTH} characters";
            return false;
        }

        try
        {
            await characteristic.WriteAsync(messageBytes);
            SendStatus = $"Sent {messageOut.TrimEnd()}";
            return true;
        }
        catch (Exception ex)
        {
            SendStatus = $"Send failed: {ex.Message}";
            return false;
        }
    }

    // ---------- [SOLAR] [SEND] LED picture buttons ----------
    // One control packet sets both LEDs, so the app remembers each LED's state.
    // Both LEDs are off after the Meadow powers up.
    bool led1IsOn;
    bool led2IsOn;
    bool turningLoadsOffForDepletedBattery;

    // file name of the picture each ImageButton shows
    [ObservableProperty]
    //Image source (LED Off): https://openclipart.org/detail/248019/red-led-lamp License: CC0 1.0
    //Image source (LED On): https://openclipart.org/detail/248021/red-led-lamp-on License: CC0 1.0
    string led1Image = "ledoff.png";

    [ObservableProperty]
    string led2Image = "ledoff.png";

    // [RelayCommand] makes ToggleLed1Command and ToggleLed2Command (it drops "Async")
    [RelayCommand]
    Task ToggleLed1Async() => CanControlSolarLeds
        ? SetLedsAsync(!led1IsOn, led2IsOn)
        : Task.CompletedTask;

    [RelayCommand]
    Task ToggleLed2Async() => CanControlSolarLeds
        ? SetLedsAsync(led1IsOn, !led2IsOn)
        : Task.CompletedTask;

    // Keep argument order aligned with ControlPacket: LED 1 first, then LED 2.
    // Send the packet for both LEDs; change the state and pictures only if it was sent
    async Task SetLedsAsync(bool led1On, bool led2On)
    {
        if (await SendPacketAsync(SolarBoard.ControlPacket(led1On, led2On)))
        {
            led1IsOn = led1On;
            led2IsOn = led2On;
            Led1Image = led1IsOn ? "ledon.png" : "ledoff.png";
            Led2Image = led2IsOn ? "ledon.png" : "ledoff.png";
        }
    }

    //Turn both LED loads off once the battery status holds depleated
    async Task TurnLoadsOffForDepletedBatteryAsync()
    {
        if (turningLoadsOffForDepletedBattery || (!led1IsOn && !led2IsOn))
            return;

        turningLoadsOffForDepletedBattery = true;

        try
        {
            await SetLedsAsync(false, false);
        }
        finally
        {
            turningLoadsOffForDepletedBattery = false;
        }
    }

    // ---------- [METHOD] Process Incoming Solar Packet ----------
    void ProcessPacket(string packet)
    {
        PacketCount++;
        RawPacket = packet.TrimEnd('\r', '\n', '\0');

        if (!SolarData.IsValidPacket(packet) ||
            !int.TryParse(packet.Substring(3, 3), out int packetNumber))
        {
            BadPackets++;
            return;
        }

        if (packetNumber == lastPacketNumber)
        {
            DuplicatePackets++;
            return;
        }

        if (lastPacketNumber >= 0)
            SkippedPackets += (packetNumber - lastPacketNumber + 1000) % 1000 - 1;

        lastPacketNumber = packetNumber;
        try
        {
            SolarData.ParseSolarData(packet);
            SolarBoard.UpdateCurrent(SolarData.analogVoltage[5], SolarData.BatteryV);

            //Shut the LEDs off if the board holds the depleated battery status for 0.5 seconds
            if (SolarBoard.BatteryStatus == "DEPLETED")
                _ = TurnLoadsOffForDepletedBatteryAsync();

            SolarData.ValidPacket = RawPacket;
            UpdateGraph();
            GoodPackets++;
            UpdatePacketRate();
        }
        catch (FormatException)
        {
            BadPackets++;
        }
        catch (ArgumentOutOfRangeException)
        {
            BadPackets++;
        }
    }

    // ---------- [METHOD] Update Valid Packet Rate ----------
    void UpdatePacketRate()
    {
        if (!rateTimer.IsRunning)
            rateTimer.Start();

        packetsThisSecond++;
        if (rateTimer.ElapsedMilliseconds >= 1000)
        {
            PacketsPerSecond = Math.Round(packetsThisSecond * 1000.0 / rateTimer.ElapsedMilliseconds, 1);
            packetsThisSecond = 0;
            rateTimer.Restart();
        }
    }

    // ---------- [METHOD] Reset Packet Statistics ----------
    void ResetCounters()
    {
        PacketCount = 0;
        GoodPackets = 0;
        BadPackets = 0;
        SkippedPackets = 0;
        DuplicatePackets = 0;
        PacketsPerSecond = 0;
        lastPacketNumber = -1;
        packetsThisSecond = 0;
        rateTimer.Reset();
    }

    // ---------- [EVENT HANDLER] Bluetooth Adapter - Device Discovered ----------
    void Adapter_DeviceDiscovered(object? sender, DeviceEventArgs e)
    {
        IDevice device = e.Device;
        if (string.IsNullOrEmpty(device.Name))
            return;

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (devices.Any(d => d.Id == device.Id))
                return;

            devices.Add(device);
            DeviceNames.Add(device.Name);

            // Auto-select Meadow when found
            if (SelectedDeviceIndex < 0 && device.Name.Contains(BleConstants.DEVICE_NAME_FILTER))
            {
                SelectedDeviceIndex = devices.Count - 1;
                await adapter.StopScanningForDevicesAsync();
            }
        });
    }

    // ---------- [EVENT HANDLER] Bluetooth Adapter - Device Disconnected ----------
    void Adapter_DeviceDisconnected(object? sender, DeviceEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            // the adapter reports any device that disconnects: react only when it's ours
            if (e.Device.Id == connectedDevice?.Id)
                ClearConnection("Disconnected by device");
        });
    }

    // ---------- [EVENT HANDLER] Bluetooth Adapter - Connection Lost ----------
    void Adapter_DeviceConnectionLost(object? sender, DeviceErrorEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() => ClearConnection($"Connection lost: {e.ErrorMessage}"));
    }
}