using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using ShintView.Core.Disk;
using ShintView.Core.Disk.Ntfs;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace ShintView.Windows.Disk;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class ProtectedScan(string scanner, string? fingerprint)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    public event Action? Answered;

    public event Action? Ended;

    public DiskTree Run(DiskDrive drive, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        // Kept open until the end, so that nobody can replace the program after its fingerprint was checked.
        using var program = new FileStream(scanner, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (fingerprint is null || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(program), Convert.FromHexString(fingerprint)))
        {
            throw new IOException("The scanner is not the one that came with ShintView.");
        }

        var name = $"ShintView.{Guid.NewGuid():N}";
        using var pipe = Open(name);
        try
        {
            using var process = Start($"{drive.Root[..2]} {name}");
            return Read(drive.Root, pipe, process, progress, cancellation);
        }
        finally
        {
            Ended?.Invoke();
        }
    }

    private static DiskTree Read(
        string root, NamedPipeServerStream pipe, SafeProcessHandle process, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        try
        {
            WaitFor(pipe, process, cancellation);
            using var stopping = cancellation.Register(pipe.Dispose);
            var tree = ScanStreamReader.Read(pipe, root, progress, cancellation);
            PInvoke.WaitForSingleObject(process, (uint)Patience.TotalMilliseconds);
            return tree;
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        {
            pipe.Dispose();
            PInvoke.WaitForSingleObject(process, (uint)Patience.TotalMilliseconds);
            throw new OperationCanceledException(cancellation);
        }
        catch (InvalidDataException error)
        {
            throw new IOException(error.Message, error);
        }
    }

    private static NamedPipeServerStream Open(string name)
    {
        var access = new PipeSecurity();
        access.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        access.AddAccessRule(new PipeAccessRule(
            WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        access.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(
            name,
            PipeDirection.In,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance,
            inBufferSize: 1 << 20,
            outBufferSize: 0,
            access);
    }

    private unsafe SafeProcessHandle Start(string arguments)
    {
        int error;
        fixed (char* verb = "runas", file = scanner, parameters = arguments)
        {
            var request = new SHELLEXECUTEINFOW
            {
                cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                fMask = PInvoke.SEE_MASK_NOCLOSEPROCESS | PInvoke.SEE_MASK_NOASYNC | PInvoke.SEE_MASK_FLAG_NO_UI,
                hwnd = PInvoke.GetForegroundWindow(),
                lpVerb = verb,
                lpFile = file,
                lpParameters = parameters,
            };
            var isStarted = PInvoke.ShellExecuteEx(ref request);
            error = Marshal.GetLastPInvokeError();
            Answered?.Invoke();
            if (isStarted)
            {
                return new SafeProcessHandle(request.hProcess, ownsHandle: true);
            }
        }

        throw error == (int)WIN32_ERROR.ERROR_CANCELLED
            ? new OperationCanceledException()
            : new IOException("The scanner did not start.", new Win32Exception(error));
    }

    private static void WaitFor(NamedPipeServerStream pipe, SafeProcessHandle process, CancellationToken cancellation)
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        waiting.CancelAfter(Patience);
        try
        {
            pipe.WaitForConnectionAsync(waiting.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new IOException("The scanner never answered.");
        }

        if (!PInvoke.GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var client) || client != PInvoke.GetProcessId(process))
        {
            throw new IOException("Another program answered in place of the scanner.");
        }
    }
}
