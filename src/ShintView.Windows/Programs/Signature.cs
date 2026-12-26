using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.WinTrust;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
internal static partial class Signature
{
    private const int LongestName = 256;

    public static unsafe string? SignerOf(string path)
    {
        fixed (char* name = path)
        {
            var file = new WINTRUST_FILE_INFO { cbStruct = (uint)sizeof(WINTRUST_FILE_INFO), pcwszFilePath = name };
            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)sizeof(WINTRUST_DATA),
                dwUIChoice = WINTRUST_DATA_UICHOICE.WTD_UI_NONE,
                fdwRevocationChecks = WINTRUST_DATA_REVOCATION_CHECKS.WTD_REVOKE_NONE,
                dwUnionChoice = WINTRUST_DATA_UNION_CHOICE.WTD_CHOICE_FILE,
                dwStateAction = WINTRUST_DATA_STATE_ACTION.WTD_STATEACTION_VERIFY,
                dwProvFlags = WINTRUST_DATA_PROVIDER_FLAGS.WTD_CACHE_ONLY_URL_RETRIEVAL | WINTRUST_DATA_PROVIDER_FLAGS.WTD_REVOCATION_CHECK_NONE,
            };
            data.Anonymous.pFile = &file;
            var action = PInvoke.WINTRUST_ACTION_GENERIC_VERIFY_V2;
            try
            {
                return PInvoke.WinVerifyTrust(HWND.Null, &action, &data) == 0 ? SignerOf(data.hWVTStateData) : null;
            }
            finally
            {
                data.dwStateAction = WINTRUST_DATA_STATE_ACTION.WTD_STATEACTION_CLOSE;
                _ = PInvoke.WinVerifyTrust(HWND.Null, &action, &data);
            }
        }
    }

    private static unsafe string? SignerOf(HANDLE state)
    {
        var provider = PInvoke.WTHelperProvDataFromStateData(state);
        var signer = provider is null ? null : (CRYPT_PROVIDER_SGNR*)GetSigner(provider, 0, 0, 0);
        if (signer is null || signer->csCertChain == 0)
        {
            return null;
        }

        var name = stackalloc char[LongestName];
        var length = PInvoke.CertGetNameString(signer->pasCertChain[0].pCert, PInvoke.CERT_NAME_SIMPLE_DISPLAY_TYPE, 0, null, name, LongestName);
        return length > 1 ? new string(name, 0, (int)length - 1) : null;
    }

    // CsWin32 gives this function a first parameter that does not match what the function before it returns.
    [LibraryImport("wintrust.dll", EntryPoint = "WTHelperGetProvSignerFromChain")]
    private static unsafe partial nint GetSigner(void* provider, uint signer, int isCounterSigner, uint counterSigner);
}
