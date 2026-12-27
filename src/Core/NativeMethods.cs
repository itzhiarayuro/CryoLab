using System;
using System.Runtime.InteropServices;
namespace CryoCore
{
    internal static partial class Win32
    {
        public static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);
        public const uint DIGCF_PRESENT = 0x02;
        public const uint DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000;
        public const uint FILE_SHARE_READ = 0x01;
        public const uint FILE_SHARE_WRITE = 0x02;
        public const uint OPEN_EXISTING = 3;

        public const uint IOCTL_BAT_QUERY_TAG = 0x00294040;
        public const uint IOCTL_BAT_QUERY_INFO = 0x00294044;
        public const uint IOCTL_BAT_QUERY_STATUS = 0x0029404C;

        public const uint BAT_POWER_ON_LINE = 0x00000001;
        public const uint BAT_DISCHARGING = 0x00000002;

        public const uint PROCESS_TERMINATE = 0x0001;
        public const uint PROCESS_SET_QUOTA = 0x0100;
        public const uint PROCESS_SET_INFORMATION = 0x0200;
        public const uint PROCESS_SUSPEND_RESUME = 0x0800;


        public const int ProcessPowerThrottling = 4;
        public const uint THROTTLE_EXEC_SPEED = 0x1;
        public const uint THROTTLE_IGNORE_TIMER = 0x4;

        public const int JobCpuRateInfo = 15;
        public const uint JOB_CPU_ENABLE = 0x1;
        public const uint JOB_CPU_HARD_CAP = 0x4;

        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public uint cbSize;
            public Guid InterfaceClassGuid;
            public uint Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BATTERY_QUERY_INFORMATION
        {
            public uint BatteryTag;
            public int InformationLevel;
            public int AtRate;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BATTERY_INFORMATION
        {
            public uint Capabilities;
            public byte Technology;
            public byte R0, R1, R2;
            public byte Chem0, Chem1, Chem2, Chem3;
            public uint DesignedCapacity;
            public uint FullChargedCapacity;
            public uint DefaultAlert1, DefaultAlert2, CriticalBias, CycleCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BATTERY_WAIT_STATUS
        {
            public uint BatteryTag;
            public uint Timeout, PowerState, LowCapacity, HighCapacity;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BATTERY_STATUS
        {
            public uint PowerState, Capacity, Voltage;
            public int Rate;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version, ControlMask, StateMask;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct JOBOBJECT_CPU_RATE_CONTROL_INFORMATION
        {
            public uint ControlFlags;
            public uint CpuRate;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESSOR_POWER_INFORMATION
        {
            public uint Number, MaxMhz, CurrentMhz, MhzLimit, MaxIdleState, CurrentIdleState;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SetupDiGetClassDevsW(ref Guid ClassGuid, IntPtr Enumerator, IntPtr hwndParent, uint Flags);
        [DllImport("setupapi.dll")]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr DeviceInfoSet, IntPtr DeviceInfoData, ref Guid InterfaceClassGuid, uint MemberIndex, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr DeviceInfoSet, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData, IntPtr DetailData, uint DetailDataSize, out uint RequiredSize, IntPtr DeviceInfoData);
        [DllImport("setupapi.dll")]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSec, uint dwDisp, uint dwFlags, IntPtr hTemplate);
        [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl")]
        public static extern bool DeviceIoControlTag(IntPtr hDevice, uint dwIoControlCode, ref uint lpInBuffer, uint nInBufferSize, out uint lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);
        [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl")]
        public static extern bool DeviceIoControlInfo(IntPtr hDevice, uint dwIoControlCode, ref BATTERY_QUERY_INFORMATION lpInBuffer, uint nInBufferSize, out BATTERY_INFORMATION lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);
        [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl")]
        public static extern bool DeviceIoControlStatus(IntPtr hDevice, uint dwIoControlCode, ref BATTERY_WAIT_STATUS lpInBuffer, uint nInBufferSize, out BATTERY_STATUS lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

        [DllImport("kernel32.dll")]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);
        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll")]
        public static extern bool SetProcessInformation(IntPtr hProcess, int ProcessInformationClass, ref PROCESS_POWER_THROTTLING_STATE ProcessInformation, uint ProcessInformationSize);
        [DllImport("kernel32.dll")]
        public static extern IntPtr CreateJobObjectW(IntPtr lpJobAttributes, string lpName);
        [DllImport("kernel32.dll")]
        public static extern bool SetInformationJobObject(IntPtr hJob, int JobObjectInfoClass, ref JOBOBJECT_CPU_RATE_CONTROL_INFORMATION lpJobObjectInfo, uint cbLength);
        [DllImport("kernel32.dll")]
        public static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);
        [DllImport("kernel32.dll")]
        public static extern uint GetTickCount();
        [DllImport("kernel32.dll")]
        public static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("ntdll.dll")]
        public static extern int NtSuspendProcess(IntPtr processHandle);
        [DllImport("ntdll.dll")]
        public static extern int NtResumeProcess(IntPtr processHandle);
        [DllImport("ntdll.dll")]
        public static extern int NtQueryTimerResolution(out uint MaximumResolution, out uint MinimumResolution, out uint CurrentResolution);

        [DllImport("powrprof.dll")]
        public static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);
        [DllImport("powrprof.dll")]
        public static extern uint PowerWriteDCValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroup, ref Guid Setting, uint DcValueIndex);
        [DllImport("powrprof.dll")]
        public static extern uint PowerSetActiveScheme(IntPtr UserRootPowerKey, ref Guid SchemeGuid);
        [DllImport("powrprof.dll")]
        public static extern uint CallNtPowerInformation(int InformationLevel, IntPtr lpInputBuffer, int nInputBufferSize, [Out] PROCESSOR_POWER_INFORMATION[] lpOutputBuffer, int nOutputBufferSize);
    }

    internal static class PowerGuids
    {
        public static Guid BATTERY_CLASS = new Guid("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
        public static Guid SUB_PROCESSOR = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        public static Guid PROCTHROTTLEMAX = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec");
        public static Guid PROCFREQMAX = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100");
        public static Guid PROCFREQMAX1 = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101");
        public static Guid PERFBOOSTMODE = new Guid("be337238-0d82-4146-a960-4f3749d470c7");
        public static Guid PERFAUTONOMOUS = new Guid("8baa4a8a-14c6-4451-8e8b-14bdbd197537");
        public static Guid PERFEPP = new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863");
        public static Guid PERFEPP1 = new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6864");

        public static Guid SUB_DISK = new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442");
        public static Guid AHCI_LPM = new Guid("0b2d69d7-a2a1-449c-9680-f91c70521c60");

    }

}
