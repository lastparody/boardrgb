using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace BoardRGB
{
    internal static class RgbController
    {
        private static readonly IVendorRgbBackend[] NativeBackends =
        {
            new GigabyteBackend(),
            new AsusAuraBackend(),
            new ASRockPolychromeBackend(),
            new MsiMysticLightBackend(),
            new LenovoBackend()
        };

        private static readonly LampArrayBackend LampArrayFallback = new LampArrayBackend();

        private sealed class MatchedDevice
        {
            public HidDeviceEntry Entry;
            public IVendorRgbBackend Backend;
        }

        public static string GetMotherboardName()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
                {
                    if (key != null)
                    {
                        string mfg = (key.GetValue("BaseBoardManufacturer") as string ?? "").Trim();
                        string prod = (key.GetValue("BaseBoardProduct") as string ?? "").Trim();
                        if (!string.IsNullOrEmpty(prod))
                        {
                            string shortMfg = NormalizeManufacturer(mfg);
                            if (!string.IsNullOrEmpty(shortMfg) &&
                                prod.IndexOf(shortMfg, StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                return shortMfg + " " + prod;
                            }
                            return prod;
                        }
                    }
                }
            }
            catch
            {
            }
            return "Motherboard";
        }

        private static string NormalizeManufacturer(string mfg)
        {
            if (string.IsNullOrEmpty(mfg)) return "";
            if (mfg.IndexOf("Gigabyte", StringComparison.OrdinalIgnoreCase) >= 0) return "Gigabyte";
            if (mfg.IndexOf("ASUSTeK", StringComparison.OrdinalIgnoreCase) >= 0 || mfg.IndexOf("ASUS", StringComparison.OrdinalIgnoreCase) >= 0) return "ASUS";
            if (mfg.IndexOf("ASRock", StringComparison.OrdinalIgnoreCase) >= 0) return "ASRock";
            if (mfg.IndexOf("Micro-Star", StringComparison.OrdinalIgnoreCase) >= 0 || mfg.IndexOf("MSI", StringComparison.OrdinalIgnoreCase) >= 0) return "MSI";
            if (mfg.IndexOf("Lenovo", StringComparison.OrdinalIgnoreCase) >= 0) return "Lenovo";
            if (mfg.IndexOf("BIOSTAR", StringComparison.OrdinalIgnoreCase) >= 0) return "BIOSTAR";
            if (mfg.IndexOf("EVGA", StringComparison.OrdinalIgnoreCase) >= 0) return "EVGA";
            if (mfg.IndexOf("NZXT", StringComparison.OrdinalIgnoreCase) >= 0) return "NZXT";
            if (mfg.IndexOf("Colorful", StringComparison.OrdinalIgnoreCase) >= 0) return "Colorful";
            return "";
        }

        public static bool IsWindowsDynamicLightingEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Lighting"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AmbientLightingEnabled");
                        if (val is int)
                        {
                            return ((int)val) != 0;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static List<ControllerInfo> ProbeAll()
        {
            var results = new List<ControllerInfo>();
            string mbName = GetMotherboardName();
            List<MatchedDevice> matched = FindMatchedDevices(mbName);

            for (int i = 0; i < matched.Count; i++)
            {
                try
                {
                    ControllerInfo info = matched[i].Backend.Probe(matched[i].Entry, mbName);
                    if (info != null)
                    {
                        results.Add(info);
                    }
                }
                catch
                {
                }
            }

            return results;
        }

        public static List<ControllerInfo> ApplyWithRetry(AppConfig cfg, List<string> logLines)
        {
            return ApplyWithRetry(cfg, logLines, false);
        }

        public static List<ControllerInfo> ApplyWithRetry(AppConfig cfg, List<string> logLines, bool commitFlash)
        {
            byte baseR, baseG, baseB;
            if (!AppConfig.TryParseHexColor(cfg.ColorHex, out baseR, out baseG, out baseB))
            {
                throw new ArgumentException("Geçersiz renk kodu: " + cfg.ColorHex);
            }

            int maxAttempts = Math.Max(1, cfg.Retries);
            int delayMs = Math.Max(50, cfg.RetryDelayMs);
            string mbName = GetMotherboardName();
            Exception lastError = null;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    List<MatchedDevice> devices = FindMatchedDevices(mbName);
                    if (devices.Count == 0)
                    {
                        throw new IOException("Uyumlu USB HID RGB kontrolcüsü bulunamadı.");
                    }

                    var infos = new List<ControllerInfo>();
                    Exception perDevError = null;

                    for (int i = 0; i < devices.Count; i++)
                    {
                        try
                        {
                            ControllerInfo info = devices[i].Backend.Apply(devices[i].Entry, mbName, cfg, commitFlash);
                            if (info != null)
                            {
                                infos.Add(info);
                                if (logLines != null)
                                {
                                    logLines.Add(string.Format(
                                        "{0} Applied OK: [{1}] {2} (0x{3:X4}:0x{4:X4} FW {5}) -> default=#{6}, {7}%, {8}, speed={9}, customZones={10}, commit={11} (attempt {12})",
                                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                                        info.VendorDisplayName, info.ProductName, info.Vid, info.Pid, info.FirmwareVersion,
                                        cfg.ColorHex, cfg.Brightness, cfg.Mode, cfg.Speed, cfg.ZoneOverrides.Count, commitFlash, attempt));
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            perDevError = ex;
                        }
                    }

                    if (infos.Count > 0)
                    {
                        return infos;
                    }

                    throw perDevError ?? new IOException("Hiçbir RGB kontrolcüsüne yazılamadı.");
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    if (attempt < maxAttempts)
                    {
                        Thread.Sleep(delayMs);
                    }
                }
            }

            throw lastError ?? new IOException("RGB uygulanamadı.");
        }

        private static List<MatchedDevice> FindMatchedDevices(string mbName)
        {
            List<HidDeviceEntry> all = HidNative.EnumerateAll();
            var matched = new List<MatchedDevice>();
            var claimedVidPids = new HashSet<uint>();

            // Pass 1: Native motherboard vendor backends (highest priority)
            for (int i = 0; i < all.Count; i++)
            {
                HidDeviceEntry e = all[i];
                for (int b = 0; b < NativeBackends.Length; b++)
                {
                    if (NativeBackends[b].Matches(e, mbName))
                    {
                        matched.Add(new MatchedDevice { Entry = e, Backend = NativeBackends[b] });
                        claimedVidPids.Add(((uint)e.Vid << 16) | e.Pid);
                        break;
                    }
                }
            }

            // Pass 2: Universal HID LampArray fallback (skip any VID:PID already claimed by a native backend)
            for (int i = 0; i < all.Count; i++)
            {
                HidDeviceEntry e = all[i];
                uint key = ((uint)e.Vid << 16) | e.Pid;
                if (claimedVidPids.Contains(key)) continue;

                if (LampArrayFallback.Matches(e, mbName))
                {
                    matched.Add(new MatchedDevice { Entry = e, Backend = LampArrayFallback });
                }
            }

            return matched;
        }
    }
}
