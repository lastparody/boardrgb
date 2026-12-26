using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace BoardRGB
{
    internal sealed class HidDeviceEntry
    {
        public string Path;
        public ushort Vid;
        public ushort Pid;
        public ushort VersionNumber;
        public ushort UsagePage;
        public ushort Usage;
        public int InputReportLength;
        public int OutputReportLength;
        public int FeatureReportLength;
        public string Manufacturer;
        public string Product;
        public string SerialNumber;
    }

    internal sealed class LampArrayReportIds
    {
        public byte AttributesReportId;         // Usage 0x02
        public byte AttributesRequestReportId;  // Usage 0x20
        public byte AttributesResponseReportId; // Usage 0x22
        public byte MultiUpdateReportId;        // Usage 0x50
        public byte RangeUpdateReportId;        // Usage 0x60
        public byte ControlReportId;            // Usage 0x70

        public bool IsValid
        {
            get
            {
                return AttributesReportId != 0
                    && ControlReportId != 0
                    && (RangeUpdateReportId != 0 || MultiUpdateReportId != 0);
            }
        }
    }

    internal sealed class HidDeviceHandle : IDisposable
    {
        public IntPtr Handle;
        public string Path;
        public bool Overlapped;

        public HidDeviceHandle(IntPtr handle, string path, bool overlapped)
        {
            Handle = handle;
            Path = path;
            Overlapped = overlapped;
        }

        public bool IsValid
        {
            get { return Handle != IntPtr.Zero && Handle != HidNative.InvalidHandle; }
        }

        public bool SetFeature(byte[] buffer)
        {
            if (!IsValid || buffer == null || buffer.Length == 0) return false;
            return HidNative.HidD_SetFeature(Handle, buffer, buffer.Length);
        }

        public bool GetFeature(byte[] buffer)
        {
            if (!IsValid || buffer == null || buffer.Length == 0) return false;
            return HidNative.HidD_GetFeature(Handle, buffer, buffer.Length);
        }

        public bool WriteOutput(byte[] buffer, int timeoutMs)
        {
            if (!IsValid || buffer == null || buffer.Length == 0) return false;
            return HidNative.WriteReport(Handle, buffer, Overlapped, timeoutMs);
        }

        public int ReadInput(byte[] buffer, int timeoutMs)
        {
            if (!IsValid || buffer == null || buffer.Length == 0) return -1;
            return HidNative.ReadReport(Handle, buffer, Overlapped, timeoutMs);
        }

        public void DrainInput(int reportLength, int maxReads)
        {
            if (!IsValid || reportLength <= 0) return;
            byte[] tmp = new byte[reportLength];
            for (int i = 0; i < maxReads; i++)
            {
                if (ReadInput(tmp, 10) <= 0)
                {
                    break;
                }
            }
        }

        public void Dispose()
        {
            if (IsValid)
            {
                HidNative.CloseHandle(Handle);
                Handle = IntPtr.Zero;
            }
        }
    }

    internal static class HidNative
    {
        public static readonly IntPtr InvalidHandle = new IntPtr(-1);

        private const uint DigcfPresent = 0x00000002;
        private const uint DigcfDeviceInterface = 0x00000010;
        private const uint GenericRead = 0x80000000;
        private const uint GenericWrite = 0x40000000;
        private const uint FileShareRead = 0x00000001;
        private const uint FileShareWrite = 0x00000002;
        private const uint OpenExisting = 3;
        private const uint FileFlagOverlapped = 0x40000000;
        private const uint HidpStatusSuccess = 0x00110000;
        private const int HidpFeatureReport = 2;
        private const int ErrorIoPending = 997;
        private const uint WaitObject0 = 0x00000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct SpDeviceInterfaceData
        {
            public uint CbSize;
            public Guid InterfaceClassGuid;
            public uint Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HiddAttributes
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HidpCaps
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Explicit, Size = 72)]
        private struct HidpValueCaps
        {
            [FieldOffset(0)] public ushort UsagePage;
            [FieldOffset(2)] public byte ReportID;
            [FieldOffset(6)] public ushort LinkCollection;
            [FieldOffset(8)] public ushort LinkUsage;
            [FieldOffset(10)] public ushort LinkUsagePage;
            [FieldOffset(12)] public byte IsRange;
            [FieldOffset(56)] public ushort UsageMin;
            [FieldOffset(58)] public ushort UsageMax;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HidpLinkCollectionNode
        {
            public ushort LinkUsage;
            public ushort LinkUsagePage;
            public ushort Parent;
            public ushort NumberOfChildren;
            public ushort NextSibling;
            public ushort FirstChild;
            public uint BitFields;
            public IntPtr UserContext;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeOverlapped
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public int Offset;
            public int OffsetHigh;
            public IntPtr EventHandle;
        }

        [DllImport("hid.dll", SetLastError = true)]
        private static extern void HidD_GetHidGuid(out Guid hidGuid);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetAttributes(IntPtr hidDeviceObject, ref HiddAttributes attributes);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetPreparsedData(IntPtr hidDeviceObject, out IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern uint HidP_GetCaps(IntPtr preparsedData, out HidpCaps capabilities);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern uint HidP_GetValueCaps(int reportType, [Out] HidpValueCaps[] valueCaps, ref ushort valueCapsLength, IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern uint HidP_GetLinkCollectionNodes([Out] HidpLinkCollectionNode[] linkCollectionNodes, ref uint linkCollectionNodesLength, IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_SetFeature(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetFeature(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

        [DllImport("hid.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool HidD_GetManufacturerString(IntPtr hidDeviceObject, byte[] buffer, int bufferLength);

        [DllImport("hid.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool HidD_GetProductString(IntPtr hidDeviceObject, byte[] buffer, int bufferLength);

        [DllImport("hid.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool HidD_GetSerialNumberString(IntPtr hidDeviceObject, byte[] buffer, int bufferLength);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr deviceInfoSet,
            IntPtr deviceInfoData,
            ref Guid interfaceClassGuid,
            uint memberIndex,
            ref SpDeviceInterfaceData deviceInterfaceData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr deviceInfoSet,
            ref SpDeviceInterfaceData deviceInterfaceData,
            IntPtr deviceInterfaceDetailData,
            uint deviceInterfaceDetailDataSize,
            out uint requiredSize,
            IntPtr deviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(
            IntPtr hFile,
            byte[] lpBuffer,
            uint nNumberOfBytesToWrite,
            out uint lpNumberOfBytesWritten,
            ref NativeOverlapped lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(
            IntPtr hFile,
            byte[] lpBuffer,
            uint nNumberOfBytesToWrite,
            out uint lpNumberOfBytesWritten,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(
            IntPtr hFile,
            byte[] lpBuffer,
            uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead,
            ref NativeOverlapped lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(
            IntPtr hFile,
            byte[] lpBuffer,
            uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetOverlappedResult(IntPtr hFile, ref NativeOverlapped lpOverlapped, out uint lpNumberOfBytesTransferred, bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIo(IntPtr hFile);

        public static HidDeviceHandle OpenDevice(string path, bool overlapped)
        {
            uint flags = overlapped ? FileFlagOverlapped : 0u;
            IntPtr h = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
            if (h == InvalidHandle)
            {
                return null;
            }
            return new HidDeviceHandle(h, path, overlapped);
        }

        public static List<HidDeviceEntry> EnumerateAll()
        {
            var results = new List<HidDeviceEntry>();
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);

            IntPtr devInfo = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
            if (devInfo == InvalidHandle)
            {
                return results;
            }

            try
            {
                var ifaceData = new SpDeviceInterfaceData();
                ifaceData.CbSize = (uint)Marshal.SizeOf(typeof(SpDeviceInterfaceData));

                for (uint idx = 0; SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref hidGuid, idx, ref ifaceData); idx++)
                {
                    uint reqSize = 0;
                    SetupDiGetDeviceInterfaceDetail(devInfo, ref ifaceData, IntPtr.Zero, 0, out reqSize, IntPtr.Zero);
                    if (reqSize == 0) continue;

                    IntPtr detailBuf = Marshal.AllocHGlobal((int)reqSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(devInfo, ref ifaceData, detailBuf, reqSize, out reqSize, IntPtr.Zero))
                        {
                            continue;
                        }

                        string devPath = Marshal.PtrToStringAuto(IntPtr.Add(detailBuf, 4));
                        if (string.IsNullOrEmpty(devPath)) continue;

                        // Open with 0 desired access for metadata enumeration so Windows never blocks mice/keyboards
                        IntPtr h = CreateFile(devPath, 0, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                        if (h == InvalidHandle) continue;

                        try
                        {
                            var attrs = new HiddAttributes { Size = Marshal.SizeOf(typeof(HiddAttributes)) };
                            if (!HidD_GetAttributes(h, ref attrs)) continue;

                            IntPtr preparsed;
                            if (!HidD_GetPreparsedData(h, out preparsed)) continue;

                            try
                            {
                                HidpCaps caps;
                                if (HidP_GetCaps(preparsed, out caps) != HidpStatusSuccess) continue;

                                var entry = new HidDeviceEntry
                                {
                                    Path = devPath,
                                    Vid = attrs.VendorID,
                                    Pid = attrs.ProductID,
                                    VersionNumber = attrs.VersionNumber,
                                    UsagePage = caps.UsagePage,
                                    Usage = caps.Usage,
                                    InputReportLength = caps.InputReportByteLength,
                                    OutputReportLength = caps.OutputReportByteLength,
                                    FeatureReportLength = caps.FeatureReportByteLength,
                                    Manufacturer = ReadHidString(h, 0),
                                    Product = ReadHidString(h, 1),
                                    SerialNumber = ReadHidString(h, 2)
                                };
                                results.Add(entry);
                            }
                            finally
                            {
                                HidD_FreePreparsedData(preparsed);
                            }
                        }
                        finally
                        {
                            CloseHandle(h);
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuf);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }

            return results;
        }

        public static LampArrayReportIds QueryLampArrayReportIds(IntPtr hidHandle)
        {
            var ids = new LampArrayReportIds();
            IntPtr preparsed;
            if (!HidD_GetPreparsedData(hidHandle, out preparsed))
            {
                return ids;
            }

            try
            {
                HidpCaps caps;
                if (HidP_GetCaps(preparsed, out caps) != HidpStatusSuccess)
                {
                    return ids;
                }

                HidpLinkCollectionNode[] nodes = null;
                if (caps.NumberLinkCollectionNodes > 0)
                {
                    uint nodeLen = caps.NumberLinkCollectionNodes;
                    nodes = new HidpLinkCollectionNode[nodeLen];
                    if (HidP_GetLinkCollectionNodes(nodes, ref nodeLen, preparsed) != HidpStatusSuccess)
                    {
                        nodes = null;
                    }
                }

                if (caps.NumberFeatureValueCaps > 0)
                {
                    ushort valLen = caps.NumberFeatureValueCaps;
                    var valCaps = new HidpValueCaps[valLen];
                    if (HidP_GetValueCaps(HidpFeatureReport, valCaps, ref valLen, preparsed) == HidpStatusSuccess)
                    {
                        for (int i = 0; i < valLen; i++)
                        {
                            byte rid = valCaps[i].ReportID;
                            if (rid == 0) continue;

                            ushort linkUsage = valCaps[i].LinkUsage;
                            ushort linkPage = valCaps[i].LinkUsagePage;

                            // Walk up parent collection if nested
                            if (linkPage != 0x59 && nodes != null && valCaps[i].LinkCollection < nodes.Length)
                            {
                                ushort cur = valCaps[i].LinkCollection;
                                for (int depth = 0; depth < 8 && cur < nodes.Length; depth++)
                                {
                                    if (nodes[cur].LinkUsagePage == 0x59 && nodes[cur].LinkUsage != 0x01)
                                    {
                                        linkPage = 0x59;
                                        linkUsage = nodes[cur].LinkUsage;
                                        break;
                                    }
                                    if (nodes[cur].Parent == 0 || nodes[cur].Parent == cur) break;
                                    cur = nodes[cur].Parent;
                                }
                            }

                            if (linkPage == 0x59)
                            {
                                AssignLampArrayReportId(ids, linkUsage, rid);
                            }
                            else if (valCaps[i].UsagePage == 0x59)
                            {
                                // Fallback: map known field usages directly to parent report types
                                ushort u = valCaps[i].UsageMin;
                                if (u >= 0x03 && u <= 0x08) AssignLampArrayReportId(ids, 0x02, rid);
                                else if (u == 0x21) AssignLampArrayReportId(ids, 0x20, rid);
                                else if (u >= 0x23 && u <= 0x2E) AssignLampArrayReportId(ids, 0x22, rid);
                                else if (u == 0x51 || u == 0x52) AssignLampArrayReportId(ids, 0x50, rid);
                                else if (u == 0x61 || u == 0x62) AssignLampArrayReportId(ids, 0x60, rid);
                                else if (u == 0x71) AssignLampArrayReportId(ids, 0x70, rid);
                            }
                        }
                    }
                }
            }
            finally
            {
                HidD_FreePreparsedData(preparsed);
            }

            return ids;
        }

        private static void AssignLampArrayReportId(LampArrayReportIds ids, ushort collectionUsage, byte reportId)
        {
            switch (collectionUsage)
            {
                case 0x02: if (ids.AttributesReportId == 0) ids.AttributesReportId = reportId; break;
                case 0x20: if (ids.AttributesRequestReportId == 0) ids.AttributesRequestReportId = reportId; break;
                case 0x22: if (ids.AttributesResponseReportId == 0) ids.AttributesResponseReportId = reportId; break;
                case 0x50: if (ids.MultiUpdateReportId == 0) ids.MultiUpdateReportId = reportId; break;
                case 0x60: if (ids.RangeUpdateReportId == 0) ids.RangeUpdateReportId = reportId; break;
                case 0x70: if (ids.ControlReportId == 0) ids.ControlReportId = reportId; break;
            }
        }

        private static string ReadHidString(IntPtr handle, int kind)
        {
            try
            {
                byte[] buf = new byte[256];
                bool ok = false;
                if (kind == 0) ok = HidD_GetManufacturerString(handle, buf, buf.Length);
                else if (kind == 1) ok = HidD_GetProductString(handle, buf, buf.Length);
                else ok = HidD_GetSerialNumberString(handle, buf, buf.Length);

                if (!ok) return "";
                string s = Encoding.Unicode.GetString(buf);
                int nul = s.IndexOf('\0');
                if (nul >= 0) s = s.Substring(0, nul);
                return s.Trim();
            }
            catch
            {
                return "";
            }
        }

        public static bool WriteReport(IntPtr handle, byte[] buffer, bool overlapped, int timeoutMs)
        {
            uint written = 0;
            if (!overlapped)
            {
                return WriteFile(handle, buffer, (uint)buffer.Length, out written, IntPtr.Zero);
            }

            IntPtr ev = CreateEvent(IntPtr.Zero, true, false, null);
            if (ev == IntPtr.Zero) return false;
            try
            {
                var ov = new NativeOverlapped { EventHandle = ev };
                bool ok = WriteFile(handle, buffer, (uint)buffer.Length, out written, ref ov);
                if (!ok)
                {
                    if (Marshal.GetLastWin32Error() != ErrorIoPending)
                    {
                        return false;
                    }
                    uint waitRes = WaitForSingleObject(ev, (uint)Math.Max(10, timeoutMs));
                    if (waitRes != WaitObject0)
                    {
                        CancelIo(handle);
                        return false;
                    }
                    return GetOverlappedResult(handle, ref ov, out written, false);
                }
                return true;
            }
            finally
            {
                CloseHandle(ev);
            }
        }

        public static int ReadReport(IntPtr handle, byte[] buffer, bool overlapped, int timeoutMs)
        {
            uint read = 0;
            if (!overlapped)
            {
                return ReadFile(handle, buffer, (uint)buffer.Length, out read, IntPtr.Zero) ? (int)read : -1;
            }

            IntPtr ev = CreateEvent(IntPtr.Zero, true, false, null);
            if (ev == IntPtr.Zero) return -1;
            try
            {
                var ov = new NativeOverlapped { EventHandle = ev };
                bool ok = ReadFile(handle, buffer, (uint)buffer.Length, out read, ref ov);
                if (!ok)
                {
                    if (Marshal.GetLastWin32Error() != ErrorIoPending)
                    {
                        return -1;
                    }
                    uint waitRes = WaitForSingleObject(ev, (uint)Math.Max(10, timeoutMs));
                    if (waitRes != WaitObject0)
                    {
                        CancelIo(handle);
                        return 0;
                    }
                    if (!GetOverlappedResult(handle, ref ov, out read, false))
                    {
                        return -1;
                    }
                }
                return (int)read;
            }
            finally
            {
                CloseHandle(ev);
            }
        }
    }
}
