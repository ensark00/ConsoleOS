using System.Runtime.InteropServices;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;

namespace ConsoleOS.Windows.Platform;

public sealed class CoreAudioService : IAudioService
{
    private static readonly Guid ClsidMmDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private static readonly PropertyKey PkeyDeviceFriendlyName = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);

    public int GetMasterVolumePercent()
    {
        return WithEndpointVolume(0 /* eRender */, vol =>
        {
            vol.GetMasterVolumeLevelScalar(out float scalar);
            return (int)Math.Round(scalar * 100f);
        }, 50);
    }

    public void SetMasterVolumePercent(int percent)
    {
        float scalar = Math.Clamp(percent, 0, 100) / 100f;
        WithEndpointVolume(0 /* eRender */, vol =>
        {
            var ctx = Guid.Empty;
            vol.SetMasterVolumeLevelScalar(scalar, ref ctx);
            return true;
        }, false);
    }

    public bool IsMasterMuted()
    {
        return WithEndpointVolume(0, vol =>
        {
            vol.GetMute(out bool muted);
            return muted;
        }, false);
    }

    public void SetMasterMuted(bool muted)
    {
        WithEndpointVolume(0, vol =>
        {
            var ctx = Guid.Empty;
            vol.SetMute(muted, ref ctx);
            return true;
        }, false);
    }

    public bool IsMicrophoneMuted()
    {
        return WithEndpointVolume(1 /* eCapture */, vol =>
        {
            vol.GetMute(out bool muted);
            return muted;
        }, false);
    }

    public void SetMicrophoneMuted(bool muted)
    {
        WithEndpointVolume(1 /* eCapture */, vol =>
        {
            var ctx = Guid.Empty;
            vol.SetMute(muted, ref ctx);
            return true;
        }, false);
    }

    public IReadOnlyList<AudioDeviceInfo> GetOutputDevices()
    {
        var results = new List<AudioDeviceInfo>();
        IMMDeviceEnumerator? enumerator = null;
        IMMDeviceCollection? collection = null;
        IMMDevice? defaultDev = null;

        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null) return results;
            enumerator = (IMMDeviceEnumerator?)Activator.CreateInstance(type);
            if (enumerator is null) return results;

            string? defaultId = null;
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out defaultDev) == 0 && defaultDev is not null)
                defaultDev.GetId(out defaultId);

            if (enumerator.EnumAudioEndpoints(0, 1 /* DEVICE_STATE_ACTIVE */, out collection) == 0 && collection is not null)
            {
                collection.GetCount(out uint count);
                for (uint i = 0; i < count; i++)
                {
                    if (collection.Item(i, out var dev) != 0 || dev is null) continue;
                    try
                    {
                        dev.GetId(out var id);
                        var name = ReadFriendlyName(dev) ?? id;
                        results.Add(new AudioDeviceInfo
                        {
                            Id = id,
                            Name = name,
                            IsDefault = string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)
                        });
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(dev);
                    }
                }
            }
        }
        catch { }
        finally
        {
            if (defaultDev is not null) Marshal.ReleaseComObject(defaultDev);
            if (collection is not null) Marshal.ReleaseComObject(collection);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }

        return results;
    }

    public bool TrySetDefaultOutputDevice(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return false;
        object? policyConfig = null;
        try
        {
            var clsid = new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
            var type = Type.GetTypeFromCLSID(clsid);
            if (type is null) return false;
            policyConfig = Activator.CreateInstance(type);
            if (policyConfig is IPolicyConfigVista cfg)
            {
                int r0 = cfg.SetDefaultEndpoint(deviceId, 0);
                int r1 = cfg.SetDefaultEndpoint(deviceId, 1);
                int r2 = cfg.SetDefaultEndpoint(deviceId, 2);
                return r0 == 0 && r1 == 0 && r2 == 0;
            }
        }
        catch { }
        finally
        {
            if (policyConfig is not null && Marshal.IsComObject(policyConfig))
                Marshal.ReleaseComObject(policyConfig);
        }
        return false;
    }

    public void SendMediaPlayPause() => SendVirtualKey(0xB3 /* VK_MEDIA_PLAY_PAUSE */);
    public void SendMediaNext() => SendVirtualKey(0xB0 /* VK_MEDIA_NEXT_TRACK */);
    public void SendMediaPrevious() => SendVirtualKey(0xB1 /* VK_MEDIA_PREV_TRACK */);

    private static void SendVirtualKey(byte vk)
    {
        keybd_event(vk, 0, 0, 0);
        keybd_event(vk, 0, 2 /* KEYEVENTF_KEYUP */, 0);
    }

    private static string? ReadFriendlyName(IMMDevice dev)
    {
        if (dev.OpenPropertyStore(0 /* STGM_READ */, out var store) != 0 || store is null)
            return null;
        try
        {
            var key = PkeyDeviceFriendlyName;
            if (store.GetValue(ref key, out var prop) == 0 && prop.pwszVal != nint.Zero)
                return Marshal.PtrToStringUni(prop.pwszVal);
        }
        catch { }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
        return null;
    }

    private static T WithEndpointVolume<T>(int dataFlow, Func<IAudioEndpointVolume, T> action, T fallback)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        object? epObj = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null) return fallback;
            enumerator = (IMMDeviceEnumerator?)Activator.CreateInstance(type);
            if (enumerator is null) return fallback;
            if (enumerator.GetDefaultAudioEndpoint(dataFlow, 1 /* eMultimedia */, out device) != 0 || device is null)
                return fallback;

            var iid = IidIAudioEndpointVolume;
            if (device.Activate(ref iid, 23 /* CLSCTX_ALL */, nint.Zero, out epObj) != 0 || epObj is not IAudioEndpointVolume vol)
                return fallback;

            return action(vol);
        }
        catch
        {
            return fallback;
        }
        finally
        {
            if (epObj is not null && Marshal.IsComObject(epObj)) Marshal.ReleaseComObject(epObj);
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid fmtid;
        public uint pid;
        public PropertyKey(Guid f, uint p) { fmtid = f; pid = p; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public nint pwszVal;
        public nint extra;
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection? ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? ppEndpoint);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        int GetCount(out uint pcDevices);
        int Item(uint nDevice, out IMMDevice? ppDevice);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, nint pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object? ppInterface);
        int OpenPropertyStore(int stgmAccess, out IPropertyStore? ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        int GetCount(out uint cProps);
        int GetAt(uint iProp, out PropertyKey pkey);
        int GetValue(ref PropertyKey key, out PropVariant pv);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(nint pNotify);
        int UnregisterControlChangeNotify(nint pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    [ComImport, Guid("568b9108-44bf-40b4-9006-86afe5b5a620"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfigVista
    {
        int GetMixFormat(string pszDeviceName, nint ppFormat);
        int GetDeviceFormat(string pszDeviceName, int bDefault, nint ppFormat);
        int ResetDeviceFormat(string pszDeviceName);
        int SetDeviceFormat(string pszDeviceName, nint pEndpointFormat, nint mixFormat);
        int GetProcessingPeriod(string pszDeviceName, int bDefault, nint pmftDefaultPeriod, nint pmftMinimumPeriod);
        int SetProcessingPeriod(string pszDeviceName, nint pmftPeriod);
        int GetShareMode(string pszDeviceName, nint pMode);
        int SetShareMode(string pszDeviceName, nint mode);
        int GetPropertyValue(string pszDeviceName, int bFxStore, nint key, nint pv);
        int SetPropertyValue(string pszDeviceName, int bFxStore, nint key, nint pv);
        int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
    }
}
