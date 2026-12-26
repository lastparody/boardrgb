using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace BoardRGB
{
    internal enum StartupInstallMode
    {
        None,
        UserLogon,
        SystemBoot
    }

    internal sealed class ZoneSetting
    {
        public string ColorHex = "FFFFFF";
        public int Brightness = 65;
        public string Mode = "static";
        public int Speed = 5;

        public ZoneSetting()
        {
        }

        public ZoneSetting(string colorHex, int brightness, string mode, int speed)
        {
            ColorHex = (colorHex ?? "FFFFFF").TrimStart('#').ToUpperInvariant();
            Brightness = AppConfig.Clamp(brightness, 0, 100);
            Mode = RgbHelpers.NormalizeMode(mode);
            Speed = AppConfig.Clamp(speed, 1, 10);
        }

        public ZoneSetting Clone()
        {
            return new ZoneSetting(ColorHex, Brightness, Mode, Speed);
        }

        public bool Matches(string colorHex, int brightness, string mode, int speed)
        {
            return string.Equals(ColorHex, (colorHex ?? "FFFFFF").TrimStart('#').ToUpperInvariant(), StringComparison.OrdinalIgnoreCase)
                && Brightness == AppConfig.Clamp(brightness, 0, 100)
                && string.Equals(Mode, RgbHelpers.NormalizeMode(mode), StringComparison.OrdinalIgnoreCase)
                && Speed == AppConfig.Clamp(speed, 1, 10);
        }
    }

    internal sealed class AppConfig
    {
        public string ColorHex = "FFFFFF";
        public int Brightness = 65;
        public string Mode = "static";
        public int Speed = 5;
        public string Language = "";
        public int Retries = 20;
        public int RetryDelayMs = 500;
        public bool WriteLog;
        public readonly Dictionary<int, ZoneSetting> ZoneOverrides = new Dictionary<int, ZoneSetting>();

        public ZoneSetting GetZoneSetting(int channelIndex)
        {
            ZoneSetting zs;
            if (ZoneOverrides.TryGetValue(channelIndex, out zs) && zs != null)
            {
                return zs;
            }
            return new ZoneSetting(ColorHex, Brightness, Mode, Speed);
        }

        public void SetAllZones(string colorHex, int brightness, string mode, int speed)
        {
            ColorHex = (colorHex ?? "FFFFFF").TrimStart('#').ToUpperInvariant();
            Brightness = Clamp(brightness, 0, 100);
            Mode = RgbHelpers.NormalizeMode(mode);
            Speed = Clamp(speed, 1, 10);
            ZoneOverrides.Clear();
        }

        public void SetChannels(int[] channels, string colorHex, int brightness, string mode, int speed)
        {
            if (channels == null) return;
            var setting = new ZoneSetting(colorHex, brightness, mode, speed);
            for (int i = 0; i < channels.Length; i++)
            {
                int ch = channels[i];
                if (setting.Matches(ColorHex, Brightness, Mode, Speed))
                {
                    ZoneOverrides.Remove(ch);
                }
                else
                {
                    ZoneOverrides[ch] = setting.Clone();
                }
            }
        }

        public static AppConfig CreateDefault()
        {
            return new AppConfig();
        }

        public static AppConfig Load(string path)
        {
            var cfg = new AppConfig();
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return cfg;
                }

                foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("["))
                    {
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();

                    switch (key)
                    {
                        case "color":
                            cfg.ColorHex = val.TrimStart('#').ToUpperInvariant();
                            break;
                        case "brightness":
                            int bri;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out bri))
                            {
                                cfg.Brightness = Clamp(bri, 0, 100);
                            }
                            break;
                        case "mode":
                            cfg.Mode = RgbHelpers.NormalizeMode(val);
                            break;
                        case "speed":
                            int spd;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out spd))
                            {
                                cfg.Speed = Clamp(spd, 1, 10);
                            }
                            break;
                        case "lang":
                            cfg.Language = val.ToLowerInvariant();
                            break;
                        case "retries":
                            int ret;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out ret))
                            {
                                cfg.Retries = Clamp(ret, 1, 120);
                            }
                            break;
                        case "retry_delay_ms":
                            int delay;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out delay))
                            {
                                cfg.RetryDelayMs = Clamp(delay, 50, 5000);
                            }
                            break;
                        case "log":
                            cfg.WriteLog = val.Equals("true", StringComparison.OrdinalIgnoreCase) || val == "1";
                            break;
                        default:
                            if (key.StartsWith("zone_"))
                            {
                                int chIdx;
                                if (int.TryParse(key.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out chIdx)
                                    && chIdx >= 0 && chIdx < 24)
                                {
                                    string[] parts = val.Split(',');
                                    if (parts.Length >= 3)
                                    {
                                        string zColor = parts[0].Trim().TrimStart('#').ToUpperInvariant();
                                        int zBri;
                                        byte r, g, b;
                                        if (TryParseHexColor(zColor, out r, out g, out b)
                                            && int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out zBri))
                                        {
                                            string zMode = RgbHelpers.NormalizeMode(parts[2].Trim());
                                            int zSpd = cfg.Speed;
                                            int parsedSpd;
                                            if (parts.Length >= 4 && int.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedSpd))
                                            {
                                                zSpd = Clamp(parsedSpd, 1, 10);
                                            }
                                            cfg.ZoneOverrides[chIdx] = new ZoneSetting(zColor, zBri, zMode, zSpd);
                                        }
                                    }
                                }
                            }
                            break;
                    }
                }
            }
            catch
            {
            }

            return cfg;
        }

        public void Save(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var sb = new StringBuilder();
            sb.AppendLine("# BoardRGB Ayar Dosyasi / Configuration");
            sb.AppendLine();
            sb.AppendLine("color=" + (ColorHex ?? "FFFFFF").TrimStart('#').ToUpperInvariant());
            sb.AppendLine("brightness=" + Clamp(Brightness, 0, 100).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("mode=" + RgbHelpers.NormalizeMode(Mode));
            sb.AppendLine("speed=" + Clamp(Speed, 1, 10).ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(Language))
            {
                sb.AppendLine("lang=" + Language.Trim().ToLowerInvariant());
            }
            sb.AppendLine("retries=" + Clamp(Retries, 1, 120).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("retry_delay_ms=" + Clamp(RetryDelayMs, 50, 5000).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("log=" + (WriteLog ? "true" : "false"));

            if (ZoneOverrides.Count > 0)
            {
                var keys = new List<int>(ZoneOverrides.Keys);
                keys.Sort();
                sb.AppendLine();
                foreach (int ch in keys)
                {
                    ZoneSetting zs = ZoneOverrides[ch];
                    if (zs == null || zs.Matches(ColorHex, Brightness, Mode, Speed)) continue;
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "zone_{0}={1},{2},{3},{4}",
                        ch, zs.ColorHex, zs.Brightness, zs.Mode, zs.Speed));
                }
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static bool TryParseHexColor(string hex, out byte r, out byte g, out byte b)
        {
            r = g = b = 0;
            if (string.IsNullOrEmpty(hex))
            {
                return false;
            }

            string clean = hex.Trim().TrimStart('#');
            if (clean.Length != 6)
            {
                return false;
            }

            return byte.TryParse(clean.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
                && byte.TryParse(clean.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
                && byte.TryParse(clean.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b);
        }

        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }

    internal static class SystemIntegration
    {
        public const string TaskName = "BoardRGB";
        public static readonly string[] LegacyTaskNames = { "BoardRGBLite", "GigabyteRGBLite", "GigabyteIT5702RGB" };

        public static string SystemInstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BoardRGB"); }
        }

        public static string SystemExePath
        {
            get { return Path.Combine(SystemInstallDir, "BoardRGB.exe"); }
        }

        public static string SystemConfigDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BoardRGB"); }
        }

        public static string SystemConfigPath
        {
            get { return Path.Combine(SystemConfigDir, "config.ini"); }
        }

        public static string UserInstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BoardRGB"); }
        }

        public static string UserExePath
        {
            get { return Path.Combine(UserInstallDir, "BoardRGB.exe"); }
        }

        public static string UserConfigPath
        {
            get { return Path.Combine(UserInstallDir, "config.ini"); }
        }

        private static string[] LegacySystemInstallDirs
        {
            get
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return new[] { Path.Combine(pf, "BoardRGBLite"), Path.Combine(pf, "GigabyteRGBLite") };
            }
        }

        private static string[] LegacySystemConfigDirs
        {
            get
            {
                string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                return new[] { Path.Combine(pd, "BoardRGBLite"), Path.Combine(pd, "GigabyteRGBLite") };
            }
        }

        private static string[] LegacyUserInstallDirs
        {
            get
            {
                string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return new[] { Path.Combine(la, "BoardRGBLite"), Path.Combine(la, "GigabyteRGBLite"), Path.Combine(la, "GigabyteIT5702RGB") };
            }
        }

        public static string UserShortcutPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BoardRGB.lnk"); }
        }

        public static string CommonShortcutPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "BoardRGB.lnk"); }
        }

        private static string[] LegacyUserShortcuts
        {
            get
            {
                string p = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                return new[] { Path.Combine(p, "BoardRGB Lite.lnk"), Path.Combine(p, "Gigabyte RGB Lite.lnk") };
            }
        }

        private static string[] LegacyCommonShortcuts
        {
            get
            {
                string p = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
                return new[] { Path.Combine(p, "BoardRGB Lite.lnk"), Path.Combine(p, "Gigabyte RGB Lite.lnk") };
            }
        }

        public static string CurrentExePath
        {
            get
            {
                try
                {
                    string loc = Assembly.GetExecutingAssembly().Location;
                    if (!string.IsNullOrEmpty(loc) && File.Exists(loc))
                    {
                        return loc;
                    }
                }
                catch
                {
                }
                return Process.GetCurrentProcess().MainModule.FileName;
            }
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static StartupInstallMode GetInstalledStartupMode()
        {
            StartupInstallMode current = QueryTaskMode(TaskName);
            if (current != StartupInstallMode.None)
            {
                return current;
            }

            for (int i = 0; i < LegacyTaskNames.Length; i++)
            {
                StartupInstallMode legacy = QueryTaskMode(LegacyTaskNames[i]);
                if (legacy != StartupInstallMode.None)
                {
                    return legacy;
                }
            }

            return StartupInstallMode.None;
        }

        private static StartupInstallMode QueryTaskMode(string taskName)
        {
            int comState;
            string xml;
            if (TryQueryTaskCom(taskName, out comState, out xml))
            {
                if (comState == 0)
                {
                    return StartupInstallMode.None;
                }
                if (comState == 2)
                {
                    return StartupInstallMode.SystemBoot;
                }
                if (!string.IsNullOrEmpty(xml))
                {
                    if (xml.IndexOf("<BootTrigger>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        xml.IndexOf("S-1-5-18", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return StartupInstallMode.SystemBoot;
                    }
                    return StartupInstallMode.UserLogon;
                }
            }

            int code = RunHidden("schtasks.exe", "/Query /TN \"\\" + taskName + "\" /XML", out xml);
            if (code == 0 && !string.IsNullOrEmpty(xml))
            {
                if (xml.IndexOf("<BootTrigger>", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    xml.IndexOf("S-1-5-18", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return StartupInstallMode.SystemBoot;
                }
                return StartupInstallMode.UserLogon;
            }

            return StartupInstallMode.None;
        }

        // comState: 0 = not found, 1 = readable (xml populated), 2 = exists but access denied (SYSTEM task)
        private static bool TryQueryTaskCom(string taskName, out int comState, out string xml)
        {
            comState = 0;
            xml = null;
            try
            {
                Type svcType = Type.GetTypeFromProgID("Schedule.Service");
                if (svcType == null) return false;
                object svc = Activator.CreateInstance(svcType);
                svcType.InvokeMember("Connect", BindingFlags.InvokeMethod, null, svc, null);
                object root = svcType.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, svc, new object[] { "\\" });
                try
                {
                    object task = root.GetType().InvokeMember("GetTask", BindingFlags.InvokeMethod, null, root, new object[] { taskName });
                    if (task != null)
                    {
                        xml = task.GetType().InvokeMember("Xml", BindingFlags.GetProperty, null, task, null) as string;
                        comState = 1;
                        return true;
                    }
                    comState = 0;
                    return true;
                }
                catch (TargetInvocationException tie)
                {
                    Exception inner = tie.InnerException;
                    if (inner is UnauthorizedAccessException)
                    {
                        comState = 2;
                        return true;
                    }
                    if (inner is FileNotFoundException || inner is DirectoryNotFoundException)
                    {
                        comState = 0;
                        return true;
                    }
                    if (inner != null)
                    {
                        int hr = Marshal.GetHRForException(inner);
                        if (hr == unchecked((int)0x80070005))
                        {
                            comState = 2;
                            return true;
                        }
                        if (hr == unchecked((int)0x80070002) || hr == unchecked((int)0x80070003))
                        {
                            comState = 0;
                            return true;
                        }
                    }
                    return false;
                }
            }
            catch
            {
                return false;
            }
        }

        public static string ResolveActiveConfigPath(string explicitPath)
        {
            if (!string.IsNullOrEmpty(explicitPath))
            {
                return explicitPath;
            }

            StartupInstallMode mode = GetInstalledStartupMode();
            if (mode == StartupInstallMode.SystemBoot)
            {
                if (File.Exists(SystemConfigPath)) return SystemConfigPath;
                foreach (string d in LegacySystemConfigDirs)
                {
                    string c = Path.Combine(d, "config.ini");
                    if (File.Exists(c)) return c;
                }
                return SystemConfigPath;
            }

            if (mode == StartupInstallMode.UserLogon)
            {
                if (File.Exists(UserConfigPath)) return UserConfigPath;
                foreach (string d in LegacyUserInstallDirs)
                {
                    string c = Path.Combine(d, "config.ini");
                    if (File.Exists(c)) return c;
                }
                return UserConfigPath;
            }

            var candidates = new List<string> { SystemConfigPath, UserConfigPath };
            foreach (string d in LegacySystemConfigDirs) candidates.Add(Path.Combine(d, "config.ini"));
            foreach (string d in LegacyUserInstallDirs) candidates.Add(Path.Combine(d, "config.ini"));

            string newest = null;
            DateTime newestTime = DateTime.MinValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    DateTime t = File.GetLastWriteTimeUtc(candidates[i]);
                    if (newest == null || t > newestTime)
                    {
                        newest = candidates[i];
                        newestTime = t;
                    }
                }
            }

            return newest ?? UserConfigPath;
        }

        public static string GetInstalledExePath()
        {
            if (File.Exists(SystemExePath)) return SystemExePath;
            if (File.Exists(UserExePath)) return UserExePath;
            string[] legacyNames = { "BoardRGBLite.exe", "GigabyteRGBLite.exe" };
            foreach (string d in LegacySystemInstallDirs)
            {
                foreach (string n in legacyNames)
                {
                    string p = Path.Combine(d, n);
                    if (File.Exists(p)) return p;
                }
            }
            foreach (string d in LegacyUserInstallDirs)
            {
                foreach (string n in legacyNames)
                {
                    string p = Path.Combine(d, n);
                    if (File.Exists(p)) return p;
                }
            }
            return "";
        }

        public static bool HasBackgroundInstall()
        {
            if (GetInstalledStartupMode() != StartupInstallMode.None) return true;
            if (File.Exists(SystemExePath) || File.Exists(UserExePath)) return true;
            if (File.Exists(UserShortcutPath) || File.Exists(CommonShortcutPath)) return true;
            foreach (string s in LegacyUserShortcuts) if (File.Exists(s)) return true;
            foreach (string s in LegacyCommonShortcuts) if (File.Exists(s)) return true;
            foreach (string d in LegacySystemInstallDirs) if (Directory.Exists(d)) return true;
            return false;
        }

        public static bool HasAnyStoredData()
        {
            if (HasBackgroundInstall()) return true;
            if (Directory.Exists(SystemInstallDir) || Directory.Exists(SystemConfigDir) || Directory.Exists(UserInstallDir)) return true;
            foreach (string d in LegacySystemConfigDirs) if (Directory.Exists(d)) return true;
            foreach (string d in LegacyUserInstallDirs) if (Directory.Exists(d)) return true;
            return false;
        }

        public static bool NeedsElevationForBackgroundRemove()
        {
            if (GetInstalledStartupMode() == StartupInstallMode.SystemBoot) return true;
            if (Directory.Exists(SystemInstallDir) || File.Exists(CommonShortcutPath)) return true;
            foreach (string d in LegacySystemInstallDirs) if (Directory.Exists(d)) return true;
            foreach (string s in LegacyCommonShortcuts) if (File.Exists(s)) return true;
            return false;
        }

        public static bool NeedsElevationForFullClean()
        {
            if (NeedsElevationForBackgroundRemove() || Directory.Exists(SystemConfigDir)) return true;
            foreach (string d in LegacySystemConfigDirs) if (Directory.Exists(d)) return true;
            return false;
        }

        public static void InstallUserLogonTask(AppConfig cfg)
        {
            Directory.CreateDirectory(UserInstallDir);
            CopySelfIfDifferent(UserExePath);
            cfg.Save(UserConfigPath);

            if (IsAdministrator())
            {
                RemoveDirectoryOrDefer(SystemInstallDir);
                foreach (string d in LegacySystemInstallDirs) RemoveDirectoryOrDefer(d);
                RemoveStartMenuShortcut(true);
            }

            foreach (string t in LegacyTaskNames) DeleteTaskIfExists(t);

            string currentUser = WindowsIdentity.GetCurrent().Name;
            string xml = BuildUserLogonTaskXml(currentUser, UserExePath, UserConfigPath, UserInstallDir);
            RegisterTaskFromXml(TaskName, xml);
            CreateStartMenuShortcut(UserExePath, false);
        }

        public static void InstallSystemBootTask(AppConfig cfg)
        {
            if (!IsAdministrator())
            {
                throw new UnauthorizedAccessException("Bilgisayar açılışında otomatik uygulama için Yönetici izni gerekir.");
            }

            Directory.CreateDirectory(SystemInstallDir);
            CopySelfIfDifferent(SystemExePath);

            Directory.CreateDirectory(SystemConfigDir);
            GrantUsersModifyOnDirectory(SystemConfigDir);
            cfg.Save(SystemConfigPath);

            RemoveFileOrDefer(UserExePath);
            foreach (string d in LegacySystemInstallDirs) RemoveDirectoryOrDefer(d);
            RemoveStartMenuShortcut(false);
            foreach (string s in LegacyCommonShortcuts) RemoveFileQuietly(s);
            foreach (string s in LegacyUserShortcuts) RemoveFileQuietly(s);
            foreach (string t in LegacyTaskNames) DeleteTaskIfExists(t);

            string xml = BuildSystemBootTaskXml(SystemExePath, SystemConfigPath, SystemInstallDir);
            RegisterTaskFromXml(TaskName, xml);
            CreateStartMenuShortcut(SystemExePath, true);
        }

        public static List<string> UninstallBackgroundOnly()
        {
            var report = new List<string>();

            if (TaskExists(TaskName))
            {
                DeleteTaskIfExists(TaskName);
                report.Add("Otomatik başlatma görevi kaldırıldı.");
            }

            foreach (string t in LegacyTaskNames)
            {
                if (TaskExists(t))
                {
                    DeleteTaskIfExists(t);
                    report.Add("Eski başlatma görevi kaldırıldı: " + t);
                }
            }

            if (RemoveStartMenuShortcut(false) || (IsAdministrator() && RemoveStartMenuShortcut(true)))
            {
                report.Add("Başlat Menüsü kısayolu kaldırıldı.");
            }

            if (File.Exists(UserExePath))
            {
                RemoveFileOrDefer(UserExePath);
                report.Add("Kullanıcı arka plan uygulaması kaldırıldı.");
            }

            if (IsAdministrator())
            {
                if (Directory.Exists(SystemInstallDir))
                {
                    RemoveDirectoryOrDefer(SystemInstallDir);
                    report.Add("Sistem arka plan uygulaması kaldırıldı.");
                }
                foreach (string d in LegacySystemInstallDirs)
                {
                    if (Directory.Exists(d) && RemoveDirectoryOrDefer(d))
                    {
                        report.Add("Eski kurulum kaldırıldı: " + d);
                    }
                }
            }

            return report;
        }

        public static List<string> FullUninstall()
        {
            var report = new List<string>();

            if (TaskExists(TaskName))
            {
                DeleteTaskIfExists(TaskName);
                report.Add("Otomatik başlatma görevi silindi.");
            }

            foreach (string t in LegacyTaskNames)
            {
                if (TaskExists(t))
                {
                    DeleteTaskIfExists(t);
                    report.Add("Eski başlatma görevi silindi: " + t);
                }
            }

            if (RemoveStartMenuShortcut(false) || (IsAdministrator() && RemoveStartMenuShortcut(true)))
            {
                report.Add("Başlat Menüsü kısayolu silindi.");
            }

            var dirs = new List<string> { UserInstallDir };
            dirs.AddRange(LegacyUserInstallDirs);

            if (IsAdministrator())
            {
                dirs.Add(SystemInstallDir);
                dirs.Add(SystemConfigDir);
                dirs.AddRange(LegacySystemInstallDirs);
                dirs.AddRange(LegacySystemConfigDirs);
            }

            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                if (RemoveDirectoryOrDefer(dir))
                {
                    report.Add("Temizlendi: " + dir);
                }
            }

            return report;
        }

        public static int RunElevatedSelf(string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = CurrentExePath,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas"
            };

            using (Process p = Process.Start(psi))
            {
                if (p == null) return 1;
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        public static bool RelaunchElevated(string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = CurrentExePath,
                Arguments = arguments ?? "",
                UseShellExecute = true,
                Verb = "runas"
            };

            Process p = Process.Start(psi);
            return p != null;
        }

        private static bool TaskExists(string taskName)
        {
            int comState;
            string xml;
            if (TryQueryTaskCom(taskName, out comState, out xml))
            {
                return comState != 0;
            }
            string outText;
            return RunHidden("schtasks.exe", "/Query /TN \"\\" + taskName + "\"", out outText) == 0;
        }

        private static bool IsCurrentExePath(string filePath)
        {
            try
            {
                return string.Equals(Path.GetFullPath(CurrentExePath), Path.GetFullPath(filePath), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsCurrentExeInside(string dir)
        {
            try
            {
                string fullDir = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
                string fullExe = Path.GetFullPath(CurrentExePath);
                return fullExe.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool RemoveFileOrDefer(string filePath)
        {
            if (!File.Exists(filePath)) return false;

            if (IsCurrentExePath(filePath))
            {
                ScheduleHiddenCmd("/c ping -n 2 127.0.0.1 >nul & del /f /q \"" + filePath + "\"");
                return true;
            }

            try
            {
                File.Delete(filePath);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void RemoveFileQuietly(string filePath)
        {
            try { if (File.Exists(filePath)) File.Delete(filePath); } catch { }
        }

        private static bool RemoveDirectoryOrDefer(string dir)
        {
            if (!Directory.Exists(dir)) return false;

            if (IsCurrentExeInside(dir))
            {
                ScheduleHiddenCmd("/c ping -n 2 127.0.0.1 >nul & rmdir /s /q \"" + dir + "\"");
                return true;
            }

            try
            {
                Directory.Delete(dir, true);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void ScheduleHiddenCmd(string cmdArgs)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = cmdArgs,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
            catch
            {
            }
        }

        private static void CopySelfIfDifferent(string destExe)
        {
            string src = Path.GetFullPath(CurrentExePath);
            string dst = Path.GetFullPath(destExe);
            if (!string.Equals(src, dst, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(src, dst, true);
            }
        }

        private static void GrantUsersModifyOnDirectory(string dirPath)
        {
            try
            {
                var di = new DirectoryInfo(dirPath);
                DirectorySecurity sec = di.GetAccessControl();
                var usersSid = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
                var rule = new FileSystemAccessRule(
                    usersSid,
                    FileSystemRights.Modify,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                    PropagationFlags.None,
                    AccessControlType.Allow);
                sec.AddAccessRule(rule);
                di.SetAccessControl(sec);
            }
            catch
            {
            }
        }

        private static void RegisterTaskFromXml(string taskName, string xml)
        {
            string tmpXml = Path.Combine(Path.GetTempPath(), "BoardRGB_Task_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(tmpXml, xml, Encoding.Unicode);
                string output;
                int code = RunHidden("schtasks.exe", "/Create /TN \"\\" + taskName + "\" /XML \"" + tmpXml + "\" /F", out output);
                if (code != 0)
                {
                    throw new IOException("Görev Zamanlayıcı kaydı başarısız, kod " + code + ": " + output.Trim());
                }
            }
            finally
            {
                try { if (File.Exists(tmpXml)) File.Delete(tmpXml); } catch { }
            }
        }

        private static void DeleteTaskIfExists(string taskName)
        {
            string output;
            RunHidden("schtasks.exe", "/Delete /TN \"\\" + taskName + "\" /F", out output);
        }

        private static void CreateStartMenuShortcut(string targetExe, bool allUsers)
        {
            try
            {
                string lnkPath = allUsers ? CommonShortcutPath : UserShortcutPath;
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(targetExe) });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "BoardRGB - Universal Motherboard RGB Control" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch
            {
            }
        }

        private static bool RemoveStartMenuShortcut(bool allUsers)
        {
            bool removed = false;
            var targets = new List<string> { allUsers ? CommonShortcutPath : UserShortcutPath };
            targets.AddRange(allUsers ? LegacyCommonShortcuts : LegacyUserShortcuts);

            for (int i = 0; i < targets.Count; i++)
            {
                try
                {
                    if (File.Exists(targets[i]))
                    {
                        File.Delete(targets[i]);
                        removed = true;
                    }
                }
                catch
                {
                }
            }
            return removed;
        }

        private static int RunHidden(string fileName, string arguments, out string output)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit(15000);
                output = (stdout + Environment.NewLine + stderr).Trim();
                return p.ExitCode;
            }
        }

        private static string XmlEscape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private static string BuildUserLogonTaskXml(string userName, string exePath, string cfgPath, string workDir)
        {
            string args = "--apply --config \"" + cfgPath + "\"";
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                   "<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                   "  <RegistrationInfo>\r\n" +
                   "    <Description>BoardRGB - Applies saved motherboard RGB lighting on logon and wake from sleep or hibernate.</Description>\r\n" +
                   "    <Author>" + XmlEscape(userName) + "</Author>\r\n" +
                   "  </RegistrationInfo>\r\n" +
                   "  <Triggers>\r\n" +
                   "    <LogonTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "      <UserId>" + XmlEscape(userName) + "</UserId>\r\n" +
                   "    </LogonTrigger>\r\n" +
                   "    <EventTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "      <Subscription>&lt;QueryList&gt;&lt;Query Id=\"0\" Path=\"System\"&gt;&lt;Select Path=\"System\"&gt;*[System[Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>\r\n" +
                   "    </EventTrigger>\r\n" +
                   "    <EventTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "      <Subscription>&lt;QueryList&gt;&lt;Query Id=\"0\" Path=\"System\"&gt;&lt;Select Path=\"System\"&gt;*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=107 or EventID=507)]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>\r\n" +
                   "    </EventTrigger>\r\n" +
                   "  </Triggers>\r\n" +
                   "  <Principals>\r\n" +
                   "    <Principal id=\"Author\">\r\n" +
                   "      <UserId>" + XmlEscape(userName) + "</UserId>\r\n" +
                   "      <LogonType>InteractiveToken</LogonType>\r\n" +
                   "      <RunLevel>LeastPrivilege</RunLevel>\r\n" +
                   "    </Principal>\r\n" +
                   "  </Principals>\r\n" +
                   "  <Settings>\r\n" +
                   "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                   "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                   "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                   "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                   "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                   "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                   "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                   "    <Enabled>true</Enabled>\r\n" +
                   "    <Hidden>true</Hidden>\r\n" +
                   "    <ExecutionTimeLimit>PT1M</ExecutionTimeLimit>\r\n" +
                   "    <Priority>7</Priority>\r\n" +
                   "  </Settings>\r\n" +
                   "  <Actions Context=\"Author\">\r\n" +
                   "    <Exec>\r\n" +
                   "      <Command>" + XmlEscape(exePath) + "</Command>\r\n" +
                   "      <Arguments>" + XmlEscape(args) + "</Arguments>\r\n" +
                   "      <WorkingDirectory>" + XmlEscape(workDir) + "</WorkingDirectory>\r\n" +
                   "    </Exec>\r\n" +
                   "  </Actions>\r\n" +
                   "</Task>";
        }

        private static string BuildSystemBootTaskXml(string exePath, string cfgPath, string workDir)
        {
            string args = "--apply --config \"" + cfgPath + "\"";
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                   "<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                   "  <RegistrationInfo>\r\n" +
                   "    <Description>BoardRGB - Applies saved motherboard RGB lighting on boot, Fast Startup, sleep, hibernate, and Modern Standby wake.</Description>\r\n" +
                   "    <Author>BoardRGB</Author>\r\n" +
                   "  </RegistrationInfo>\r\n" +
                   "  <Triggers>\r\n" +
                   "    <BootTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "    </BootTrigger>\r\n" +
                   "    <EventTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "      <Subscription>&lt;QueryList&gt;&lt;Query Id=\"0\" Path=\"System\"&gt;&lt;Select Path=\"System\"&gt;*[System[Provider[@Name='Microsoft-Windows-Kernel-Boot'] and EventID=27]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>\r\n" +
                   "    </EventTrigger>\r\n" +
                   "    <EventTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "      <Subscription>&lt;QueryList&gt;&lt;Query Id=\"0\" Path=\"System\"&gt;&lt;Select Path=\"System\"&gt;*[System[Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>\r\n" +
                   "    </EventTrigger>\r\n" +
                   "    <EventTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "      <Subscription>&lt;QueryList&gt;&lt;Query Id=\"0\" Path=\"System\"&gt;&lt;Select Path=\"System\"&gt;*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=107 or EventID=507)]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>\r\n" +
                   "    </EventTrigger>\r\n" +
                   "  </Triggers>\r\n" +
                   "  <Principals>\r\n" +
                   "    <Principal id=\"Author\">\r\n" +
                   "      <UserId>S-1-5-18</UserId>\r\n" +
                   "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                   "    </Principal>\r\n" +
                   "  </Principals>\r\n" +
                   "  <Settings>\r\n" +
                   "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                   "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                   "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                   "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                   "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                   "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                   "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                   "    <Enabled>true</Enabled>\r\n" +
                   "    <Hidden>true</Hidden>\r\n" +
                   "    <ExecutionTimeLimit>PT1M</ExecutionTimeLimit>\r\n" +
                   "    <Priority>7</Priority>\r\n" +
                   "  </Settings>\r\n" +
                   "  <Actions Context=\"Author\">\r\n" +
                   "    <Exec>\r\n" +
                   "      <Command>" + XmlEscape(exePath) + "</Command>\r\n" +
                   "      <Arguments>" + XmlEscape(args) + "</Arguments>\r\n" +
                   "      <WorkingDirectory>" + XmlEscape(workDir) + "</WorkingDirectory>\r\n" +
                   "    </Exec>\r\n" +
                   "  </Actions>\r\n" +
                   "</Task>";
        }
    }
}
