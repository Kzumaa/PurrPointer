using System;
using System.Runtime.InteropServices;

namespace PurrPointer
{
    /// <summary>
    /// Reads the Windows master audio endpoint volume (0.0 - 1.0) and mute state
    /// using exact Windows Core Audio COM vtable layout (endpointvolume.h).
    /// Caches the COM endpoint for microsecond-fast polling with zero GC allocations.
    /// </summary>
    internal sealed class AudioVolumeReader : IDisposable
    {
        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");

        private IMMDeviceEnumerator _enumerator;
        private IMMDevice _device;
        private IAudioEndpointVolume _endpoint;

        public bool TryGetMasterVolume(out float level0To1, out bool isMuted)
        {
            level0To1 = 0.5f;
            isMuted = false;

            if (!EnsureEndpoint())
            {
                return false;
            }

            try
            {
                float vol;
                int mutedInt;
                int hrVol = _endpoint.GetMasterVolumeLevelScalar(out vol);
                int hrMute = _endpoint.GetMute(out mutedInt);

                if (hrVol != 0 || hrMute != 0)
                {
                    // Default audio device may have changed (e.g. headphones plugged in); re-acquire once
                    ReleaseEndpoint();
                    if (!EnsureEndpoint()) return false;
                    hrVol = _endpoint.GetMasterVolumeLevelScalar(out vol);
                    hrMute = _endpoint.GetMute(out mutedInt);
                    if (hrVol != 0 || hrMute != 0) return false;
                }

                level0To1 = Math.Max(0f, Math.Min(1f, vol));
                isMuted = (mutedInt != 0);
                return true;
            }
            catch
            {
                ReleaseEndpoint();
                return false;
            }
        }

        private bool EnsureEndpoint()
        {
            if (_endpoint != null) return true;

            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                if (enumType == null) return false;

                _enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType);
                int hr = _enumerator.GetDefaultAudioEndpoint(0, 1, out _device); // eRender=0, eMultimedia=1
                if (hr != 0 || _device == null)
                {
                    ReleaseEndpoint();
                    return false;
                }

                Guid iid = IID_IAudioEndpointVolume;
                object obj;
                hr = _device.Activate(ref iid, 23, IntPtr.Zero, out obj); // CLSCTX_ALL=23
                if (hr != 0 || obj == null)
                {
                    ReleaseEndpoint();
                    return false;
                }

                _endpoint = (IAudioEndpointVolume)obj;
                return true;
            }
            catch
            {
                ReleaseEndpoint();
                return false;
            }
        }

        private void ReleaseEndpoint()
        {
            if (_endpoint != null) { try { Marshal.ReleaseComObject(_endpoint); } catch { } _endpoint = null; }
            if (_device != null) { try { Marshal.ReleaseComObject(_device); } catch { } _device = null; }
            if (_enumerator != null) { try { Marshal.ReleaseComObject(_enumerator); } catch { } _enumerator = null; }
        }

        public void Dispose()
        {
            ReleaseEndpoint();
        }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        // Exact vtable layout from Windows SDK endpointvolume.h (IUnknown has slots 0..2):
        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr pNotify);                      // slot 3 (1)
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr pNotify);                    // slot 4 (2)
            [PreserveSig] int GetChannelCount(out uint pnChannelCount);                         // slot 5 (3)
            [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext); // slot 6 (4)
            [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventCtx); // slot 7 (5)
            [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);                        // slot 8 (6)
            [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);                    // slot 9 (7) <-- EXACT!
            [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid g); // slot 10 (8)
            [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLvl, ref Guid g);// slot 11 (9)
            [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);        // slot 12 (10)
            [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);    // slot 13 (11)
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid g);  // slot 14 (12)
            [PreserveSig] int GetMute(out int pbMute);                                          // slot 15 (13) <-- EXACT!
        }
    }
}
