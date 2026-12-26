using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BoardRGB
{
    // =========================================================================
    // 1. GIGABYTE / AORUS RGB Fusion 2.0 USB HID (ITE IT5702/8297/5711/8950 + GC-USB)
    // =========================================================================
    internal sealed class GigabyteBackend : IVendorRgbBackend
    {
        private const ushort VendorIte = 0x048D;
        private const ushort VendorGigabyte = 0x0414;
        private const ushort UsagePageFusion = 0xFF89;
        private const ushort UsageFusionControl = 0x00CC;
        private const byte ReportId = 0xCC;
        private const int MinReportLength = 64;

        private const byte CmdApply = 0x28;
        private const byte CmdBeat = 0x31;
        private const byte CmdStripBuiltin = 0x32;
        private const byte CmdPersistent = 0x47;
        private const byte CmdLampArray = 0x48;
        private const byte CmdSaveFlash = 0x5E;
        private const byte CmdInitInfo = 0x60;

        private const byte EffectStatic = 0x01;
        private const byte EffectPulse = 0x02;
        private const byte EffectFlash = 0x03;
        private const byte EffectColorCycle = 0x04;
        private const byte EffectDoubleFlash = 0x0F;

        public ControllerVendor Vendor { get { return ControllerVendor.Gigabyte; } }

        public bool Matches(HidDeviceEntry e, string motherboardName)
        {
            if (e.UsagePage != UsagePageFusion || e.Usage != UsageFusionControl) return false;
            if (e.Vid == VendorIte && (e.Pid == 0x5702 || e.Pid == 0x8297 || e.Pid == 0x5711 || e.Pid == 0x8950)) return true;
            if (e.Vid == VendorGigabyte && e.Pid == 0xA100) return true;
            return false;
        }

        public ControllerInfo Probe(HidDeviceEntry entry, string motherboardName)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, false))
            {
                if (dev == null) return null;
                int featLen = Math.Max(MinReportLength, entry.FeatureReportLength);
                return ReadHardwareInfo(dev, entry, featLen, motherboardName);
            }
        }

        public ControllerInfo Apply(HidDeviceEntry entry, string motherboardName, AppConfig cfg, bool commitFlash)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, false))
            {
                if (dev == null)
                {
                    throw new IOException("Gigabyte USB HID kontrolcüsü açılamadı.");
                }

                int featLen = Math.Max(MinReportLength, entry.FeatureReportLength);
                ControllerInfo info = ReadHardwareInfo(dev, entry, featLen, motherboardName);

                if (info.SupportsLampArray)
                {
                    SendSimpleCommand(dev, featLen, CmdLampArray, 0x00, 0x00);
                }

                SendSimpleCommand(dev, featLen, CmdBeat, 0x00, 0x00);
                SendSimpleCommand(dev, featLen, CmdStripBuiltin, 0x00, 0x00);
                Thread.Sleep(50);

                if (entry.Pid == 0xA100)
                {
                    string mode;
                    int bri, spd;
                    byte r, g, b;
                    RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(0), out mode, out bri, out spd, out r, out g, out b);
                    byte eff = MapEffect(mode);
                    byte[] pkt = BuildEffectPacket(-1, entry.Pid, eff, (byte)bri, spd, r, g, b, featLen);
                    if (!dev.SetFeature(pkt))
                    {
                        throw new IOException("GC-USB yazma hatası, Win32=" + Marshal.GetLastWin32Error());
                    }
                    if (!SendSimpleCommand(dev, featLen, CmdApply, 0xFF, 0x00))
                    {
                        throw new IOException("GC-USB uygula komutu başarısız, Win32=" + Marshal.GetLastWin32Error());
                    }
                }
                else
                {
                    int channelCount = (entry.Pid == 0x5711) ? 11 : 8;
                    for (int led = 0; led < channelCount; led++)
                    {
                        string mode;
                        int bri, spd;
                        byte r, g, b;
                        RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(led), out mode, out bri, out spd, out r, out g, out b);
                        byte eff = MapEffect(mode);
                        byte[] pkt = BuildEffectPacket(led, entry.Pid, eff, (byte)bri, spd, r, g, b, featLen);
                        if (!dev.SetFeature(pkt))
                        {
                            throw new IOException("Kanal " + led + " yazma hatası, Win32=" + Marshal.GetLastWin32Error());
                        }
                    }

                    byte applyHigh = (entry.Pid == 0x5711) ? (byte)0x07 : (byte)0x00;
                    if (!SendSimpleCommand(dev, featLen, CmdApply, 0xFF, applyHigh))
                    {
                        throw new IOException("Uygula komutu başarısız, Win32=" + Marshal.GetLastWin32Error());
                    }
                }

                if (commitFlash && info.SupportsPersistentFlash)
                {
                    SendSimpleCommand(dev, featLen, CmdPersistent, 0x01, 0x00);
                    Thread.Sleep(20);
                    SendSimpleCommand(dev, featLen, CmdSaveFlash, 0x00, 0x00);
                }

                return info;
            }
        }

        private static byte MapEffect(string mode)
        {
            switch (mode)
            {
                case "pulse": return EffectPulse;
                case "flash": return EffectFlash;
                case "dflash": return EffectDoubleFlash;
                case "cycle": return EffectColorCycle;
                case "wave": return EffectColorCycle; // Graceful fallback if --mode wave is passed on CLI
                default: return EffectStatic;
            }
        }

        private static ControllerInfo ReadHardwareInfo(HidDeviceHandle dev, HidDeviceEntry entry, int featLen, string mbName)
        {
            if (!SendSimpleCommand(dev, featLen, CmdInitInfo, 0x00, 0x00))
            {
                throw new IOException("Gigabyte donanım sorgusu başarısız, Win32=" + Marshal.GetLastWin32Error());
            }

            byte[] resp = new byte[featLen];
            resp[0] = ReportId;
            if (!dev.GetFeature(resp))
            {
                throw new IOException("Gigabyte donanım yanıtı okunamadı, Win32=" + Marshal.GetLastWin32Error());
            }

            uint fw = BitConverter.ToUInt32(resp, 4);
            uint chipId = BitConverter.ToUInt32(resp, 56);
            string prod = Encoding.ASCII.GetString(resp, 12, 28).TrimEnd('\0').Trim();
            if (string.IsNullOrEmpty(prod))
            {
                prod = entry.Pid == 0xA100 ? "Gigabyte GC-USB" : "Gigabyte RGB Fusion 2.0 USB";
            }

            string proto = "RGB Fusion 2.0 USB";
            if (entry.Pid == 0x5702) proto = "ITE IT5702";
            else if (entry.Pid == 0x8297) proto = "ITE IT8297";
            else if (entry.Pid == 0x5711) proto = "ITE IT5711";
            else if (entry.Pid == 0x8950) proto = "ITE IT8950";
            else if (entry.Pid == 0xA100) proto = "Gigabyte GC-USB";

            return new ControllerInfo
            {
                Vendor = ControllerVendor.Gigabyte,
                VendorDisplayName = "Gigabyte / AORUS",
                ProtocolName = proto,
                Vid = entry.Vid,
                Pid = entry.Pid,
                Path = entry.Path,
                ProductName = prod,
                FirmwareVersion = string.Format("{0}.{1}.{2}.{3}", fw & 0xFF, (fw >> 8) & 0xFF, (fw >> 16) & 0xFF, (fw >> 24) & 0xFF),
                HardwareIdText = string.Format("0x{0:X8}", chipId),
                SupportCmdFlag = resp[11],
                MotherboardName = mbName,
                ChannelCount = entry.Pid == 0xA100 ? 1 : (entry.Pid == 0x5711 ? 11 : 8),
                SupportsHardwareSpeed = true,
                SupportsPersistentFlash = (resp[11] & 0x01) != 0,
                SupportsLampArray = (resp[11] & 0x02) != 0,
                IsCommunityProtocol = false,
                SupportedModes = RgbHelpers.GigabyteModes,
                HeaderGroupsTr = BuildHeaderGroups(entry.Pid, false),
                HeaderGroupsEn = BuildHeaderGroups(entry.Pid, true)
            };
        }

        public static HeaderGroup[] BuildHeaderGroups(ushort pid, bool english)
        {
            string allLabel = english ? "All" : "Tümü";
            if (pid == 0xA100)
            {
                return new[] { new HeaderGroup(allLabel, null) };
            }

            if (pid == 0x5711)
            {
                return new[]
                {
                    new HeaderGroup(allLabel, null),
                    new HeaderGroup(english ? "ARGB_V2_1 — 5V ARGB 1" : "ARGB_V2_1 — 5V ARGB 1", new[] { 5 }),
                    new HeaderGroup(english ? "ARGB_V2_2 — 5V ARGB 2" : "ARGB_V2_2 — 5V ARGB 2", new[] { 6 }),
                    new HeaderGroup(english ? "ARGB_V2_3 — 5V ARGB 3" : "ARGB_V2_3 — 5V ARGB 3", new[] { 7 }),
                    new HeaderGroup(english ? "ARGB_V2_4 — 5V ARGB 4" : "ARGB_V2_4 — 5V ARGB 4", new[] { 8 }),
                    new HeaderGroup(english ? "LED_C — 12V RGB" : "LED_C — 12V RGB", new[] { 1, 4 }),
                    new HeaderGroup(english ? "Motherboard Onboard LED" : "Anakart Dahili LED", new[] { 0, 2, 3, 9, 10 })
                };
            }

            if (pid == 0x8950)
            {
                return new[]
                {
                    new HeaderGroup(allLabel, null),
                    new HeaderGroup("ARGB_V2_1 — 5V ARGB 1", new[] { 2 }),
                    new HeaderGroup("ARGB_V2_2 — 5V ARGB 2", new[] { 3 }),
                    new HeaderGroup(english ? "Other & Onboard Channels" : "Diğer ve Dahili Kanallar", new[] { 0, 1, 4, 5, 6, 7 })
                };
            }

            return new[]
            {
                new HeaderGroup(allLabel, null),
                new HeaderGroup("D_LED1 — 5V ARGB 1", new[] { 5 }),
                new HeaderGroup("D_LED2 — 5V ARGB 2", new[] { 6 }),
                new HeaderGroup("LED_C1 — 12V RGB 1", new[] { 1 }),
                new HeaderGroup("LED_C2 — 12V RGB 2", new[] { 4 }),
                new HeaderGroup("LED_CPU — 12V CPU RGB", new[] { 2 }),
                new HeaderGroup(english ? "Motherboard Onboard LED" : "Anakart Dahili LED", new[] { 0, 3, 7 })
            };
        }

        private static bool SendSimpleCommand(HidDeviceHandle dev, int featLen, byte cmd, byte arg1, byte arg2)
        {
            byte[] buf = new byte[featLen];
            buf[0] = ReportId;
            buf[1] = cmd;
            buf[2] = arg1;
            buf[3] = arg2;
            return dev.SetFeature(buf);
        }

        private static byte[] BuildEffectPacket(int ledIndex, ushort pid, byte effectType, byte maxBrightness, int speedUi, byte r, byte g, byte b, int featureLen)
        {
            byte[] buf = new byte[featureLen];
            buf[0] = ReportId;

            uint zoneMask;
            if (ledIndex < 0)
            {
                buf[1] = 0x20;
                zoneMask = (pid == 0x5711) ? 0x07FFu : 0xFFu;
            }
            else if (ledIndex < 8)
            {
                buf[1] = (byte)(0x20 + ledIndex);
                zoneMask = 1u << ledIndex;
            }
            else
            {
                buf[1] = (byte)(0x90 + (ledIndex - 8));
                zoneMask = 1u << ledIndex;
            }

            buf[2] = (byte)(zoneMask & 0xFF);
            buf[3] = (byte)((zoneMask >> 8) & 0xFF);
            buf[4] = (byte)((zoneMask >> 16) & 0xFF);
            buf[5] = (byte)((zoneMask >> 24) & 0xFF);

            buf[11] = (effectType == EffectDoubleFlash) ? EffectFlash : effectType;
            buf[12] = maxBrightness;
            buf[13] = 0x00;

            // BGR byte order expected by RGB Fusion 2.0 USB firmware
            buf[14] = b;
            buf[15] = g;
            buf[16] = r;
            buf[17] = 0x00;

            // Convert UI speed (1=slowest..10=fastest) to Gigabyte speed (9=slowest..0=fastest)
            int s = 10 - AppConfig.Clamp(speedUi, 1, 10);

            switch (effectType)
            {
                case EffectPulse:
                    {
                        ushort p0 = (ushort)((s <= 6) ? (400 + s * 100) : (1000 + (s - 6) * 200));
                        RgbHelpers.WriteUInt16LE(buf, 22, p0);
                        RgbHelpers.WriteUInt16LE(buf, 24, p0);
                        RgbHelpers.WriteUInt16LE(buf, 26, 200);
                        break;
                    }
                case EffectDoubleFlash:
                    {
                        ushort p2 = (ushort)(s * 200 + 700);
                        RgbHelpers.WriteUInt16LE(buf, 22, 100);
                        RgbHelpers.WriteUInt16LE(buf, 24, 100);
                        RgbHelpers.WriteUInt16LE(buf, 26, p2);
                        buf[31] = 1; // effect_param1
                        buf[32] = 2; // effect_param2: double flash repeat count
                        break;
                    }
                case EffectFlash:
                    {
                        ushort p2 = (ushort)(s * 200 + 700);
                        RgbHelpers.WriteUInt16LE(buf, 22, 100);
                        RgbHelpers.WriteUInt16LE(buf, 24, 100);
                        RgbHelpers.WriteUInt16LE(buf, 26, p2);
                        break;
                    }
                case EffectColorCycle:
                    {
                        ushort p0 = (ushort)((s * 100 + 300) + (s > 8 ? 1300 * (s - 8) : 0));
                        ushort p1 = (ushort)(p0 > 200 ? p0 - 200 : 100);
                        RgbHelpers.WriteUInt16LE(buf, 22, p0);
                        RgbHelpers.WriteUInt16LE(buf, 24, p1);
                        buf[30] = 7; // effect_param0: cycle color count
                        break;
                    }
            }

            return buf;
        }
    }

    // =========================================================================
    // 2. ASUS Aura USB (Mainboard Aura Gen1/Gen2 + Legacy USB Addressable)
    // =========================================================================
    internal sealed class AsusAuraBackend : IVendorRgbBackend
    {
        private const ushort VendorAsus = 0x0B05;
        private const byte ReportId = 0xEC;
        private const int PacketLen = 65;

        private const byte CmdGetFw = 0x82;
        private const byte CmdGetConfig = 0xB0;
        private const byte CmdSelectChInfo = 0x31;
        private const byte CmdReqChInfo = 0xB1;
        private const byte CmdMbEffect = 0x35;
        private const byte CmdMbColor = 0x36;
        private const byte CmdAddrEffect = 0x3B;
        private const byte CmdCommit = 0x3F;

        private const byte ModeOff = 0;
        private const byte ModeStatic = 1;
        private const byte ModeBreathing = 2;
        private const byte ModeFlashing = 3;
        private const byte ModeSpectrumCycle = 4;
        private const byte ModeRainbow = 5;

        private sealed class AuraChannel
        {
            public byte EffectChannel;
            public byte NumLeds;
            public bool IsFixed;
            public string NameTr;
            public string NameEn;
        }

        public ControllerVendor Vendor { get { return ControllerVendor.Asus; } }

        private static bool IsMainboardPid(ushort pid)
        {
            return pid == 0x18F3 || pid == 0x1939 || pid == 0x19AF || pid == 0x1AA6 || pid == 0x1BED;
        }

        private static bool IsAddressablePid(ushort pid)
        {
            return pid == 0x1867 || pid == 0x1872 || pid == 0x18A3 || pid == 0x18A5 || pid == 0x1889;
        }

        public bool Matches(HidDeviceEntry e, string motherboardName)
        {
            if (e.Vid != VendorAsus) return false;
            if (e.Pid == 0x19AF)
            {
                return e.UsagePage == 0xFF72 && e.Usage == 0x00A1;
            }
            return IsMainboardPid(e.Pid) || IsAddressablePid(e.Pid);
        }

        public ControllerInfo Probe(HidDeviceEntry entry, string motherboardName)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, true))
            {
                if (dev == null) return null;
                string fw;
                byte[] cfgTable;
                List<AuraChannel> channels;
                if (!InitAndQuery(dev, entry.Pid, out fw, out cfgTable, out channels))
                {
                    return null;
                }
                return BuildInfo(entry, motherboardName, fw, channels);
            }
        }

        public ControllerInfo Apply(HidDeviceEntry entry, string motherboardName, AppConfig cfg, bool commitFlash)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, true))
            {
                if (dev == null)
                {
                    throw new IOException("ASUS Aura USB kontrolcüsü açılamadı.");
                }

                string fw;
                byte[] cfgTable;
                List<AuraChannel> channels;
                if (!InitAndQuery(dev, entry.Pid, out fw, out cfgTable, out channels))
                {
                    throw new IOException("ASUS Aura yapılandırma tablosu okunamadı.");
                }

                if (IsMainboardPid(entry.Pid))
                {
                    byte[] gen1 = new byte[PacketLen];
                    gen1[0] = ReportId;
                    gen1[1] = 0x52;
                    gen1[2] = 0x53;
                    gen1[3] = 0x00;
                    gen1[4] = 0x01;
                    dev.WriteOutput(gen1, 300);
                    byte[] drain = new byte[PacketLen];
                    dev.ReadInput(drain, 100);
                    Thread.Sleep(50);

                    int startLed = 0;
                    for (int chIdx = 0; chIdx < channels.Count; chIdx++)
                    {
                        AuraChannel ch = channels[chIdx];
                        string mode;
                        int bri, spd;
                        byte r, g, b;
                        RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(chIdx), out mode, out bri, out spd, out r, out g, out b);
                        byte sr, sg, sb;
                        RgbHelpers.ScaleColorByBrightness(r, g, b, bri, out sr, out sg, out sb);
                        byte auraMode = MapMode(mode);

                        SendMainboardEffect(dev, ch.EffectChannel, auraMode, false);
                        if (auraMode != ModeOff && ch.NumLeds > 0)
                        {
                            SendMainboardColor(dev, startLed, ch.NumLeds, sr, sg, sb, false);
                        }
                        if (commitFlash && ch.IsFixed && ch.NumLeds > 0)
                        {
                            SendMainboardEffect(dev, ch.EffectChannel, auraMode, true);
                            if (auraMode != ModeOff)
                            {
                                SendMainboardColor(dev, startLed, ch.NumLeds, sr, sg, sb, true);
                            }
                        }
                        startLed += ch.NumLeds;
                    }

                    if (commitFlash)
                    {
                        byte[] commit = new byte[PacketLen];
                        commit[0] = ReportId;
                        commit[1] = CmdCommit;
                        commit[2] = 0x55;
                        dev.WriteOutput(commit, 300);
                    }
                }
                else
                {
                    for (int chIdx = 0; chIdx < channels.Count; chIdx++)
                    {
                        string mode;
                        int bri, spd;
                        byte r, g, b;
                        RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(chIdx), out mode, out bri, out spd, out r, out g, out b);
                        byte sr, sg, sb;
                        RgbHelpers.ScaleColorByBrightness(r, g, b, bri, out sr, out sg, out sb);

                        byte[] pkt = new byte[PacketLen];
                        pkt[0] = ReportId;
                        pkt[1] = CmdAddrEffect;
                        pkt[2] = (byte)chIdx;
                        pkt[3] = 0x00;
                        pkt[4] = MapMode(mode);
                        pkt[5] = sr;
                        pkt[6] = sg;
                        pkt[7] = sb;
                        if (!dev.WriteOutput(pkt, 300))
                        {
                            throw new IOException("ASUS Aura Addressable yazma hatası.");
                        }
                    }
                }

                return BuildInfo(entry, motherboardName, fw, channels);
            }
        }

        private static byte MapMode(string mode)
        {
            switch (mode)
            {
                case "off": return ModeOff;
                case "pulse": return ModeBreathing;
                case "flash":
                case "dflash": return ModeFlashing;
                case "cycle": return ModeSpectrumCycle;
                case "wave": return ModeRainbow;
                default: return ModeStatic;
            }
        }

        private static bool InitAndQuery(HidDeviceHandle dev, ushort pid, out string fw, out byte[] cfgTable, out List<AuraChannel> channels)
        {
            fw = "";
            cfgTable = new byte[60];
            channels = new List<AuraChannel>();

            byte[] req = new byte[PacketLen];
            byte[] resp = new byte[PacketLen];

            dev.DrainInput(PacketLen, 16);
            req[0] = ReportId;
            req[1] = CmdGetFw;
            if (!dev.WriteOutput(req, 300)) return false;
            if (dev.ReadInput(resp, 500) > 2 && resp[1] == 0x02)
            {
                fw = Encoding.ASCII.GetString(resp, 2, 16).TrimEnd('\0').Trim();
            }

            Array.Clear(req, 0, req.Length);
            Array.Clear(resp, 0, resp.Length);
            dev.DrainInput(PacketLen, 16);
            req[0] = ReportId;
            req[1] = CmdGetConfig;
            if (!dev.WriteOutput(req, 300)) return false;
            int read = dev.ReadInput(resp, 500);
            if (read < 64 || resp[1] != 0x30)
            {
                return false;
            }
            Buffer.BlockCopy(resp, 4, cfgTable, 0, 60);

            int numAddr = cfgTable[0x02];
            if (IsAddressablePid(pid))
            {
                int count = Math.Max(1, Math.Min(numAddr, 8));
                for (int i = 0; i < count; i++)
                {
                    channels.Add(new AuraChannel
                    {
                        EffectChannel = (byte)i,
                        NumLeds = 1,
                        IsFixed = false,
                        NameTr = "ADD_GEN2_" + (i + 1) + " — 5V ARGB " + (i + 1),
                        NameEn = "ADD_GEN2_" + (i + 1) + " — 5V ARGB " + (i + 1)
                    });
                }
                return true;
            }

            int numFixedLeds = cfgTable[0x1B];
            int numRgbHeaders = cfgTable[0x1D];
            if (numFixedLeds < numRgbHeaders) numRgbHeaders = 0;

            var fixedEffCh = new List<byte>();
            int[] argbEffCh = new int[numAddr];
            for (int i = 0; i < argbEffCh.Length; i++) argbEffCh[i] = -1;

            bool gotInfo = false;
            for (byte ch = 0; ch < 16; ch++)
            {
                dev.DrainInput(PacketLen, 8);
                Array.Clear(req, 0, req.Length);
                req[0] = ReportId;
                req[1] = CmdSelectChInfo;
                req[2] = ch;
                dev.WriteOutput(req, 200);

                Array.Clear(req, 0, req.Length);
                req[0] = ReportId;
                req[1] = CmdReqChInfo;
                dev.WriteOutput(req, 200);

                Array.Clear(resp, 0, resp.Length);
                int rlen = dev.ReadInput(resp, 250);
                if (rlen <= 4 || resp[1] != CmdSelectChInfo || resp[2] != ch || resp[3] == 0x00)
                {
                    break;
                }
                gotInfo = true;
                byte ctype = (byte)(resp[3] & 0xF0);
                byte cidx = (byte)(resp[3] & 0x0F);
                if (ctype == 0x10) fixedEffCh.Add(ch);
                else if (ctype == 0x20 && cidx < numAddr) argbEffCh[cidx] = ch;
            }

            bool useInfo = gotInfo && (numFixedLeds == 0 || fixedEffCh.Count > 0);
            for (int i = 0; i < argbEffCh.Length; i++)
            {
                if (argbEffCh[i] < 0) useInfo = false;
            }

            bool argbFromZero = fw.StartsWith("AULA3-AR32", StringComparison.OrdinalIgnoreCase);
            byte fallbackCh = 0;

            if (numFixedLeds > 0)
            {
                byte mainEff = useInfo ? fixedEffCh[0] : (argbFromZero ? (byte)numAddr : fallbackCh++);
                channels.Add(new AuraChannel
                {
                    EffectChannel = mainEff,
                    NumLeds = (byte)Math.Min(numFixedLeds, 18),
                    IsFixed = true,
                    NameTr = numRgbHeaders > 0 ? "Anakart Dahili ve 12V RGB" : "Anakart Dahili LED",
                    NameEn = numRgbHeaders > 0 ? "Motherboard Onboard & 12V RGB" : "Motherboard Onboard LED"
                });
            }

            for (int i = 0; i < numAddr; i++)
            {
                byte aEff = useInfo ? (byte)argbEffCh[i] : fallbackCh++;
                channels.Add(new AuraChannel
                {
                    EffectChannel = aEff,
                    NumLeds = 1,
                    IsFixed = false,
                    NameTr = "ADD_GEN2_" + (i + 1) + " — 5V ARGB " + (i + 1),
                    NameEn = "ADD_GEN2_" + (i + 1) + " — 5V ARGB " + (i + 1)
                });
            }

            return channels.Count > 0;
        }

        private static void SendMainboardEffect(HidDeviceHandle dev, byte effectChannel, byte auraMode, bool shutdown)
        {
            byte[] pkt = new byte[PacketLen];
            pkt[0] = ReportId;
            pkt[1] = CmdMbEffect;
            pkt[2] = effectChannel;
            pkt[3] = 0x00;
            pkt[4] = shutdown ? (byte)0x01 : (byte)0x00;
            pkt[5] = auraMode;
            dev.WriteOutput(pkt, 300);
        }

        private static void SendMainboardColor(HidDeviceHandle dev, int startLed, int ledCount, byte r, byte g, byte b, bool shutdown)
        {
            if (startLed >= 19 || ledCount <= 0) return;
            int count = Math.Min(ledCount, 19 - startLed);
            ushort mask = (ushort)(((1 << count) - 1) << startLed);
            byte[] pkt = new byte[PacketLen];
            pkt[0] = ReportId;
            pkt[1] = CmdMbColor;
            pkt[2] = (byte)(mask >> 8);
            pkt[3] = (byte)(mask & 0xFF);
            pkt[4] = shutdown ? (byte)0x01 : (byte)0x00;
            for (int i = 0; i < count; i++)
            {
                int off = 5 + (startLed + i) * 3;
                if (off + 2 < pkt.Length)
                {
                    pkt[off] = r;
                    pkt[off + 1] = g;
                    pkt[off + 2] = b;
                }
            }
            dev.WriteOutput(pkt, 300);
        }

        private static ControllerInfo BuildInfo(HidDeviceEntry entry, string mbName, string fw, List<AuraChannel> channels)
        {
            var tr = new List<HeaderGroup> { new HeaderGroup("Tümü", null) };
            var en = new List<HeaderGroup> { new HeaderGroup("All", null) };
            for (int i = 0; i < channels.Count; i++)
            {
                tr.Add(new HeaderGroup(channels[i].NameTr, new[] { i }));
                en.Add(new HeaderGroup(channels[i].NameEn, new[] { i }));
            }

            string prod = !string.IsNullOrEmpty(entry.Product) ? entry.Product : "ASUS AURA LED Controller";
            return new ControllerInfo
            {
                Vendor = ControllerVendor.Asus,
                VendorDisplayName = "ASUS Aura",
                ProtocolName = IsMainboardPid(entry.Pid) ? "Aura USB Mainboard" : "Aura USB Addressable",
                Vid = entry.Vid,
                Pid = entry.Pid,
                Path = entry.Path,
                ProductName = prod,
                FirmwareVersion = string.IsNullOrEmpty(fw) ? "USB HID" : fw,
                HardwareIdText = string.IsNullOrEmpty(entry.SerialNumber) ? string.Format("0x{0:X4}", entry.Pid) : entry.SerialNumber,
                MotherboardName = mbName,
                ChannelCount = channels.Count,
                SupportsHardwareSpeed = false,
                SupportsPersistentFlash = IsMainboardPid(entry.Pid),
                SupportsLampArray = false,
                IsCommunityProtocol = true,
                SupportedModes = RgbHelpers.WaveVendorModes,
                HeaderGroupsTr = tr.ToArray(),
                HeaderGroupsEn = en.ToArray()
            };
        }
    }

    // =========================================================================
    // 3. ASRock Polychrome USB HID (0x26CE:0x01A2, 0x01A6)
    // =========================================================================
    internal sealed class ASRockPolychromeBackend : IVendorRgbBackend
    {
        private const ushort VendorASRock = 0x26CE;
        private const int PacketLen = 65;

        private const byte CmdSetZone = 0x10;
        private const byte CmdCommit = 0x12;
        private const byte CmdReadHeader = 0x14;
        private const byte CfgLedCount = 0x02;
        private const byte CfgRgSwap = 0x03;

        private const byte ModeOff = 0x00;
        private const byte ModeStatic = 0x01;
        private const byte ModeBreathing = 0x02;
        private const byte ModeStrobe = 0x03;
        private const byte ModeSpectrumCycle = 0x04;
        private const byte ModeRainbow = 0x0E;

        private static readonly string[] ZoneNamesTr =
        {
            "RGB_LED1 — 12V RGB 1",
            "RGB_LED2 — 12V RGB 2",
            "ADDR_LED1 — 5V ARGB 1",
            "ADDR_LED2 — 5V ARGB 2",
            "PCH Yonga Seti LED",
            "G/Ç Kapağı LED",
            "Anakart Dahili LED",
            "ADDR_LED3 / Ses LED"
        };

        private static readonly string[] ZoneNamesEn =
        {
            "RGB_LED1 — 12V RGB 1",
            "RGB_LED2 — 12V RGB 2",
            "ADDR_LED1 — 5V ARGB 1",
            "ADDR_LED2 — 5V ARGB 2",
            "PCH Chipset LED",
            "IO Cover LED",
            "Motherboard Onboard LED",
            "ADDR_LED3 / Audio LED"
        };

        private sealed class ASRockZone
        {
            public int ZoneType;
            public bool RgSwap;
        }

        public ControllerVendor Vendor { get { return ControllerVendor.ASRock; } }

        public bool Matches(HidDeviceEntry e, string motherboardName)
        {
            return e.Vid == VendorASRock && (e.Pid == 0x01A2 || e.Pid == 0x01A6);
        }

        public ControllerInfo Probe(HidDeviceEntry entry, string motherboardName)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, true))
            {
                if (dev == null) return null;
                List<ASRockZone> zones = ReadZones(dev);
                if (zones.Count == 0) return null;
                return BuildInfo(entry, motherboardName, zones);
            }
        }

        public ControllerInfo Apply(HidDeviceEntry entry, string motherboardName, AppConfig cfg, bool commitFlash)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, true))
            {
                if (dev == null)
                {
                    throw new IOException("ASRock Polychrome USB kontrolcüsü açılamadı.");
                }

                List<ASRockZone> zones = ReadZones(dev);
                if (zones.Count == 0)
                {
                    throw new IOException("ASRock Polychrome aktif LED bölgesi bulunamadı.");
                }

                byte[] ack = new byte[PacketLen];
                for (int i = 0; i < zones.Count; i++)
                {
                    ASRockZone z = zones[i];
                    string mode;
                    int bri, spd;
                    byte r, g, b;
                    RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(z.ZoneType), out mode, out bri, out spd, out r, out g, out b);
                    byte sr, sg, sb;
                    RgbHelpers.ScaleColorByBrightness(r, g, b, bri, out sr, out sg, out sb);

                    byte asrockSpeed = (byte)AppConfig.Clamp(255 - ((spd - 1) * 28), 0, 255);

                    byte[] pkt = new byte[PacketLen];
                    pkt[0] = 0x00;
                    pkt[1] = CmdSetZone;
                    pkt[3] = (byte)z.ZoneType;
                    pkt[4] = MapMode(mode);
                    if (z.RgSwap)
                    {
                        pkt[5] = sr;
                        pkt[6] = sg;
                    }
                    else
                    {
                        pkt[5] = sg;
                        pkt[6] = sr;
                    }
                    pkt[7] = sb;
                    pkt[8] = asrockSpeed;
                    pkt[9] = 0xFF;
                    pkt[16] = 0x00;

                    if (!dev.WriteOutput(pkt, 300))
                    {
                        throw new IOException("ASRock Polychrome yazma hatası, bölge " + z.ZoneType);
                    }
                    dev.ReadInput(ack, 250);
                }

                if (commitFlash)
                {
                    byte[] commit = new byte[PacketLen];
                    commit[0] = 0x00;
                    commit[1] = CmdCommit;
                    dev.WriteOutput(commit, 300);
                    dev.ReadInput(ack, 250);
                }

                return BuildInfo(entry, motherboardName, zones);
            }
        }

        private static byte MapMode(string mode)
        {
            switch (mode)
            {
                case "off": return ModeOff;
                case "pulse": return ModeBreathing;
                case "flash":
                case "dflash": return ModeStrobe;
                case "cycle": return ModeSpectrumCycle;
                case "wave": return ModeRainbow;
                default: return ModeStatic;
            }
        }

        private static List<ASRockZone> ReadZones(HidDeviceHandle dev)
        {
            var zones = new List<ASRockZone>();
            byte[] counts = ReadHeaderTable(dev, CfgLedCount);
            byte[] rgBuf = ReadHeaderTable(dev, CfgRgSwap);
            byte[] hdrBuf = ReadHeaderTable(dev, 0x01);
            if (counts == null || rgBuf == null || hdrBuf == null) return zones;

            byte rgMask = rgBuf[4];
            byte availMask = hdrBuf[4];

            for (int z = 0; z < 8; z++)
            {
                byte cnt = counts[4 + z];
                bool available = ((availMask >> z) & 1) != 0;
                if (cnt == 0x1E || !available) continue;
                zones.Add(new ASRockZone
                {
                    ZoneType = z,
                    RgSwap = ((rgMask >> z) & 1) != 0
                });
            }

            return zones;
        }

        private static byte[] ReadHeaderTable(HidDeviceHandle dev, byte cfgId)
        {
            byte[] req = new byte[PacketLen];
            byte[] resp = new byte[PacketLen];
            req[0] = 0x00;
            req[1] = CmdReadHeader;
            req[3] = cfgId;
            if (!dev.WriteOutput(req, 300)) return null;
            int n = dev.ReadInput(resp, 400);
            return n >= 12 ? resp : null;
        }

        private static ControllerInfo BuildInfo(HidDeviceEntry entry, string mbName, List<ASRockZone> zones)
        {
            var tr = new List<HeaderGroup> { new HeaderGroup("Tümü", null) };
            var en = new List<HeaderGroup> { new HeaderGroup("All", null) };
            for (int i = 0; i < zones.Count; i++)
            {
                int z = zones[i].ZoneType;
                tr.Add(new HeaderGroup(ZoneNamesTr[z], new[] { z }));
                en.Add(new HeaderGroup(ZoneNamesEn[z], new[] { z }));
            }

            return new ControllerInfo
            {
                Vendor = ControllerVendor.ASRock,
                VendorDisplayName = "ASRock Polychrome",
                ProtocolName = entry.Pid == 0x01A6 ? "DeskMini ARGB USB" : "Polychrome USB HID",
                Vid = entry.Vid,
                Pid = entry.Pid,
                Path = entry.Path,
                ProductName = !string.IsNullOrEmpty(entry.Product) ? entry.Product : "ASRock Polychrome USB",
                FirmwareVersion = string.Format("HID v{0:X4}", entry.VersionNumber),
                HardwareIdText = string.IsNullOrEmpty(entry.SerialNumber) ? string.Format("0x{0:X4}", entry.Pid) : entry.SerialNumber,
                MotherboardName = mbName,
                ChannelCount = zones.Count,
                SupportsHardwareSpeed = true,
                SupportsPersistentFlash = true,
                SupportsLampArray = false,
                IsCommunityProtocol = true,
                SupportedModes = RgbHelpers.WaveVendorModes,
                HeaderGroupsTr = tr.ToArray(),
                HeaderGroupsEn = en.ToArray()
            };
        }
    }

    // =========================================================================
    // 4. MSI Mystic Light USB HID (Tested PID Allowlist + Exact Packet Length Guard)
    // =========================================================================
    internal sealed class MsiMysticLightBackend : IVendorRgbBackend
    {
        private const ushort VendorMsi = 0x1462;
        private const ushort VendorMsiCommon = 0x0DB0;
        private const ushort PidMsiCommon = 0x0076;

        private static readonly HashSet<ushort> TestedPids = new HashSet<ushort>(new ushort[]
        {
            0x1720, 0x7B12, 0x7B16, 0x7B17, 0x7B18, 0x7B50, 0x7B85, 0x7B92, 0x7B93, 0x7C02,
            0x7C34, 0x7C35, 0x7C36, 0x7C37, 0x7C56, 0x7C59, 0x7C60, 0x7C67, 0x7C71, 0x7C73,
            0x7C75, 0x7C76, 0x7C77, 0x7C79, 0x7C80, 0x7C81, 0x7C82, 0x7C83, 0x7C84, 0x7C86,
            0x7C87, 0x7C90, 0x7C91, 0x7C92, 0x7C94, 0x7C95, 0x7C98, 0x7D03, 0x7D04, 0x7D06,
            0x7D07, 0x7D08, 0x7D09, 0x7D13, 0x7D14, 0x7D15, 0x7D17, 0x7D18, 0x7D19, 0x7D20,
            0x7D25, 0x7D27, 0x7D28, 0x7D29, 0x7D30, 0x7D31, 0x7D32, 0x7D33, 0x7D36, 0x7D37,
            0x7D38, 0x7D40, 0x7D41, 0x7D42, 0x7D43, 0x7D46, 0x7D50, 0x7D51, 0x7D52, 0x7D53,
            0x7D54, 0x7D59, 0x7D67, 0x7D69, 0x7D70, 0x7D73, 0x7D74, 0x7D75, 0x7D76, 0x7D77,
            0x7D78, 0x7D86, 0x7D88, 0x7D89, 0x7D90, 0x7D91, 0x7D93, 0x7D96, 0x7D97, 0x7D98,
            0x7D99, 0x7E01, 0x7E03, 0x7E06, 0x7E07, 0x7E09, 0x7E10, 0x7E12, 0x7E16, 0x7E20,
            0x7E24, 0x7E26, 0x7E27, 0x7E30, 0x7E32, 0x7E34, 0x7E49, 0x7E59, 0x7E66, 0x7E70,
            0x7E76, 0x7E80, 0x7E81, 0x7E86, 0xB926
        });

        private static readonly string[] Tested761BoardCodes =
        {
            "MS-7E51", "MS-7E61", "MS-7E79", "MS-7E47", "MS-7E80", "MS-7E81", "MS-7E49",
            "MS-7E34", "MS-7E70", "MS-7E59", "MS-7E56", "MS-7E66", "MS-7E50", "MS-7E62",
            "MS-7E71", "MS-7E32", "MS-7E53", "MS-7E20", "MS-7E86", "MS-7E75", "MS-7E84",
            "MS-7E78", "MS-7E83", "MS-7E76", "MS-7E82", "MS-7E97", "MS-7E87", "MS-7E57",
            "MS-7E85", "MS-7E89", "MS-7E41", "MS-7C91"
        };

        private enum MsiProtocolKind { None, Packet112, Packet162, Packet185, Packet761 }

        public ControllerVendor Vendor { get { return ControllerVendor.Msi; } }

        public bool Matches(HidDeviceEntry e, string motherboardName)
        {
            if (e.Vid == VendorMsi && TestedPids.Contains(e.Pid))
            {
                return e.UsagePage == 0x0001 && e.Usage == 0x0000;
            }
            if (e.Vid == VendorMsiCommon && e.Pid == PidMsiCommon)
            {
                return (e.UsagePage == 0x0001 && e.Usage == 0x0000)
                    || (e.UsagePage == 0xFF00 && e.Usage == 0x0001);
            }
            return false;
        }

        public ControllerInfo Probe(HidDeviceEntry entry, string motherboardName)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, true))
            {
                if (dev == null) return null;
                MsiProtocolKind kind;
                string fw;
                ushort effectivePid;
                if (!DetectSafeProtocol(dev, entry, motherboardName, out kind, out fw, out effectivePid))
                {
                    return null;
                }
                return BuildInfo(entry, motherboardName, kind, fw, effectivePid);
            }
        }

        public ControllerInfo Apply(HidDeviceEntry entry, string motherboardName, AppConfig cfg, bool commitFlash)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, true))
            {
                if (dev == null)
                {
                    throw new IOException("MSI Mystic Light USB kontrolcüsü açılamadı.");
                }

                MsiProtocolKind kind;
                string fw;
                ushort effectivePid;
                if (!DetectSafeProtocol(dev, entry, motherboardName, out kind, out fw, out effectivePid))
                {
                    throw new IOException("MSI Mystic Light güvenlik doğrulamasından geçemedi; desteklenmeyen paket boyutu veya eski firmware.");
                }

                if (kind == MsiProtocolKind.Packet185)
                {
                    ApplyClassicPacket(dev, 185, effectivePid >= 0x7D03, cfg, commitFlash);
                }
                else if (kind == MsiProtocolKind.Packet162)
                {
                    ApplyClassicPacket(dev, 162, false, cfg, commitFlash);
                }
                else if (kind == MsiProtocolKind.Packet112)
                {
                    ApplyClassicPacket(dev, 112, false, cfg, commitFlash);
                }
                else if (kind == MsiProtocolKind.Packet761)
                {
                    Apply761HardwareMode(dev, cfg, commitFlash);
                }

                return BuildInfo(entry, motherboardName, kind, fw, effectivePid);
            }
        }

        private static bool DetectSafeProtocol(HidDeviceHandle dev, HidDeviceEntry entry, string mbName, out MsiProtocolKind kind, out string fw, out ushort effectivePid)
        {
            kind = MsiProtocolKind.None;
            fw = "Mystic Light USB";
            effectivePid = entry.Pid;

            if (entry.Pid == PidMsiCommon && !string.IsNullOrEmpty(entry.SerialNumber) && entry.SerialNumber.Length >= 4)
            {
                ushort parsed;
                if (ushort.TryParse(entry.SerialNumber.Substring(0, 4), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out parsed))
                {
                    effectivePid = parsed;
                }
            }

            int featLen = entry.FeatureReportLength;
            if (featLen == 185 || featLen == 162 || featLen == 112)
            {
                byte[] probe = new byte[featLen];
                probe[0] = 0x52;
                if (dev.GetFeature(probe))
                {
                    byte apromVal;
                    string apStr;
                    if (TryReadClassicFw(dev, out apromVal, out apStr))
                    {
                        fw = apStr;
                        if (effectivePid == 0x7C56 && apromVal < 6)
                        {
                            return false;
                        }
                    }

                    if (featLen == 185) kind = MsiProtocolKind.Packet185;
                    else if (featLen == 162) kind = MsiProtocolKind.Packet162;
                    else kind = MsiProtocolKind.Packet112;
                    return true;
                }
            }

            if (IsTested761Board(mbName) && featLen >= 290)
            {
                byte[] readEnable = new byte[290];
                readEnable[0] = 0x50;
                if (dev.GetFeature(readEnable))
                {
                    kind = MsiProtocolKind.Packet761;
                    fw = "Mystic Light Gen2 761B";
                    return true;
                }
            }

            return false;
        }

        private static bool IsTested761Board(string mbName)
        {
            if (string.IsNullOrEmpty(mbName)) return false;
            for (int i = 0; i < Tested761BoardCodes.Length; i++)
            {
                if (mbName.IndexOf(Tested761BoardCodes[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryReadClassicFw(HidDeviceHandle dev, out byte apromVal, out string fwText)
        {
            apromVal = 0;
            fwText = "Mystic Light USB";
            try
            {
                byte[] req = new byte[64];
                byte[] resp = new byte[64];
                req[0] = 0x01;
                req[1] = 0xB0;
                for (int i = 2; i < 64; i++) req[i] = 0xCC;

                if (!dev.WriteOutput(req, 200)) return false;
                if (dev.ReadInput(resp, 300) < 3) return false;
                apromVal = resp[2];
                int hi = apromVal >> 4;
                int lo = apromVal & 0x0F;
                fwText = "APROM " + hi + "." + lo;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void ApplyClassicPacket(HidDeviceHandle dev, int packetSize, bool mixedMode, AppConfig cfg, bool commitFlash)
        {
            byte[] current = new byte[packetSize];
            current[0] = 0x52;
            if (!dev.GetFeature(current))
            {
                throw new IOException("MSI mevcut RGB yapılandırması okunamadı.");
            }

            byte[] updated = new byte[packetSize];
            Buffer.BlockCopy(current, 0, updated, 0, packetSize);
            updated[0] = 0x52;

            if (packetSize == 185)
            {
                WriteMsiZone(updated, 1, cfg.GetZoneSetting(0), false);
                WriteMsiZone(updated, mixedMode ? 134 : 174, cfg.GetZoneSetting(1), false);
                WriteMsiZone(updated, 31, cfg.GetZoneSetting(2), false);
                WriteMsiZone(updated, 42, cfg.GetZoneSetting(3), false);
                WriteMsiZone(updated, 11, cfg.GetZoneSetting(4), false);
                WriteMsiZone(updated, 21, cfg.GetZoneSetting(4), false);
                WriteMsiZone(updated, 74, cfg.GetZoneSetting(4), true);
                for (int ob = 0; ob < 9; ob++)
                {
                    int off = 84 + ob * 10;
                    if (mixedMode && off == 134) continue;
                    WriteMsiZone(updated, off, cfg.GetZoneSetting(4), false);
                }
            }
            else if (packetSize == 162)
            {
                WriteMsiZone(updated, 1, cfg.GetZoneSetting(0), false);
                WriteMsiZone(updated, 151, cfg.GetZoneSetting(1), false);
                WriteMsiZone(updated, 11, cfg.GetZoneSetting(2), false);
                WriteMsiZone(updated, 41, cfg.GetZoneSetting(4), true);
                for (int ob = 0; ob < 10; ob++)
                {
                    WriteMsiZone(updated, 51 + ob * 10, cfg.GetZoneSetting(4), false);
                }
            }
            else
            {
                WriteMsiZone(updated, 1, cfg.GetZoneSetting(0), false);
                WriteMsiZone(updated, 11, cfg.GetZoneSetting(2), false);
                WriteMsiZone(updated, 41, cfg.GetZoneSetting(4), true);
                for (int ob = 0; ob < 6; ob++)
                {
                    WriteMsiZone(updated, 51 + ob * 10, cfg.GetZoneSetting(4), false);
                }
            }

            byte saveByte = commitFlash ? (byte)1 : (byte)0;
            if (packetSize == 185)
            {
                current[packetSize - 1] = saveByte;
                dev.SetFeature(current);
            }

            updated[packetSize - 1] = saveByte;
            if (!dev.SetFeature(updated))
            {
                throw new IOException("MSI yazma hatası, Win32=" + Marshal.GetLastWin32Error());
            }
        }

        private static void WriteMsiZone(byte[] pkt, int offset, ZoneSetting zs, bool isOnboardMaster)
        {
            if (offset + 9 >= pkt.Length) return;

            string mode;
            int bri, spd;
            byte r, g, b;
            RgbHelpers.ResolveZoneSetting(zs, out mode, out bri, out spd, out r, out g, out b);

            byte msiMode = MapClassicMode(mode);
            int msiBri = AppConfig.Clamp((bri + 5) / 10, 0, 10);
            int msiSpd = spd <= 3 ? 0 : (spd <= 7 ? 1 : 2);
            bool rainbow = (mode == "wave" || mode == "cycle");

            pkt[offset + 0] = msiMode;
            pkt[offset + 1] = r;
            pkt[offset + 2] = g;
            pkt[offset + 3] = b;
            byte sbFlags = (byte)(((msiBri << 2) & 0x7C) | (msiSpd & 0x03));
            if (isOnboardMaster && msiMode > 5)
            {
                sbFlags |= 0x80;
            }
            pkt[offset + 4] = sbFlags;
            pkt[offset + 5] = r;
            pkt[offset + 6] = g;
            pkt[offset + 7] = b;

            byte cFlags = rainbow ? (byte)0x00 : (byte)0x80;
            if (isOnboardMaster)
            {
                cFlags |= 0x01;
            }
            pkt[offset + 8] = cFlags;
        }

        private static byte MapClassicMode(string mode)
        {
            switch (mode)
            {
                case "off": return 0;
                case "pulse": return 2;
                case "flash": return 3;
                case "dflash": return 4;
                case "cycle": return 22;
                case "wave": return 25;
                default: return 1;
            }
        }

        private static void Apply761HardwareMode(HidDeviceHandle dev, AppConfig cfg, bool commitFlash)
        {
            byte[] setup = new byte[290];
            setup[0] = 0x50;
            if (!dev.GetFeature(setup))
            {
                throw new IOException("MSI 761B yapılandırma tablosu okunamadı.");
            }
            setup[0] = 0x50;

            int[] rows = { 0, 1, 2, 3, 4, 6, 9 };
            int[] uiCh = { 0, 1, 2, 3, 4, 4, 5 };

            for (int i = 0; i < rows.Length; i++)
            {
                int rowBase = rows[i] * 16;
                string mode;
                int bri, spd;
                byte r, g, b;
                RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(uiCh[i]), out mode, out bri, out spd, out r, out g, out b);

                byte hwMode;
                switch (mode)
                {
                    case "off": hwMode = 0x00; break;
                    case "pulse": hwMode = 0x04; break;
                    case "flash":
                    case "dflash": hwMode = 0x06; break;
                    case "cycle":
                    case "wave": hwMode = 0x01; break;
                    default: hwMode = 0x02; break;
                }

                int bri5 = AppConfig.Clamp((bri + 10) / 20, 0, 5);
                int spd2 = spd <= 3 ? 0 : (spd <= 7 ? 1 : 2);
                byte userFlag = (mode == "cycle" || mode == "wave") ? (byte)0x00 : (byte)0x20;
                byte opt2 = (byte)(userFlag | ((bri5 & 0x07) << 2) | (spd2 & 0x03));

                setup[rowBase + 1] = hwMode;
                setup[rowBase + 2] = r;
                setup[rowBase + 3] = g;
                setup[rowBase + 4] = b;
                setup[rowBase + 5] = r;
                setup[rowBase + 6] = g;
                setup[rowBase + 7] = b;
                setup[rowBase + 14] = 0x00;
                setup[rowBase + 15] = opt2;
            }

            setup[289] = commitFlash ? (byte)0x01 : (byte)0x00;
            if (!dev.SetFeature(setup))
            {
                throw new IOException("MSI 761B yazma hatası, Win32=" + Marshal.GetLastWin32Error());
            }
        }

        private static ControllerInfo BuildInfo(HidDeviceEntry entry, string mbName, MsiProtocolKind kind, string fw, ushort effectivePid)
        {
            HeaderGroup[] tr;
            HeaderGroup[] en;
            int chCount;

            if (kind == MsiProtocolKind.Packet761)
            {
                chCount = 6;
                tr = new[]
                {
                    new HeaderGroup("Tümü", null),
                    new HeaderGroup("JARGB_V2_1 — 5V ARGB 1", new[] { 0 }),
                    new HeaderGroup("JARGB_V2_2 — 5V ARGB 2", new[] { 1 }),
                    new HeaderGroup("JARGB_V2_3 — 5V ARGB 3", new[] { 2 }),
                    new HeaderGroup("JAF — Fan ARGB", new[] { 3 }),
                    new HeaderGroup("JRGB1 — 12V RGB", new[] { 5 }),
                    new HeaderGroup("Anakart Dahili LED", new[] { 4 })
                };
                en = new[]
                {
                    new HeaderGroup("All", null),
                    new HeaderGroup("JARGB_V2_1 — 5V ARGB 1", new[] { 0 }),
                    new HeaderGroup("JARGB_V2_2 — 5V ARGB 2", new[] { 1 }),
                    new HeaderGroup("JARGB_V2_3 — 5V ARGB 3", new[] { 2 }),
                    new HeaderGroup("JAF — Fan ARGB", new[] { 3 }),
                    new HeaderGroup("JRGB1 — 12V RGB", new[] { 5 }),
                    new HeaderGroup("Motherboard Onboard LED", new[] { 4 })
                };
            }
            else
            {
                chCount = 5;
                tr = new[]
                {
                    new HeaderGroup("Tümü", null),
                    new HeaderGroup("JRAINBOW1 — 5V ARGB 1", new[] { 2 }),
                    new HeaderGroup("JRAINBOW2 — 5V ARGB 2", new[] { 3 }),
                    new HeaderGroup("JRGB1 — 12V RGB 1", new[] { 0 }),
                    new HeaderGroup("JRGB2 — 12V RGB 2", new[] { 1 }),
                    new HeaderGroup("Anakart Dahili LED", new[] { 4 })
                };
                en = new[]
                {
                    new HeaderGroup("All", null),
                    new HeaderGroup("JRAINBOW1 — 5V ARGB 1", new[] { 2 }),
                    new HeaderGroup("JRAINBOW2 — 5V ARGB 2", new[] { 3 }),
                    new HeaderGroup("JRGB1 — 12V RGB 1", new[] { 0 }),
                    new HeaderGroup("JRGB2 — 12V RGB 2", new[] { 1 }),
                    new HeaderGroup("Motherboard Onboard LED", new[] { 4 })
                };
            }

            string proto = "Mystic Light " + kind.ToString().Replace("Packet", "") + "B";
            return new ControllerInfo
            {
                Vendor = ControllerVendor.Msi,
                VendorDisplayName = "MSI Mystic Light",
                ProtocolName = proto,
                Vid = entry.Vid,
                Pid = effectivePid,
                Path = entry.Path,
                ProductName = !string.IsNullOrEmpty(entry.Product) ? entry.Product : "MSI Mystic Light USB",
                FirmwareVersion = fw,
                HardwareIdText = string.Format("MS-{0:X4}", effectivePid),
                MotherboardName = mbName,
                ChannelCount = chCount,
                SupportsHardwareSpeed = true,
                SupportsPersistentFlash = true,
                SupportsLampArray = false,
                IsCommunityProtocol = true,
                SupportedModes = kind == MsiProtocolKind.Packet761 ? RgbHelpers.WaveVendorModes : RgbHelpers.MsiClassicModes,
                HeaderGroupsTr = tr,
                HeaderGroupsEn = en
            };
        }
    }

    // =========================================================================
    // 5. Lenovo Legion Desktop Motherboard (0x17EF:0xC955, ITE 0xFF89/0xCC)
    // =========================================================================
    internal sealed class LenovoBackend : IVendorRgbBackend
    {
        private const ushort VendorLenovo = 0x17EF;
        private const ushort PidLenovoMb = 0xC955;
        private const byte ReportId = 0xCC;
        private const int PacketLen = 64;

        private static readonly byte[] ZoneIds = { 0x13, 0x11, 0x12, 0x10, 0x14, 0x17, 0x18 };

        public ControllerVendor Vendor { get { return ControllerVendor.Lenovo; } }

        public bool Matches(HidDeviceEntry e, string motherboardName)
        {
            return e.Vid == VendorLenovo && e.Pid == PidLenovoMb && e.UsagePage == 0xFF89 && e.Usage == 0x00CC;
        }

        public ControllerInfo Probe(HidDeviceEntry entry, string motherboardName)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, false))
            {
                if (dev == null) return null;
                return BuildInfo(entry, motherboardName);
            }
        }

        public ControllerInfo Apply(HidDeviceEntry entry, string motherboardName, AppConfig cfg, bool commitFlash)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, false))
            {
                if (dev == null)
                {
                    throw new IOException("Lenovo Legion USB RGB kontrolcüsü açılamadı.");
                }

                for (int i = 0; i < ZoneIds.Length; i++)
                {
                    byte zoneId = ZoneIds[i];
                    string mode;
                    int bri, spd;
                    byte r, g, b;
                    RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(i), out mode, out bri, out spd, out r, out g, out b);

                    byte lenovoMode = MapMode(mode);
                    byte lenovoBri = (byte)AppConfig.Clamp((bri + 24) / 25, 1, 4);
                    byte lenovoSpd = (byte)AppConfig.Clamp((spd + 2) / 3, 1, 4);

                    if (zoneId == 0x18)
                    {
                        if (mode == "off" || bri == 0) lenovoMode = 0x00;
                        else if (lenovoMode != 0x02 && lenovoMode != 0x03) lenovoMode = 0x01;
                        lenovoSpd = 0x02;
                        r = g = b = 0;
                    }

                    byte[] pkt1 = new byte[PacketLen];
                    pkt1[0] = ReportId;
                    pkt1[1] = zoneId;
                    pkt1[2] = lenovoMode;
                    pkt1[3] = lenovoSpd;
                    pkt1[4] = lenovoBri;
                    pkt1[5] = r;
                    pkt1[6] = g;
                    pkt1[7] = b;
                    dev.SetFeature(pkt1);

                    byte[] pkt2 = new byte[PacketLen];
                    pkt2[0] = ReportId;
                    pkt2[1] = 0x28;
                    pkt2[2] = 0x06;
                    pkt2[33] = zoneId;
                    pkt2[34] = lenovoMode;
                    pkt2[35] = lenovoSpd;
                    pkt2[36] = lenovoBri;
                    pkt2[37] = r;
                    pkt2[38] = g;
                    pkt2[39] = b;
                    dev.SetFeature(pkt2);
                }

                SendCmd(dev, 0x42, 0x00, 0x00);
                SendCmd(dev, 0x2D, 0xFF, 0xFF);

                if (commitFlash && IsManualSaveBoard(motherboardName))
                {
                    SendCmd(dev, 0x5E, 0x00, 0x00);
                }

                return BuildInfo(entry, motherboardName);
            }
        }

        private static bool IsManualSaveBoard(string mb)
        {
            if (string.IsNullOrEmpty(mb)) return false;
            return mb.IndexOf("3787", StringComparison.OrdinalIgnoreCase) >= 0
                || mb.IndexOf("378B", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static byte MapMode(string mode)
        {
            switch (mode)
            {
                case "off": return 0x00;
                case "pulse": return 0x03;
                case "flash":
                case "dflash": return 0x02;
                case "cycle": return 0x0A;
                case "wave": return 0x09;
                default: return 0x01;
            }
        }

        private static void SendCmd(HidDeviceHandle dev, byte cmd, byte a1, byte a2)
        {
            byte[] buf = new byte[PacketLen];
            buf[0] = ReportId;
            buf[1] = cmd;
            buf[2] = a1;
            buf[3] = a2;
            dev.SetFeature(buf);
        }

        private static ControllerInfo BuildInfo(HidDeviceEntry entry, string mbName)
        {
            return new ControllerInfo
            {
                Vendor = ControllerVendor.Lenovo,
                VendorDisplayName = "Lenovo Legion",
                ProtocolName = "Lenovo ITE USB HID",
                Vid = entry.Vid,
                Pid = entry.Pid,
                Path = entry.Path,
                ProductName = !string.IsNullOrEmpty(entry.Product) ? entry.Product : "Lenovo Legion RGB Controller",
                FirmwareVersion = string.Format("HID v{0:X4}", entry.VersionNumber),
                HardwareIdText = string.IsNullOrEmpty(entry.SerialNumber) ? "0xC955" : entry.SerialNumber,
                MotherboardName = mbName,
                ChannelCount = ZoneIds.Length,
                SupportsHardwareSpeed = true,
                SupportsPersistentFlash = IsManualSaveBoard(mbName),
                SupportsLampArray = false,
                IsCommunityProtocol = true,
                SupportedModes = RgbHelpers.WaveVendorModes,
                HeaderGroupsTr = new[]
                {
                    new HeaderGroup("Tümü", null),
                    new HeaderGroup("CPU Fan", new[] { 0 }),
                    new HeaderGroup("Arka Fan", new[] { 1 }),
                    new HeaderGroup("Üst Aydınlatma", new[] { 2 }),
                    new HeaderGroup("Ön Fanlar 1", new[] { 3 }),
                    new HeaderGroup("Ön Fanlar 2", new[] { 4 }),
                    new HeaderGroup("Logo", new[] { 5 }),
                    new HeaderGroup("Ortam Işığı", new[] { 6 })
                },
                HeaderGroupsEn = new[]
                {
                    new HeaderGroup("All", null),
                    new HeaderGroup("CPU Fan", new[] { 0 }),
                    new HeaderGroup("Rear Fan", new[] { 1 }),
                    new HeaderGroup("Top Lights", new[] { 2 }),
                    new HeaderGroup("Front Fans 1", new[] { 3 }),
                    new HeaderGroup("Front Fans 2", new[] { 4 }),
                    new HeaderGroup("Logo", new[] { 5 }),
                    new HeaderGroup("Ambient Light", new[] { 6 })
                }
            };
        }
    }

    // =========================================================================
    // 6. Universal USB-IF HID LampArray (UsagePage 0x0059, Usage 0x0001)
    // =========================================================================
    internal sealed class LampArrayBackend : IVendorRgbBackend
    {
        private const ushort UsagePageLighting = 0x0059;
        private const ushort UsageLampArray = 0x0001;

        public ControllerVendor Vendor { get { return ControllerVendor.LampArray; } }

        public bool Matches(HidDeviceEntry e, string motherboardName)
        {
            return e.UsagePage == UsagePageLighting && e.Usage == UsageLampArray;
        }

        public ControllerInfo Probe(HidDeviceEntry entry, string motherboardName)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, false))
            {
                if (dev == null) return null;
                LampArrayReportIds ids;
                ushort lampCount;
                uint kind;
                if (!ReadAttributes(dev, entry, out ids, out lampCount, out kind))
                {
                    return null;
                }
                if (!IsChassisOrBoardKind(kind)) return null;
                return BuildInfo(entry, motherboardName, lampCount, kind);
            }
        }

        public ControllerInfo Apply(HidDeviceEntry entry, string motherboardName, AppConfig cfg, bool commitFlash)
        {
            using (HidDeviceHandle dev = HidNative.OpenDevice(entry.Path, false))
            {
                if (dev == null)
                {
                    throw new IOException("HID LampArray cihazı açılamadı; Windows 11 Dinamik Aydınlatma cihazı kilitliyor olabilir.");
                }

                LampArrayReportIds ids;
                ushort lampCount;
                uint kind;
                if (!ReadAttributes(dev, entry, out ids, out lampCount, out kind))
                {
                    throw new IOException("HID LampArray özellikleri okunamadı.");
                }

                string mode;
                int bri, spd;
                byte r, g, b;
                RgbHelpers.ResolveZoneSetting(cfg.GetZoneSetting(0), out mode, out bri, out spd, out r, out g, out b);
                byte sr, sg, sb;
                RgbHelpers.ScaleColorByBrightness(r, g, b, bri, out sr, out sg, out sb);

                byte[] ctrl = new byte[Math.Max(2, entry.FeatureReportLength)];
                ctrl[0] = ids.ControlReportId;
                ctrl[1] = 0x00;
                dev.SetFeature(ctrl);

                if (ids.RangeUpdateReportId != 0)
                {
                    byte[] rng = new byte[Math.Max(10, entry.FeatureReportLength)];
                    rng[0] = ids.RangeUpdateReportId;
                    rng[1] = 0x01;
                    RgbHelpers.WriteUInt16LE(rng, 2, 0);
                    RgbHelpers.WriteUInt16LE(rng, 4, (ushort)(lampCount - 1));
                    rng[6] = sr;
                    rng[7] = sg;
                    rng[8] = sb;
                    rng[9] = 0xFF;
                    if (!dev.SetFeature(rng))
                    {
                        throw new IOException("HID LampArray RangeUpdate başarısız.");
                    }
                }
                else if (ids.MultiUpdateReportId != 0)
                {
                    int remaining = lampCount;
                    ushort currentId = 0;
                    while (remaining > 0)
                    {
                        int batch = Math.Min(8, remaining);
                        remaining -= batch;
                        byte[] multi = new byte[Math.Max(51, entry.FeatureReportLength)];
                        multi[0] = ids.MultiUpdateReportId;
                        multi[1] = (byte)batch;
                        multi[2] = remaining == 0 ? (byte)0x01 : (byte)0x00;
                        for (int i = 0; i < batch; i++)
                        {
                            RgbHelpers.WriteUInt16LE(multi, 3 + i * 2, (ushort)(currentId + i));
                            int cOff = 19 + i * 4;
                            multi[cOff + 0] = sr;
                            multi[cOff + 1] = sg;
                            multi[cOff + 2] = sb;
                            multi[cOff + 3] = 0xFF;
                        }
                        currentId = (ushort)(currentId + batch);
                        dev.SetFeature(multi);
                    }
                }

                return BuildInfo(entry, motherboardName, lampCount, kind);
            }
        }

        private static bool IsChassisOrBoardKind(uint kind)
        {
            return kind == 0x07 || kind == 0x00 || kind == 0x04 || kind == 0x05;
        }

        private static bool ReadAttributes(HidDeviceHandle dev, HidDeviceEntry entry, out LampArrayReportIds ids, out ushort lampCount, out uint kind)
        {
            lampCount = 0;
            kind = 0;
            ids = HidNative.QueryLampArrayReportIds(dev.Handle);
            if (!ids.IsValid) return false;

            int len = Math.Max(23, entry.FeatureReportLength);
            byte[] buf = new byte[len];
            buf[0] = ids.AttributesReportId;
            if (!dev.GetFeature(buf)) return false;

            lampCount = BitConverter.ToUInt16(buf, 1);
            kind = BitConverter.ToUInt32(buf, 15);
            return lampCount > 0;
        }

        private static ControllerInfo BuildInfo(HidDeviceEntry entry, string mbName, ushort lampCount, uint kind)
        {
            string prod = !string.IsNullOrEmpty(entry.Product) ? entry.Product : "USB HID LampArray";
            return new ControllerInfo
            {
                Vendor = ControllerVendor.LampArray,
                VendorDisplayName = "HID LampArray",
                ProtocolName = "USB-IF LampArray",
                Vid = entry.Vid,
                Pid = entry.Pid,
                Path = entry.Path,
                ProductName = prod,
                FirmwareVersion = lampCount + " LED",
                HardwareIdText = "Kind=0x" + kind.ToString("X2"),
                MotherboardName = mbName,
                ChannelCount = 1,
                SupportsHardwareSpeed = false,
                SupportsPersistentFlash = false,
                SupportsLampArray = true,
                IsCommunityProtocol = true,
                SupportedModes = RgbHelpers.StaticOnlyModes,
                HeaderGroupsTr = new[] { new HeaderGroup("Tümü", null) },
                HeaderGroupsEn = new[] { new HeaderGroup("All", null) }
            };
        }
    }
}
