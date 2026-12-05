using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace SkyBadge.Services;

/// <summary>
/// Windows 进程查找与 DLL 注入（ctypes/ctypes 等价 P/Invoke）。
/// 注入流程：OpenProcess → VirtualAllocEx → WriteProcessMemory
/// → CreateRemoteThread(LoadLibraryW) → WaitForSingleObject。
/// </summary>
public sealed class ProcessInjector
{
    private const uint ProcessCreateThread = 0x0002;
    private const uint ProcessVmOperation = 0x0008;
    private const uint ProcessVmWrite = 0x0020;
    private const uint ProcessAccess = ProcessCreateThread | ProcessVmOperation | ProcessVmWrite;

    private const uint MemCommit = 0x1000;
    private const uint MemReserve = 0x2000;
    private const uint MemRelease = 0x8000;
    private const uint PageReadWrite = 0x04;

    private const uint Th32csSnapProcess = 0x00000002;
    private const uint Th32csSnapModule = 0x00000008;
    private const uint Th32csSnapModule32 = 0x00000010;

    private readonly object _pidLock = new();
    private int _cachedPid;
    private DateTime _cachedAt = DateTime.MinValue;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MODULEENTRY32W
    {
        public uint dwSize;
        public uint th32ModuleID;
        public uint th32ProcessID;
        public uint GlblcntUsage;
        public uint ProccntUsage;
        public IntPtr modBaseAddr;
        public uint modBaseSize;
        public IntPtr hModule;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szModule;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExePath;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint processAccess, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAllocEx(IntPtr process, IntPtr address, UIntPtr size,
        uint allocationType, uint protect);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualFreeEx(IntPtr process, IntPtr address, UIntPtr size, uint freeType);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(IntPtr process, IntPtr address, byte[] buffer,
        IntPtr size, out IntPtr written);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateRemoteThread(IntPtr process, IntPtr threadAttributes,
        UIntPtr stackSize, IntPtr startAddress, IntPtr parameter, uint creationFlags,
        IntPtr threadId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeThread(IntPtr thread, out uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string moduleName);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern IntPtr GetProcAddress(IntPtr module, string procName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32FirstW(IntPtr snapshot, ref PROCESSENTRY32W entry);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32NextW(IntPtr snapshot, ref PROCESSENTRY32W entry);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Module32FirstW(IntPtr snapshot, ref MODULEENTRY32W entry);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool Module32NextW(IntPtr snapshot, ref MODULEENTRY32W entry);

    [DllImport("shell32.dll")]
    private static extern bool IsUserAnAdmin();

    public bool IsAdmin => IsUserAnAdmin();

    public int SkyPid(bool force = false, double ttlSeconds = 1.0)
    {
        lock (_pidLock)
        {
            if (!force && (DateTime.UtcNow - _cachedAt).TotalSeconds < ttlSeconds)
                return _cachedPid;
        }
        var pid = FindPidByName("Sky.exe");
        lock (_pidLock)
        {
            _cachedPid = pid;
            _cachedAt = DateTime.UtcNow;
        }
        return pid;
    }

    /// <returns>PID；0 表示未运行；-1 表示无法枚举。</returns>
    public int FindPidByName(string processName)
    {
        var snapshot = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1)) return -1;
        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (!Process32FirstW(snapshot, ref entry)) return -1;
            do
            {
                if (string.Equals(entry.szExeFile, processName, StringComparison.OrdinalIgnoreCase))
                    return (int)entry.th32ProcessID;
            } while (Process32NextW(snapshot, ref entry));
            return 0;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    public bool IsModuleLoaded(int pid, string moduleName)
    {
        if (pid <= 0) return false;
        var snapshot = CreateToolhelp32Snapshot(Th32csSnapModule | Th32csSnapModule32, (uint)pid);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1)) return false;
        try
        {
            var entry = new MODULEENTRY32W { dwSize = (uint)Marshal.SizeOf<MODULEENTRY32W>() };
            if (!Module32FirstW(snapshot, ref entry)) return false;
            do
            {
                if (string.Equals(entry.szModule, moduleName, StringComparison.OrdinalIgnoreCase))
                    return true;
            } while (Module32NextW(snapshot, ref entry));
            return false;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    public bool Inject(int pid, string dllPath, Action<string>? log = null)
    {
        void Say(string text) => log?.Invoke(text);

        var fullPath = Path.GetFullPath(dllPath);
        if (!File.Exists(fullPath))
        {
            Say($"  × 找不到注入模块：{fullPath}");
            return false;
        }
        if (pid <= 0)
        {
            Say("  × 目标进程无效");
            return false;
        }
        if (IsModuleLoaded(pid, Path.GetFileName(fullPath)))
        {
            Say("  · sky_hook.dll 已在游戏进程中，跳过重复注入");
            return true;
        }

        var process = OpenProcess(ProcessAccess, false, pid);
        if (process == IntPtr.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            Say($"  × OpenProcess 失败（错误码 {error}）");
            if (error == 5) Say("    请以管理员身份运行本程序；Sky/Steam 可能也是提权进程");
            return false;
        }

        IntPtr buffer = IntPtr.Zero;
        IntPtr thread = IntPtr.Zero;
        var freeBuffer = true;
        try
        {
            var bytes = Encoding.Unicode.GetBytes(fullPath + "\0");
            buffer = VirtualAllocEx(process, IntPtr.Zero, (UIntPtr)bytes.Length,
                MemCommit | MemReserve, PageReadWrite);
            if (buffer == IntPtr.Zero)
            {
                Say($"  × VirtualAllocEx 失败（错误码 {Marshal.GetLastWin32Error()}）");
                return false;
            }
            if (!WriteProcessMemory(process, buffer, bytes, (IntPtr)bytes.Length, out _))
            {
                Say($"  × WriteProcessMemory 失败（错误码 {Marshal.GetLastWin32Error()}）");
                return false;
            }

            var kernel32 = GetModuleHandleW("kernel32.dll");
            var loadLibrary = GetProcAddress(kernel32, "LoadLibraryW");
            if (loadLibrary == IntPtr.Zero)
            {
                Say("  × 找不到 LoadLibraryW");
                return false;
            }

            thread = CreateRemoteThread(process, IntPtr.Zero, UIntPtr.Zero, loadLibrary, buffer, 0, IntPtr.Zero);
            if (thread == IntPtr.Zero)
            {
                Say($"  × CreateRemoteThread 失败（错误码 {Marshal.GetLastWin32Error()}）");
                return false;
            }

            var wait = WaitForSingleObject(thread, 15000);
            if (wait == 0x102)
            {
                freeBuffer = false;
                if (IsModuleLoaded(pid, Path.GetFileName(fullPath)))
                {
                    Say($"  ✓ sky_hook.dll 已注入（PID {pid}）");
                    return true;
                }
                Say("  × 注入等待超时（游戏可能无响应）");
                return false;
            }

            if (!GetExitCodeThread(thread, out var exitCode) || exitCode == 0)
            {
                Say("  × 远端 LoadLibraryW 返回 0，注入未生效");
                return false;
            }

            Say($"  ✓ sky_hook.dll 已注入（PID {pid}）");
            return true;
        }
        finally
        {
            if (buffer != IntPtr.Zero && freeBuffer)
                VirtualFreeEx(process, buffer, UIntPtr.Zero, MemRelease);
            if (thread != IntPtr.Zero) CloseHandle(thread);
            CloseHandle(process);
        }
    }
}
