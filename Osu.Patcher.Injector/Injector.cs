using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using HoLLy.ManagedInjector;

namespace Osu.Patcher.Injector;

internal static class Injector
{
    public static void Main(string[] args)
    {
        try
        {
            if (Process.GetProcessesByName("winedevice").Length == 0)
            {
                Console.WriteLine("winedevice.exe not found. Skipping injection.");
                return;
            }

            // Try to get PID from arguments, otherwise find osu! process automatically
            uint pid;
            Process process;
            
            if (args.Length > 0 && uint.TryParse(args[0], out var parsedPid))
            {
                // PID provided as argument
                pid = parsedPid;
                process = Process.GetProcessById((int)pid);
                Console.WriteLine($"Using provided PID: {pid}");
            }
            else
            {
                // Find osu! process automatically
                process = FindOsuProcess();
                if (process == null)
                {
                    Console.Error.WriteLine("Could not find osu! process. Please make sure osu! is running.");
                    Console.WriteLine("\nPress any key to continue...");
                    Console.Write("\a");
                    Console.ReadKey();
                    return;
                }
                pid = (uint)process.Id;
                Console.WriteLine($"Found osu! process with PID: {pid}");
            }

            using (process)
            {
                EnsureSameBitness(process);

                string cmdline = GetCommandLine(process);
                var cliArgs = cmdline.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                using var proc = new InjectableProcess(pid);
                var dllPath = Path.GetFullPath(typeof(Injector).Assembly.Location + @"\..\osu!.hook.dll");

                Console.WriteLine($"Injecting hook into osu! (PID: {pid})...");
                proc.Inject(dllPath, "Osu.Patcher.Hook.Hook", "Initialize");
                Console.WriteLine("Injection successful!");
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            Console.WriteLine("\nPress any key to continue...");
            Console.Write("\a");
            Console.ReadKey();
        }
    }

    private static Process? FindOsuProcess()
    {
        // Try common osu! process names
        string processName = "osu!";
        
        var processes = Process.GetProcessesByName(processName);
        if (processes.Length > 0)
        {
            foreach (var proc in processes)
            {
                try
                {
                    if (!string.IsNullOrEmpty(proc.MainWindowTitle))
                    {
                        return proc;
                    }
                }
                catch
                {
                    // Skip if we can't access process info
                }
            }
            
            // If no process has a window title, just return the first one
            return processes[0];
        }

        
        return null;
    }


    private static string GetCommandLine(Process process)
    {
        var hProcess = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, false, process.Id);
        if (hProcess == IntPtr.Zero)
            throw new InvalidOperationException("Cannot open process.");

        try
        {
            var pbi = new PROCESS_BASIC_INFORMATION();
            int status = NtQueryInformationProcess(hProcess, 0, ref pbi, Marshal.SizeOf(pbi), out _);
            if (status != 0) throw new Exception("NtQueryInformationProcess failed.");

            IntPtr pebAddress = pbi.PebBaseAddress;
            ReadProcessMemory(hProcess, pebAddress + 0x20, out IntPtr procParams, IntPtr.Size, out _);
            ReadProcessMemory(hProcess, procParams + 0x70, out UNICODE_STRING cmdLine, Marshal.SizeOf<UNICODE_STRING>(), out _);

            byte[] buffer = new byte[cmdLine.Length];
            ReadProcessMemory(hProcess, cmdLine.Buffer, buffer, buffer.Length, out _);

            return Encoding.Unicode.GetString(buffer);
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    private static void EnsureSameBitness(Process process)
    {
        if (!IsSameBitness(process))
        {
            throw new InvalidOperationException("Injector and target process architectures do not match.");
        }
    }

    private static bool IsSameBitness(Process process)
    {
        if (!Environment.Is64BitOperatingSystem)
            return true;

        IsWow64Process(Process.GetCurrentProcess().Handle, out bool isCurrentWow64);
        IsWow64Process(process.Handle, out bool isTargetWow64);

        return isCurrentWow64 == isTargetWow64;
    }

    private const int PROCESS_QUERY_INFORMATION = 0x0400;
    private const int PROCESS_VM_READ = 0x0010;

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr hProcess, int processInformationClass, ref PROCESS_BASIC_INFORMATION pbi, int cb, out int pSize);

    [DllImport("kernel32.dll")]
    private static extern IntPtr OpenProcess(int access, bool inheritHandle, int pid);

    [DllImport("kernel32.dll")]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr baseAddress, out IntPtr buffer, int size, out int read);

    [DllImport("kernel32.dll")]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr baseAddress, out UNICODE_STRING buffer, int size, out int read);

    [DllImport("kernel32.dll")]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr baseAddress, byte[] buffer, int size, out int read);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsWow64Process(IntPtr processHandle, out bool isWow64);

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_BASIC_INFORMATION
    {
        public IntPtr Reserved1;
        public IntPtr PebBaseAddress;
        public IntPtr Reserved2_0;
        public IntPtr Reserved2_1;
        public IntPtr UniquePid;
        public IntPtr Reserved3;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UNICODE_STRING
    {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }
}