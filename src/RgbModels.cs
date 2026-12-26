using System;

namespace BoardRGB
{
    internal enum ControllerVendor
    {
        Gigabyte,
        Asus,
        ASRock,
        Msi,
        Lenovo,
        LampArray
    }

    internal sealed class HeaderGroup
    {
        public string DisplayName;
        public int[] Channels;

        public HeaderGroup(string displayName, int[] channels)
        {
            DisplayName = displayName;
            Channels = channels;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    internal sealed class ModeOption
    {
        public string Key;
        public string DisplayName;

        public ModeOption(string key, string displayName)
        {
            Key = key;
            DisplayName = displayName;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    internal sealed class ControllerInfo
    {
        public ControllerVendor Vendor;
        public string VendorDisplayName;
        public string ProtocolName;
        public ushort Vid;
        public ushort Pid;
        public string Path;
        public string ProductName;
        public string FirmwareVersion;
        public string HardwareIdText;
        public byte SupportCmdFlag;
        public string MotherboardName;
        public int ChannelCount;
        public bool SupportsHardwareSpeed;
        public bool SupportsPersistentFlash;
        public bool SupportsLampArray;
        public bool IsCommunityProtocol;
        public string[] SupportedModes;
        public HeaderGroup[] HeaderGroupsTr;
        public HeaderGroup[] HeaderGroupsEn;

        public HeaderGroup[] GetHeaderGroups(bool english)
        {
            HeaderGroup[] list = english ? HeaderGroupsEn : HeaderGroupsTr;
            if (list != null && list.Length > 0)
            {
                return list;
            }
            return new[] { new HeaderGroup(english ? "All" : "Tümü", null) };
        }

        public string[] GetSupportedModes()
        {
            if (SupportedModes != null && SupportedModes.Length > 0)
            {
                return SupportedModes;
            }
            return RgbHelpers.GigabyteModes;
        }
    }

    internal static class RgbHelpers
    {
        public static readonly string[] GigabyteModes = { "static", "pulse", "flash", "dflash", "cycle", "off" };
        public static readonly string[] WaveVendorModes = { "static", "pulse", "flash", "cycle", "wave", "off" };
        public static readonly string[] MsiClassicModes = { "static", "pulse", "flash", "dflash", "cycle", "wave", "off" };
        public static readonly string[] StaticOnlyModes = { "static", "off" };

        public static string NormalizeMode(string mode)
        {
            string m = (mode ?? "static").Trim().ToLowerInvariant();
            switch (m)
            {
                case "static":
                case "solid":
                    return "static";
                case "pulse":
                case "breath":
                case "breathing":
                    return "pulse";
                case "flash":
                case "flashing":
                case "blink":
                case "strobe":
                    return "flash";
                case "dflash":
                case "doubleflash":
                case "double-flash":
                case "double_flash":
                    return "dflash";
                case "cycle":
                case "colorcycle":
                case "color-cycle":
                case "spectrum":
                    return "cycle";
                case "wave":
                case "rainbow":
                    return "wave";
                case "off":
                case "disabled":
                    return "off";
                default:
                    return "static";
            }
        }

        public static string ModeDisplayName(string mode, bool english)
        {
            switch (NormalizeMode(mode))
            {
                case "pulse": return english ? "Pulse" : "Nefes";
                case "flash": return english ? "Flash" : "Yanıp Sönme";
                case "dflash": return english ? "Double Flash" : "Çift Flaş";
                case "cycle": return english ? "Color Cycle" : "Renk Döngüsü";
                case "wave": return english ? "Wave" : "Dalga";
                case "off": return english ? "Off" : "Kapalı";
                default: return english ? "Static" : "Sabit";
            }
        }

        public static bool ModeUsesSpeed(string mode)
        {
            string m = NormalizeMode(mode);
            return m == "pulse" || m == "flash" || m == "dflash" || m == "cycle" || m == "wave";
        }

        public static bool ModeUsesColor(string mode)
        {
            string m = NormalizeMode(mode);
            return m == "static" || m == "pulse" || m == "flash" || m == "dflash";
        }

        public static void ScaleColorByBrightness(byte r, byte g, byte b, int brightnessPct, out byte sr, out byte sg, out byte sb)
        {
            int bri = AppConfig.Clamp(brightnessPct, 0, 100);
            sr = (byte)((r * bri + 50) / 100);
            sg = (byte)((g * bri + 50) / 100);
            sb = (byte)((b * bri + 50) / 100);
        }

        public static void ResolveZoneSetting(ZoneSetting zs, out string mode, out int brightness, out int speed, out byte r, out byte g, out byte b)
        {
            if (zs == null || !AppConfig.TryParseHexColor(zs.ColorHex, out r, out g, out b))
            {
                r = g = b = 255;
            }
            brightness = zs != null ? AppConfig.Clamp(zs.Brightness, 0, 100) : 65;
            speed = zs != null ? AppConfig.Clamp(zs.Speed, 1, 10) : 5;
            mode = NormalizeMode(zs != null ? zs.Mode : "static");
            if (mode == "off")
            {
                r = g = b = 0;
                brightness = 0;
            }
        }

        public static void WriteUInt16LE(byte[] buf, int offset, ushort value)
        {
            buf[offset] = (byte)(value & 0xFF);
            buf[offset + 1] = (byte)((value >> 8) & 0xFF);
        }
    }

    internal interface IVendorRgbBackend
    {
        ControllerVendor Vendor { get; }
        bool Matches(HidDeviceEntry entry, string motherboardName);
        ControllerInfo Probe(HidDeviceEntry entry, string motherboardName);
        ControllerInfo Apply(HidDeviceEntry entry, string motherboardName, AppConfig cfg, bool commitFlash);
    }
}
