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

    public static Task<RecycleResult> MoveAsync(CheckedItem item)
    {
        var answer = new TaskCompletionSource<RecycleResult>();
        var thread = new Thread(() =>
        {
            try
            {
                answer.SetResult(Move(item));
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
        if (error == HRESULT.COPYENGINE_E_SHARING_VIOLATION_SRC
            || error == HRESULT.COPYENGINE_E_SHARING_VIOLATION_DEST
            || error.Value is SharingViolation or LockViolation)
        {
            return RecycleResult.InUse;
        }

        return error == HRESULT.COPYENGINE_E_RECYCLE_SIZE_TOO_BIG || error == HRESULT.COPYENGINE_E_RECYCLE_FORCE_NUKE
            ? RecycleResult.TooBigForTheBin
            : error == HRESULT.COPYENGINE_E_RECYCLE_PATH_TOO_LONG ? RecycleResult.TooLongForTheBin
            : RecycleResult.Refused;
    }

    private static unsafe RecycleResult Move(CheckedItem checkedItem)
    {
        var operation = (IFileOperation)new FileOperation();
        operation.SetOperationFlags(
            FILEOPERATION_FLAGS.FOFX_RECYCLEONDELETE
            | FILEOPERATION_FLAGS.FOF_ALLOWUNDO
            | FILEOPERATION_FLAGS.FOF_NO_UI
            | FILEOPERATION_FLAGS.FOF_WANTNUKEWARNING
            | FILEOPERATION_FLAGS.FOF_NO_CONNECTED_ELEMENTS
            | FILEOPERATION_FLAGS.FOFX_EARLYFAILURE);
        var kind = typeof(IShellItem).GUID;
        object item;
        fixed (char* name = checkedItem.Path)
        {
            PInvoke.SHCreateItemFromParsingName(name, null, &kind, out item).ThrowOnFailure();
        }

        var watcher = new Watcher(checkedItem);
        operation.DeleteItem((IShellItem)item, watcher);
        using var guard = new NoToEveryQuestion();
        try
        {
            operation.PerformOperations();
        }
        catch (Exception error) when (error is COMException or OperationCanceledException)
        {
            watcher.Fail((HRESULT)error.HResult);
        }

        return guard.WasAsked && watcher.Result != RecycleResult.Done && File.Exists(checkedItem.Path) | Directory.Exists(checkedItem.Path)
            ? RecycleResult.TooBigForTheBin
            : watcher.Result ?? RecycleResult.Refused;
    }

    // When the bin cannot keep an item, Windows offers to erase it for good. The answer is always no.
    private sealed class NoToEveryQuestion : IDisposable
    {
        private const string Dialog = "#32770";
        private const string FileDialog = "OperationStatusWindow";
        private const int No = 7;
        private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(50);

        private readonly Timer _timer;
        private volatile bool _wasAsked;

        public NoToEveryQuestion() => _timer = new Timer(_ => PInvoke.EnumWindows(Answer, default), null, Pace, Pace);

        public bool WasAsked => _wasAsked;

        public void Dispose() => _timer.Dispose();

        private unsafe BOOL Answer(HWND window, LPARAM parameter)
        {
            uint process;
            Span<char> name = stackalloc char[64];
            if (PInvoke.GetWindowThreadProcessId(window, &process) != 0
                && process == Environment.ProcessId
                && PInvoke.IsWindowVisible(window)
                && name[..PInvoke.GetClassName(window, name)] is Dialog or FileDialog)
            {
                _wasAsked = true;
                PInvoke.PostMessage(window, PInvoke.WM_COMMAND, No, default);
                PInvoke.PostMessage(window, PInvoke.WM_CLOSE, default, default);
            }

            return true;
        }
    }

    private sealed class Watcher(CheckedItem item) : IFileOperationProgressSink
    {
        public RecycleResult? Result { get; private set; }

        public void PreDeleteItem(uint dwFlags, IShellItem psiItem)
        {
            if ((dwFlags & GoesToTheBin) == 0)
            {
                Result = RecycleResult.TooBigForTheBin;
                throw new OperationCanceledException();
            }

            if (RecycleGuard.Identify(item.Path) != item)
            {
                Result = RecycleResult.Changed;
                throw new OperationCanceledException();
            }
        }

        public void PostDeleteItem(uint dwFlags, IShellItem psiItem, HRESULT hrDelete, IShellItem psiNewlyCreated)
        {
            if (Result is not null)
            {
                return;
            }

            Result = hrDelete.Failed ? Explain(hrDelete)
                : psiNewlyCreated is null ? RecycleResult.Erased
                : RecycleResult.Done;
        }

        public void Fail(HRESULT error) => Result ??= Explain(error);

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
