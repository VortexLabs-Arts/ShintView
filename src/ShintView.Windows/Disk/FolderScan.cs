using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace ShintView.Windows.Disk;

public sealed class FolderScan : IDisposable
{
    private const int BufferLength = 1 << 16;
    private const uint IsNameOfAnotherPlace = 0x2000_0000;
    private const uint ListFolder = 0x0001;
    private const int FewestWorkers = 8;
    private const int MostWorkers = 32;
    private static readonly TimeSpan ReportPace = TimeSpan.FromMilliseconds(100);

    private readonly DiskDrive _drive;
    private readonly IProgress<ScanProgress> _progress;
    private readonly DiskTreeBuilder _tree;
    private readonly bool _hasLinks;
    private readonly SharedFiles _shared = new();
    private readonly BlockingCollection<Folder> _waiting = new(new ConcurrentStack<Folder>());
    private int _pending = 1;
    private int _files;
    private long _bytes;
    private long _lastReport;

    private FolderScan(DiskDrive drive, IProgress<ScanProgress> progress)
    {
        _drive = drive;
        _progress = progress;
        _tree = new DiskTreeBuilder(drive.Root);
        _hasLinks = drive.IsNtfs;
    }

    public static DiskTree Run(DiskDrive drive, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        using var scan = new FolderScan(drive, progress);
        return scan.Run(cancellation);
    }

    public void Dispose() => _waiting.Dispose();

    private DiskTree Run(CancellationToken cancellation)
    {
        var root = new Folder(DiskTree.Root, $@"\\?\{_drive.Root}", Category: null, IsRoot: true);
        if (!Read(root, new Reading(), cancellation))
        {
            throw new IOException($"{_drive.Root} cannot be read.", new Win32Exception());
        }

        Finish();
        var workers = new Task[Math.Clamp(Environment.ProcessorCount * 4, FewestWorkers, MostWorkers)];
        for (var index = 0; index < workers.Length; index++)
        {
            workers[index] = Task.Factory.StartNew(
                () => Work(cancellation), cancellation, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        try
        {
            Task.WaitAll(workers, CancellationToken.None);
        }
        catch (AggregateException) when (cancellation.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellation);
        }
        catch (AggregateException error)
        {
            throw new IOException($"{_drive.Root} cannot be read.", error);
        }

        if (!Directory.Exists(_drive.Root))
        {
            throw new IOException($"{_drive.Root} is gone.");
        }

        _shared.CountOnce(_tree);
        return _tree.Build();
    }

    private void Work(CancellationToken cancellation)
    {
        var reading = new Reading();
        try
        {
            foreach (var folder in _waiting.GetConsumingEnumerable(cancellation))
            {
                Read(folder, reading, cancellation);
                Finish();
            }
        }
        catch
        {
            _waiting.CompleteAdding();
            throw;
        }
    }

    private void Finish()
    {
        if (Interlocked.Decrement(ref _pending) == 0)
        {
            _waiting.CompleteAdding();
        }
    }

    private unsafe bool Read(Folder folder, Reading reading, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var handle = PInvoke.CreateFile(
            folder.Path,
            ListFolder,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_OPEN_REPARSE_POINT,
            null);
        if (handle.IsInvalid)
        {
            return false;
        }

        fixed (byte* start = reading.Buffer)
        {
            while (PInvoke.GetFileInformationByHandleEx(
                (HANDLE)handle.DangerousGetHandle(), FILE_INFO_BY_HANDLE_CLASS.FileIdBothDirectoryInfo, start, BufferLength))
            {
                Describe(folder, start, reading.Entries, cancellation);
                Add(folder, start, reading, cancellation);
            }
        }

        var error = (WIN32_ERROR)Marshal.GetLastPInvokeError();
        return error is WIN32_ERROR.ERROR_NO_MORE_FILES or WIN32_ERROR.ERROR_FILE_NOT_FOUND;
    }

    private static unsafe void Describe(Folder folder, byte* start, List<Entry> entries, CancellationToken cancellation)
    {
        entries.Clear();
        for (var item = (FILE_ID_BOTH_DIR_INFO*)start; ; item = (FILE_ID_BOTH_DIR_INFO*)((byte*)item + item->NextEntryOffset))
        {
            // Asking Windows for the size of a compressed file can take long: hundreds of them fit in one buffer.
            cancellation.ThrowIfCancellationRequested();
            var name = new ReadOnlySpan<char>(&item->FileName, (int)item->FileNameLength / sizeof(char));
            if (name is not ("." or ".."))
            {
                entries.Add(Describe(folder, item, name) with { Name = (int)((byte*)&item->FileName - start), NameLength = name.Length });
            }

            if (item->NextEntryOffset == 0)
            {
                break;
            }
        }
    }

    private static unsafe Entry Describe(Folder folder, FILE_ID_BOTH_DIR_INFO* item, ReadOnlySpan<char> name)
    {
        var attributes = (FileAttributes)item->FileAttributes;
        var pointsElsewhere = attributes.HasFlag(FileAttributes.ReparsePoint) && (item->EaSize & IsNameOfAnotherPlace) != 0;
        var entry = new Entry
        {
            Id = item->FileId,
            Modified = item->LastWriteTime > 0 ? DateTime.FromFileTimeUtc(item->LastWriteTime) : default,
            Kinds = pointsElsewhere ? NodeKinds.Link : NodeKinds.None,
        };
        if (attributes.HasFlag(FileAttributes.Directory))
        {
            return entry with
            {
                Kinds = entry.Kinds | NodeKinds.Folder,
                Category = FileClassifier.OfFolder(name, folder.Category, folder.IsRoot),
                IsRead = !pointsElsewhere && !OnlineFiles.IsListedOnline(attributes),
            };
        }

        var isOnline = OnlineFiles.IsOnlineOnly(attributes);
        var size = pointsElsewhere ? 0 : item->AllocationSize;
        if (size > 0 && !isOnline && (attributes & (FileAttributes.Compressed | FileAttributes.SparseFile)) != 0)
        {
            size = SizeOnDisk(Path.Join(folder.Path, name)) ?? size;
        }

        return entry with
        {
            Kinds = isOnline ? entry.Kinds | NodeKinds.OnlineOnly : entry.Kinds,
            Category = FileClassifier.OfFile(name, folder.Category),
            Size = size,
        };
    }

    private unsafe void Add(Folder folder, byte* start, Reading reading, CancellationToken cancellation)
    {
        reading.Folders.Clear();
        lock (_tree)
        {
            cancellation.ThrowIfCancellationRequested();
            foreach (var entry in reading.Entries)
            {
                var name = new ReadOnlySpan<char>(start + entry.Name, entry.NameLength);
                if ((entry.Kinds & NodeKinds.Folder) != 0)
                {
                    var node = _tree.AddFolder(folder.Node, name, entry.Modified);
                    if (entry.IsRead)
                    {
                        reading.Folders.Add(new Folder(node, Path.Join(folder.Path, name), entry.Category, IsRoot: false));
                    }
                }
                else
                {
                    AddFile(folder, name, entry);
                }
            }
        }

        Interlocked.Add(ref _pending, reading.Folders.Count);
        foreach (var next in reading.Folders)
        {
            _waiting.Add(next, cancellation);
        }

        Report();
    }

    private void AddFile(Folder folder, ReadOnlySpan<char> name, Entry entry)
    {
        var node = _tree.AddFile(
            folder.Node, name, entry.Size, entry.Modified, entry.Category ?? FileCategory.Other, entry.Kinds);
        _files++;
        if (!_hasLinks || _shared.IsNew(entry.Id, node))
        {
            _bytes += entry.Size;
        }
    }

    private static long? SizeOnDisk(string path)
    {
        var low = PInvoke.GetCompressedFileSize(path, out var high);
        return low == PInvoke.INVALID_FILE_SIZE && Marshal.GetLastPInvokeError() != 0 ? null : ((long)high << 32) | low;
    }

    private void Report()
    {
        var last = Interlocked.Read(ref _lastReport);
        var now = Environment.TickCount64;
        if (now - last >= ReportPace.TotalMilliseconds && Interlocked.CompareExchange(ref _lastReport, now, last) == last)
        {
            var percent = 100.0 * Interlocked.Read(ref _bytes) / Math.Max(1, _drive.Used);
            _progress.Report(new ScanProgress(Volatile.Read(ref _files), Math.Min(percent, 99)));
        }
    }

    private sealed record Folder(int Node, string Path, FileCategory? Category, bool IsRoot);

    private readonly record struct Entry
    {
        public int Name { get; init; }

        public int NameLength { get; init; }

        public long Id { get; init; }

        public long Size { get; init; }

        public DateTime Modified { get; init; }

        public FileCategory? Category { get; init; }

        public NodeKinds Kinds { get; init; }

        public bool IsRead { get; init; }
    }

    private sealed class Reading
    {
        public byte[] Buffer { get; } = new byte[BufferLength];

        public List<Entry> Entries { get; } = [];

        public List<Folder> Folders { get; } = [];
    }
}
