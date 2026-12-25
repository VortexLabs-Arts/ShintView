using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace ShintView.Windows.Disk;

[SupportedOSPlatform("windows10.0.17763")]
internal static class RecycleBin
{
    private const uint GoesToTheBin = 0x80;
    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);

    internal const FILEOPERATION_FLAGS Flags = FILEOPERATION_FLAGS.FOFX_RECYCLEONDELETE
        | FILEOPERATION_FLAGS.FOF_ALLOWUNDO
        | FILEOPERATION_FLAGS.FOF_NO_UI
        | FILEOPERATION_FLAGS.FOF_WANTNUKEWARNING
        | FILEOPERATION_FLAGS.FOF_NO_CONNECTED_ELEMENTS
        | FILEOPERATION_FLAGS.FOFX_EARLYFAILURE;

    public static Task<RecycleResult> MoveAsync(string path, FILEOPERATION_FLAGS flags = Flags)
    {
        var answer = new TaskCompletionSource<RecycleResult>();
        var thread = new Thread(() =>
        {
            try
            {
                answer.SetResult(Move(path, flags));
            }
            catch (Exception error)
            {
                answer.SetResult(Explain((HRESULT)error.HResult));
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return answer.Task;
    }

    private static RecycleResult Explain(HRESULT error)
    {
        System.Diagnostics.Trace.WriteLine($"Recycle bin answered {error.Value:X8}");
        if (error == HRESULT.COPYENGINE_E_SHARING_VIOLATION_SRC
            || error == HRESULT.COPYENGINE_E_SHARING_VIOLATION_DEST
            || error.Value is SharingViolation or LockViolation)
        {
            return RecycleResult.InUse;
        }

        return error == HRESULT.COPYENGINE_E_RECYCLE_SIZE_TOO_BIG || error == HRESULT.COPYENGINE_E_RECYCLE_FORCE_NUKE
            ? RecycleResult.TooBigForTheBin
            : RecycleResult.Refused;
    }

    private static unsafe RecycleResult Move(string path, FILEOPERATION_FLAGS flags)
    {
        var operation = (IFileOperation)new FileOperation();
        operation.SetOperationFlags(flags);
        var kind = typeof(IShellItem).GUID;
        object item;
        fixed (char* name = path)
        {
            PInvoke.SHCreateItemFromParsingName(name, null, &kind, out item).ThrowOnFailure();
        }

        var watcher = new Watcher();
        operation.DeleteItem((IShellItem)item, watcher);
        try
        {
            operation.PerformOperations();
        }
        catch (Exception error) when (watcher.Result is not null && error is COMException or OperationCanceledException)
        {
        }

        return watcher.Result ?? RecycleResult.Refused;
    }

    // Windows erases for good what does not fit in the bin. It says so just before, and only then.
    private sealed class Watcher : IFileOperationProgressSink
    {
        public RecycleResult? Result { get; private set; }

        public void PreDeleteItem(uint dwFlags, IShellItem psiItem)
        {
            System.Diagnostics.Trace.WriteLine($"Recycle bin before {dwFlags:X8}");
            if ((dwFlags & GoesToTheBin) == 0)
            {
                Result = RecycleResult.TooBigForTheBin;
                throw new OperationCanceledException();
            }
        }

        public void PostDeleteItem(uint dwFlags, IShellItem psiItem, HRESULT hrDelete, IShellItem psiNewlyCreated)
        {
            System.Diagnostics.Trace.WriteLine($"Recycle bin after {dwFlags:X8} {hrDelete.Value:X8}");
            if (Result is not null)
            {
                return;
            }

            Result = hrDelete.Succeeded && psiNewlyCreated is not null ? RecycleResult.Done
                : Explain(hrDelete);
        }

        public void StartOperations()
        {
        }

        public void FinishOperations(HRESULT hrResult)
        {
        }

        public void PreRenameItem(uint dwFlags, IShellItem psiItem, PCWSTR pszNewName)
        {
        }

        public void PostRenameItem(uint dwFlags, IShellItem psiItem, PCWSTR pszNewName, HRESULT hrRename, IShellItem psiNewlyCreated)
        {
        }

        public void PreMoveItem(uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, PCWSTR pszNewName)
        {
        }

        public void PostMoveItem(
            uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, PCWSTR pszNewName, HRESULT hrMove, IShellItem psiNewlyCreated)
        {
        }

        public void PreCopyItem(uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, PCWSTR pszNewName)
        {
        }

        public void PostCopyItem(
            uint dwFlags, IShellItem psiItem, IShellItem psiDestinationFolder, PCWSTR pszNewName, HRESULT hrCopy, IShellItem psiNewlyCreated)
        {
        }

        public void PreNewItem(uint dwFlags, IShellItem psiDestinationFolder, PCWSTR pszNewName)
        {
        }

        public void PostNewItem(
            uint dwFlags,
            IShellItem psiDestinationFolder,
            PCWSTR pszNewName,
            PCWSTR pszTemplateName,
            uint dwFileAttributes,
            HRESULT hrNew,
            IShellItem psiNewItem)
        {
        }

        public void UpdateProgress(uint iWorkTotal, uint iWorkSoFar)
        {
        }

        public void ResetTimer()
        {
        }

        public void PauseTimer()
        {
        }

        public void ResumeTimer()
        {
        }
    }
}
