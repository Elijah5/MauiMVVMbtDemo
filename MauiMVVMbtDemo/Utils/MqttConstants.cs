using System;
using System.Collections.Generic;
using System.Text;

namespace MauiMVVMbtDemo.Utils
{
    // [MQTT] broker and topic in one place, like BleConstants for Bluetooth
    public static class MqttConstants
    {
        public const string BROKER = "broker.hivemq.com";                        // HiveMQ public broker
        public const int PORT = 1883;                                           // plain TCP
        public const string tempTOPIC = "MeadowSolarLab/elijah/temperature";    // must match the publisher exactly
        public const string humidityTOPIC = "MeadowSolarLab/elijah/humidity";
        public const string ledTOPIC = "MeadowSolarLab/elijah/led";
    }
}