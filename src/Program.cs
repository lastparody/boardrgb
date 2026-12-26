using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace BoardRGB
{
    internal static class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static bool _consoleAttached;
        private static readonly List<string> _outputLines = new List<string>();
        private static string _outputFilePath;

        [STAThread]
        private static int Main(string[] args)
        {
            bool openGui = (args == null || args.Length == 0);
            bool applyNow = false;
            bool saveConfig = false;
            bool commitFlash = false;
            bool infoOnly = false;
            bool statusOnly = false;
            bool showHelp = false;
            bool installBoot = false;
            bool installUser = false;
            bool uninstallBackground = false;
            bool uninstallFull = false;
            bool resetDefault = false;

            string explicitConfigPath = null;
            string overrideColor = null;
            int? overrideBrightness = null;
            string overrideMode = null;
            int? overrideSpeed = null;
            int? overrideRetries = null;
            int? overrideDelay = null;
            bool writeLog = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i].Trim().ToLowerInvariant();
                    switch (a)
                    {
                        case "--gui":
                            openGui = true;
                            break;
                        case "--apply":
                        case "--silent":
                            applyNow = true;
                            break;
                        case "--save":
                            saveConfig = true;
                            applyNow = true;
                            break;
                        case "--commit":
                            commitFlash = true;
                            applyNow = true;
                            break;
                        case "--info":
                            infoOnly = true;
                            break;
                        case "--status":
                            statusOnly = true;
                            break;
                        case "-h":
                        case "--help":
                        case "/?":
                            showHelp = true;
                            break;
                        case "--install-boot":
                            installBoot = true;
                            break;
                        case "--install-user":
                            installUser = true;
                            break;
                        case "--uninstall":
                            uninstallBackground = true;
                            break;
                        case "--uninstall-full":
                        case "--purge":
                            uninstallFull = true;
                            break;
                        case "--reset-default":
                            resetDefault = true;
                            break;
                        case "--log":
                            writeLog = true;
                            break;
                        case "--out":
                            if (i + 1 < args.Length) _outputFilePath = args[++i].Trim();
                            break;
                        case "--off":
                            applyNow = true;
                            overrideMode = "off";
                            overrideBrightness = 0;
                            overrideColor = "000000";
                            break;
                        case "--config":
                            if (i + 1 < args.Length) explicitConfigPath = args[++i].Trim();
                            break;
                        case "-c":
                        case "--color":
                            if (i + 1 < args.Length)
                            {
                                overrideColor = args[++i].Trim().TrimStart('#');
                                applyNow = true;
                            }
                            break;
                        case "-b":
                        case "--brightness":
                            if (i + 1 < args.Length)
                            {
                                int b;
                                if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
                                {
                                    overrideBrightness = b;
                                    applyNow = true;
                                }
                            }
                            break;
                        case "-m":
                        case "--mode":
                            if (i + 1 < args.Length)
                            {
                                overrideMode = RgbHelpers.NormalizeMode(args[++i]);
                                applyNow = true;
                            }
                            break;
                        case "-s":
                        case "--speed":
                            if (i + 1 < args.Length)
                            {
                                int sp;
                                if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out sp))
                                {
                                    overrideSpeed = AppConfig.Clamp(sp, 1, 10);
                                    applyNow = true;
                                }
                            }
                            break;
                        case "--retries":
                            if (i + 1 < args.Length)
                            {
                                int r;
                                if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out r))
                                {
                                    overrideRetries = r;
                                }
                            }
                            break;
                        case "--retry-delay":
                            if (i + 1 < args.Length)
                            {
                                int d;
                                if (int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out d))
                                {
                                    overrideDelay = d;
                                }
                            }
                            break;
                    }
                }
            }

            bool hasCliAction = applyNow || infoOnly || statusOnly || showHelp || installBoot || installUser
                || uninstallBackground || uninstallFull || resetDefault;

            if (openGui && !hasCliAction)
            {
                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(explicitConfigPath));
                return 0;
            }

            string cfgPath = SystemIntegration.ResolveActiveConfigPath(explicitConfigPath);
            AppConfig cfg = AppConfig.Load(cfgPath);
            if (overrideColor != null) cfg.ColorHex = overrideColor;
            if (overrideBrightness.HasValue) cfg.Brightness = AppConfig.Clamp(overrideBrightness.Value, 0, 100);
            if (overrideMode != null) cfg.Mode = overrideMode;
            if (overrideSpeed.HasValue) cfg.Speed = overrideSpeed.Value;
            if (overrideRetries.HasValue) cfg.Retries = overrideRetries.Value;
            if (overrideDelay.HasValue) cfg.RetryDelayMs = overrideDelay.Value;
            if (writeLog) cfg.WriteLog = true;

            var logLines = new List<string>();

            try
            {
                if (showHelp)
                {
                    TryAttachParentConsole();
                    PrintHelp();
                    FlushOutputFile();
                    return 0;
                }

                if (statusOnly)
                {
                    TryAttachParentConsole();
                    PrintStructuredStatus(cfg, cfgPath);
                    FlushOutputFile();
                    return 0;
                }

                if (infoOnly)
                {
                    TryAttachParentConsole();
                    List<ControllerInfo> devs = RgbController.ProbeAll();
                    WriteLine("Motherboard     : " + RgbController.GetMotherboardName());
                    WriteLine("Startup Task    : " + SystemIntegration.GetInstalledStartupMode());
                    WriteLine("Dynamic Lighting: " + (RgbController.IsWindowsDynamicLightingEnabled() ? "Enabled" : "Disabled"));
                    WriteLine("Active Config   : " + cfgPath);
                    WriteLine(string.Format("Saved Setting   : #{0} | {1}% | {2} | speed={3}", cfg.ColorHex, cfg.Brightness, cfg.Mode, cfg.Speed));
                    if (devs.Count == 0)
                    {
                        WriteLine("Controller      : Not found");
                        FlushOutputFile();
                        return 1;
                    }
                    foreach (ControllerInfo d in devs)
                    {
                        string line = string.Format(
                            "Controller      : {0} | {1} | {2} | VID=0x{3:X4} PID=0x{4:X4} | FW={5} | ID={6} | Channels={7}",
                            d.VendorDisplayName, d.ProductName, d.ProtocolName, d.Vid, d.Pid, d.FirmwareVersion, d.HardwareIdText, d.ChannelCount);
                        WriteLine(line);
                        logLines.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + line);
                    }
                    FlushLog(cfgPath, logLines, cfg.WriteLog);
                    FlushOutputFile();
                    return 0;
                }

                if (installBoot)
                {
                    TryAttachParentConsole();
                    SystemIntegration.InstallSystemBootTask(cfg);
                    WriteLine("Bilgisayar açılışında otomatik uygulama kuruldu.");
                    try
                    {
                        RgbController.ApplyWithRetry(cfg, logLines, true);
                    }
                    catch (Exception ex)
                    {
                        WriteLine("Uyarı: Görev kuruldu ancak renk anlık uygulanamadı: " + ex.Message);
                    }
                    FlushLog(SystemIntegration.SystemConfigPath, logLines, cfg.WriteLog);
                    FlushOutputFile();
                    return 0;
                }

                if (installUser)
                {
                    TryAttachParentConsole();
                    SystemIntegration.InstallUserLogonTask(cfg);
                    WriteLine("Masaüstü açıldığında otomatik uygulama kuruldu.");
                    try
                    {
                        RgbController.ApplyWithRetry(cfg, logLines, true);
                    }
                    catch (Exception ex)
                    {
                        WriteLine("Uyarı: Görev kuruldu ancak renk anlık uygulanamadı: " + ex.Message);
                    }
                    FlushLog(SystemIntegration.UserConfigPath, logLines, cfg.WriteLog);
                    FlushOutputFile();
                    return 0;
                }

                if (uninstallFull)
                {
                    TryAttachParentConsole();
                    List<string> removed = SystemIntegration.FullUninstall();
                    foreach (string line in removed) WriteLine(line);
                    if (removed.Count == 0)
                    {
                        WriteLine("Temizlenecek kayıtlı kurulum veya ayar bulunamadı.");
                    }
                    FlushOutputFile();
                    return 0;
                }

                if (uninstallBackground)
                {
                    TryAttachParentConsole();
                    List<string> removed = SystemIntegration.UninstallBackgroundOnly();
                    foreach (string line in removed) WriteLine(line);
                    if (removed.Count == 0)
                    {
                        WriteLine("Kaldırılacak otomatik başlatma kurulumu bulunamadı.");
                    }
                    FlushOutputFile();
                    return 0;
                }

                if (resetDefault)
                {
                    TryAttachParentConsole();
                    AppConfig def = AppConfig.CreateDefault();
                    def.Save(cfgPath);
                    WriteLine("Varsayılan ayarlar kaydedildi: #FFFFFF, %65, static, hız 5.");
                    try
                    {
                        RgbController.ApplyWithRetry(def, logLines, true);
                    }
                    catch (Exception ex)
                    {
                        WriteLine("Uyarı: Ayar sıfırlandı ancak donanıma uygulanamadı: " + ex.Message);
                    }
                    FlushLog(cfgPath, logLines, def.WriteLog);
                    FlushOutputFile();
                    return 0;
                }

                RgbController.ApplyWithRetry(cfg, logLines, commitFlash || saveConfig);
                if (saveConfig)
                {
                    cfg.Save(cfgPath);
                    if (!string.IsNullOrEmpty(_outputFilePath) || Console.IsOutputRedirected)
                    {
                        WriteLine(string.Format("Ayarlar uygulandı ve kaydedildi: #{0}, %{1}, {2}, hız {3}.", cfg.ColorHex, cfg.Brightness, cfg.Mode, cfg.Speed));
                    }
                }
                FlushLog(cfgPath, logLines, cfg.WriteLog);
                FlushOutputFile();
                return 0;
            }
            catch (Exception ex)
            {
                WriteLine("Hata: " + ex.Message);
                logLines.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " ERROR: " + ex.Message);
                FlushLog(cfgPath, logLines, true);
                FlushOutputFile();
                return 1;
            }
        }

        private static void PrintStructuredStatus(AppConfig cfg, string cfgPath)
        {
            WriteLine("APP_VERSION=2.0.0");
            WriteLine("MOTHERBOARD=" + RgbController.GetMotherboardName());
            WriteLine("STARTUP_MODE=" + SystemIntegration.GetInstalledStartupMode());
            WriteLine("DYNAMIC_LIGHTING=" + (RgbController.IsWindowsDynamicLightingEnabled() ? "enabled" : "disabled"));
            WriteLine("CONFIG_PATH=" + cfgPath);
            WriteLine("CONFIG_EXISTS=" + (File.Exists(cfgPath) ? "true" : "false"));
            WriteLine("COLOR=" + (cfg.ColorHex ?? "FFFFFF").ToUpperInvariant());
            WriteLine("BRIGHTNESS=" + cfg.Brightness.ToString(CultureInfo.InvariantCulture));
            WriteLine("MODE=" + RgbHelpers.NormalizeMode(cfg.Mode));
            WriteLine("SPEED=" + cfg.Speed.ToString(CultureInfo.InvariantCulture));
            WriteLine("INSTALLED_EXE=" + SystemIntegration.GetInstalledExePath());
            WriteLine("IS_ADMIN=" + (SystemIntegration.IsAdministrator() ? "true" : "false"));

            try
            {
                List<ControllerInfo> devs = RgbController.ProbeAll();
                WriteLine("CONTROLLER_COUNT=" + devs.Count.ToString(CultureInfo.InvariantCulture));
                for (int i = 0; i < devs.Count; i++)
                {
                    ControllerInfo d = devs[i];
                    string pfx = (i == 0) ? "CONTROLLER_" : ("CONTROLLER_" + i + "_");
                    WriteLine(pfx + "VENDOR=" + d.VendorDisplayName);
                    WriteLine(pfx + "PROTOCOL=" + d.ProtocolName);
                    WriteLine(pfx + "NAME=" + d.ProductName);
                    WriteLine(string.Format("{0}VIDPID=0x{1:X4}:0x{2:X4}", pfx, d.Vid, d.Pid));
                    WriteLine(pfx + "FW=" + d.FirmwareVersion);
                    WriteLine(pfx + "HWID=" + d.HardwareIdText);
                    WriteLine(pfx + "MODES=" + string.Join(",", d.GetSupportedModes()));
                }
            }
            catch (Exception ex)
            {
                WriteLine("CONTROLLER_COUNT=0");
                WriteLine("CONTROLLER_ERROR=" + ex.Message);
            }
        }

        private static void TryAttachParentConsole()
        {
            if (Console.IsOutputRedirected)
            {
                try
                {
                    Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
                }
                catch { }
                return;
            }

            if (!_consoleAttached)
            {
                _consoleAttached = AttachConsole(-1);
                if (_consoleAttached)
                {
                    try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
                }
            }
        }

        private static void WriteLine(string text)
        {
            if (text == null) return;
            _outputLines.Add(text);
            if (_consoleAttached || Console.IsOutputRedirected)
            {
                Console.WriteLine(text);
            }
        }

        private static void FlushOutputFile()
        {
            if (string.IsNullOrEmpty(_outputFilePath)) return;

            try
            {
                string dir = Path.GetDirectoryName(_outputFilePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllLines(_outputFilePath, _outputLines.ToArray(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private static void PrintHelp()
        {
            WriteLine("BoardRGB v2.0 - Zero-Driver Universal Motherboard USB RGB Control");
            WriteLine("Supported: Gigabyte, ASUS, ASRock, MSI, Lenovo, HID LampArray");
            WriteLine("Usage: BoardRGB.exe [options]");
            WriteLine("  no arguments         Open GUI window");
            WriteLine("  --apply              Apply saved settings silently");
            WriteLine("  --save               Apply and save settings to active config.ini");
            WriteLine("  --commit             Write to hardware flash/EEPROM where supported");
            WriteLine("  -c, --color RRGGBB   Hex color code, e.g. FFFFFF");
            WriteLine("  -b, --brightness N   Brightness 0-100, e.g. 65");
            WriteLine("  -m, --mode MODE      static | pulse | flash | dflash | cycle | wave | off");
            WriteLine("  -s, --speed 1-10     Effect speed 1-10, default 5");
            WriteLine("  --off                Turn off all motherboard RGB lighting");
            WriteLine("  --config PATH        Custom config.ini path");
            WriteLine("  --info               Show motherboard, controllers, and Dynamic Lighting status");
            WriteLine("  --status             Print machine-readable key=value status");
            WriteLine("  --install-boot       Install boot, Fast Startup, and wake task as Admin");
            WriteLine("  --install-user       Install logon and wake task for current user");
            WriteLine("  --uninstall          Remove auto-start task and background exe, keep settings");
            WriteLine("  --uninstall-full     Remove everything including saved settings");
            WriteLine("  --reset-default      Reset to defaults: #FFFFFF, 65%, static, speed 5");
            WriteLine("  --out PATH           Write command output to UTF-8 file");
            WriteLine("  --log                Write execution log to last-run.log");
        }

        private static void FlushLog(string cfgPath, List<string> lines, bool write)
        {
            if (!write || lines == null || lines.Count == 0) return;

            try
            {
                string dir = !string.IsNullOrEmpty(cfgPath) ? Path.GetDirectoryName(cfgPath) : AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(dir)) dir = AppDomain.CurrentDomain.BaseDirectory;
                Directory.CreateDirectory(dir);
                File.WriteAllLines(Path.Combine(dir, "last-run.log"), lines.ToArray(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }
}
