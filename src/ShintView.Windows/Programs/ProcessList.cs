using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ShintView.Windows.Programs;

internal readonly record struct ProcessKey(int Id, long Created);

internal sealed record RunningProcess(
    ProcessKey Key, int ParentId, int SessionId, string ImageName, long ProcessorTicks, long MemoryBytes, long DiskBytes);

internal static partial class ProcessList
{
    private const int SystemProcessInformation = 5;
    private const int TooSmall = unchecked((int)0xC0000004);

    private static int _size = 512 * 1024;

    public static unsafe List<RunningProcess> Read()
    {
        while (true)
        {
            var buffer = NativeMemory.Alloc((nuint)_size);
            try
            {
                var status = NtQuerySystemInformation(SystemProcessInformation, buffer, _size, out var needed);
                if (status == TooSmall)
                {
                    _size = needed + (needed / 4);
                    continue;
                }

                return status == 0 ? Parse((byte*)buffer) : throw new Win32Exception(status, "NtQuerySystemInformation");
            }
            finally
            {
                NativeMemory.Free(buffer);
            }
        }
    }

    private static unsafe List<RunningProcess> Parse(byte* entry)
    {
        var processes = new List<RunningProcess>(256);
        while (true)
        {
            var info = (Entry*)entry;
            var id = (int)info->ProcessId;
            if (id != 0)
            {
                processes.Add(new RunningProcess(
                    new ProcessKey(id, info->Created),
                    (int)info->ParentId,
                    (int)info->SessionId,
                    info->Name is null ? "System" : new string(info->Name, 0, info->NameLength / sizeof(char)),
                    info->UserTime + info->KernelTime,
                    info->PrivateWorkingSet,
                    info->ReadBytes + info->WrittenBytes));
            }

            if (info->NextOffset == 0)
            {
                return processes;
            }

            entry += info->NextOffset;
        }
    }

    [LibraryImport("ntdll.dll")]
    private static unsafe partial int NtQuerySystemInformation(int kind, void* buffer, int size, out int needed);

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private unsafe struct Entry
    {
        [FieldOffset(0)]
        public uint NextOffset;

        [FieldOffset(8)]
        public long PrivateWorkingSet;

        [FieldOffset(32)]
        public long Created;

        [FieldOffset(40)]
        public long UserTime;

        [FieldOffset(48)]
        public long KernelTime;

        [FieldOffset(56)]
        public ushort NameLength;

        [FieldOffset(64)]
        public char* Name;

        [FieldOffset(80)]
        public nint ProcessId;

        [FieldOffset(88)]
        public nint ParentId;

        [FieldOffset(100)]
        public uint SessionId;

        [FieldOffset(232)]
        public long ReadBytes;

        [FieldOffset(240)]
        public long WrittenBytes;
    }
}
