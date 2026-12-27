using System.ComponentModel;
using System.Runtime.InteropServices;
using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Power;

namespace ShintView.Windows.Hardware;

internal static class PowerUse
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public static PowerPart Read()
    {
        if (!PInvoke.GetSystemPowerStatus(out var power))
        {
            throw new Win32Exception();
        }

        return new PowerPart
        {
            IsPluggedIn = power.ACLineStatus switch
            {
                0 => false,
                1 => true,
                _ => null,
            },
            SavesEnergy = UsesTheSavingPlan() == true ? true : UsesASavingMode(),
        };
    }

    private static unsafe bool? UsesTheSavingPlan()
    {
        if (PInvoke.PowerGetActiveScheme(null, out var plan) != WIN32_ERROR.ERROR_SUCCESS)
        {
            return null;
        }

        var saves = *plan == PInvoke.GUID_MAX_POWER_SAVINGS;
        PInvoke.LocalFree((HLOCAL)(nint)plan);
        return saves;
    }

    /// <summary>Windows tells the current mode only through a call back, made at once.</summary>
    private static unsafe bool? UsesASavingMode()
    {
        var told = new TaskCompletionSource<EFFECTIVE_POWER_MODE>(TaskCreationOptions.RunContinuationsAsynchronously);
        EFFECTIVE_POWER_MODE_CALLBACK callback = (mode, _) => told.TrySetResult(mode);
        try
        {
            if (PInvoke.PowerRegisterForEffectivePowerModeNotifications(PInvoke.EFFECTIVE_POWER_MODE_V1, callback, null, out var registration).Failed)
            {
                return null;
            }

            var answered = told.Task.Wait(Patience);
            PInvoke.PowerUnregisterFromEffectivePowerModeNotifications(registration);
            GC.KeepAlive(callback);
            return answered ? told.Task.Result is EFFECTIVE_POWER_MODE.EffectivePowerModeBatterySaver or EFFECTIVE_POWER_MODE.EffectivePowerModeBetterBattery : null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }
}
