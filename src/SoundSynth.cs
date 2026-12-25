using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PurrPointer
{
    public enum CatSoundKind
    {
        MeowLow,
        MeowMid,
        MeowHigh,
        Chirp,
        Purr,
        SleepPurr,
        PawLeft,
        PawRight,
        PounceHop,
        DragSlide,
        ScrollTick,
        DizzyFlop
    }

    /// <summary>
    /// Audio engine combining real embedded cat meow WAV assets (low/medium/high volume ranges)
    /// with lightweight procedural DSP sound effects, all scaled smoothly by settings.Volume.
    /// </summary>
    internal sealed class SoundSynth : IDisposable
    {
        private const int SampleRate = 22050;
        private readonly Random _rng = new Random();

        private byte[][] _meowLow;
        private GCHandle[] _meowLowHandles;

        private byte[][] _meowMid;
        private GCHandle[] _meowMidHandles;

        private byte[][] _meowHigh;
        private GCHandle[] _meowHighHandles;

        private byte[] _chirp;
        private GCHandle _chirpHandle;

        private byte[] _purr;
        private GCHandle _purrHandle;

        private byte[] _sleepPurr;
        private GCHandle _sleepPurrHandle;

        private byte[] _pawLeft;
        private GCHandle _pawLeftHandle;

        private byte[] _pawRight;
        private GCHandle _pawRightHandle;

        private byte[] _pounceHop;
        private GCHandle _pounceHopHandle;

        private byte[] _dragSlide;
        private GCHandle _dragSlideHandle;

        private byte[] _scrollTick;
        private GCHandle _scrollTickHandle;

        private byte[] _dizzyFlop;
        private GCHandle _dizzyFlopHandle;

        private float _builtVolume = -1f;
        private DateTime _lastSoundTime = DateTime.MinValue;
        private DateTime _lastPurrTime = DateTime.MinValue;
        private DateTime _lastScrollTime = DateTime.MinValue;

        public void EnsureVolume(float volume)
        {
            float clamped = Math.Max(0f, Math.Min(1f, volume));
            if (Math.Abs(clamped - _builtVolume) < 0.03f && _meowMid != null)
            {
                return;
            }

            ReleaseHandles();
            _builtVolume = clamped;

            // Load real level-balanced cat meow WAV clips (with volume scaling applied cleanly to PCM samples)
            LoadMeowGroup(
                new string[] { "meow_low_1.wav", "meow_low_2.wav" },
                clamped,
                out _meowLow,
                out _meowLowHandles);

            LoadMeowGroup(
                new string[] { "meow_mid_1.wav" },
                clamped,
                out _meowMid,
                out _meowMidHandles);

            LoadMeowGroup(
                new string[] { "meow_high_1.wav" },
                clamped,
                out _meowHigh,
                out _meowHighHandles);

            _chirp = BuildChirpWav(clamped);
            _chirpHandle = GCHandle.Alloc(_chirp, GCHandleType.Pinned);

            _purr = BuildPurrWav(clamped, 0.95f, 0.56f);
            _purrHandle = GCHandle.Alloc(_purr, GCHandleType.Pinned);

            _sleepPurr = BuildPurrWav(clamped, 1.35f, 0.28f);
            _sleepPurrHandle = GCHandle.Alloc(_sleepPurr, GCHandleType.Pinned);

            _pawLeft = BuildPawTapWav(clamped, 310.0, 108.0);
            _pawLeftHandle = GCHandle.Alloc(_pawLeft, GCHandleType.Pinned);

            _pawRight = BuildPawTapWav(clamped, 370.0, 134.0);
            _pawRightHandle = GCHandle.Alloc(_pawRight, GCHandleType.Pinned);

            _pounceHop = BuildPounceWav(clamped);
            _pounceHopHandle = GCHandle.Alloc(_pounceHop, GCHandleType.Pinned);

            _dragSlide = BuildDragSlideWav(clamped);
            _dragSlideHandle = GCHandle.Alloc(_dragSlide, GCHandleType.Pinned);

            _scrollTick = BuildScrollTickWav(clamped);
            _scrollTickHandle = GCHandle.Alloc(_scrollTick, GCHandleType.Pinned);

            _dizzyFlop = BuildDizzyFlopWav(clamped);
            _dizzyFlopHandle = GCHandle.Alloc(_dizzyFlop, GCHandleType.Pinned);
        }

        private void LoadMeowGroup(string[] fileNames, float volume, out byte[][] buffers, out GCHandle[] handles)
        {
            buffers = new byte[fileNames.Length][];
            handles = new GCHandle[fileNames.Length];

            for (int i = 0; i < fileNames.Length; i++)
            {
                byte[] raw = ReadWavAssetBytes(fileNames[i]);
                if (raw != null && raw.Length > 44)
                {
                    buffers[i] = ScalePcm16Wav(raw, volume);
                }
                else
                {
                    // Safe fallback if resource is missing
                    buffers[i] = BuildChirpWav(volume);
                }
                handles[i] = GCHandle.Alloc(buffers[i], GCHandleType.Pinned);
            }
        }

        private static byte[] ReadWavAssetBytes(string fileName)
        {
            // 1. Optional override: sounds\<fileName> next to PurrPointer.exe
            try
            {
                string exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (!string.IsNullOrEmpty(exeDir))
                {
                    string diskPath = Path.Combine(Path.Combine(exeDir, "sounds"), fileName);
                    if (File.Exists(diskPath))
                    {
                        return File.ReadAllBytes(diskPath);
                    }
                }
            }
            catch { }

            // 2. Embedded manifest resource inside PurrPointer.exe
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(fileName))
                {
                    if (s != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            s.CopyTo(ms);
                            return ms.ToArray();
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        private static byte[] ScalePcm16Wav(byte[] wavBytes, float volume)
        {
            byte[] copy = new byte[wavBytes.Length];
            Buffer.BlockCopy(wavBytes, 0, copy, 0, wavBytes.Length);

            // Locate the RIFF "data" chunk cleanly (ffmpeg can include LIST/INFO chunks before data)
            int pos = 12;
            while (pos + 8 <= copy.Length)
            {
                string chunkId = "" + (char)copy[pos] + (char)copy[pos + 1] + (char)copy[pos + 2] + (char)copy[pos + 3];
                int chunkSize = BitConverter.ToInt32(copy, pos + 4);
                int dataStart = pos + 8;

                if (chunkId == "data")
                {
                    int dataEnd = Math.Min(copy.Length, dataStart + chunkSize);
                    for (int i = dataStart; i + 1 < dataEnd; i += 2)
                    {
                        short sample = (short)(copy[i] | (copy[i + 1] << 8));
                        int scaled = (int)Math.Round(sample * volume);
                        if (scaled > 32767) scaled = 32767;
                        if (scaled < -32768) scaled = -32768;
                        copy[i] = (byte)(scaled & 0xFF);
                        copy[i + 1] = (byte)((scaled >> 8) & 0xFF);
                    }
                    break;
                }

                if (chunkSize < 0) break;
                pos = dataStart + chunkSize + (chunkSize & 1);
            }
            return copy;
        }

        public void Play(CatSoundKind kind, AppSettings settings, bool force)
        {
            if (settings == null || !settings.SoundEnabled || settings.Volume <= 0.01f)
            {
                return;
            }
            if ((kind == CatSoundKind.PawLeft || kind == CatSoundKind.PawRight || kind == CatSoundKind.ScrollTick)
                && !settings.ClickSoundEnabled && !force)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            if (!force)
            {
                double msSinceLast = (now - _lastSoundTime).TotalMilliseconds;
                if ((kind == CatSoundKind.PawLeft || kind == CatSoundKind.PawRight) && msSinceLast < 60) return;
                if (kind == CatSoundKind.ScrollTick && (now - _lastScrollTime).TotalMilliseconds < 65) return;
                if (kind == CatSoundKind.Chirp && msSinceLast < 180) return;
                if ((kind == CatSoundKind.MeowLow || kind == CatSoundKind.MeowMid || kind == CatSoundKind.MeowHigh) && msSinceLast < 260) return;
                if (kind == CatSoundKind.Purr && (now - _lastPurrTime).TotalMilliseconds < 900) return;
                if (kind == CatSoundKind.SleepPurr && (now - _lastPurrTime).TotalMilliseconds < 2300) return;
            }

            EnsureVolume(settings.Volume);

            IntPtr ptr = IntPtr.Zero;
            if (kind == CatSoundKind.MeowLow && _meowLowHandles != null && _meowLowHandles.Length > 0)
            {
                ptr = _meowLowHandles[_rng.Next(_meowLowHandles.Length)].AddrOfPinnedObject();
            }
            else if (kind == CatSoundKind.MeowMid && _meowMidHandles != null && _meowMidHandles.Length > 0)
            {
                ptr = _meowMidHandles[_rng.Next(_meowMidHandles.Length)].AddrOfPinnedObject();
            }
            else if (kind == CatSoundKind.MeowHigh && _meowHighHandles != null && _meowHighHandles.Length > 0)
            {
                ptr = _meowHighHandles[_rng.Next(_meowHighHandles.Length)].AddrOfPinnedObject();
            }
            else if (kind == CatSoundKind.Chirp) ptr = _chirpHandle.AddrOfPinnedObject();
            else if (kind == CatSoundKind.Purr) { ptr = _purrHandle.AddrOfPinnedObject(); _lastPurrTime = now; }
            else if (kind == CatSoundKind.SleepPurr) { ptr = _sleepPurrHandle.AddrOfPinnedObject(); _lastPurrTime = now; }
            else if (kind == CatSoundKind.PawLeft) ptr = _pawLeftHandle.AddrOfPinnedObject();
            else if (kind == CatSoundKind.PawRight) ptr = _pawRightHandle.AddrOfPinnedObject();
            else if (kind == CatSoundKind.PounceHop) ptr = _pounceHopHandle.AddrOfPinnedObject();
            else if (kind == CatSoundKind.DragSlide) ptr = _dragSlideHandle.AddrOfPinnedObject();
            else if (kind == CatSoundKind.ScrollTick) { ptr = _scrollTickHandle.AddrOfPinnedObject(); _lastScrollTime = now; }
            else if (kind == CatSoundKind.DizzyFlop) ptr = _dizzyFlopHandle.AddrOfPinnedObject();

            if (ptr != IntPtr.Zero)
            {
                _lastSoundTime = now;
                NativeMethods.PlaySound(
                    ptr,
                    IntPtr.Zero,
                    NativeMethods.SND_MEMORY | NativeMethods.SND_ASYNC | NativeMethods.SND_NODEFAULT);
            }
        }

        private byte[] BuildChirpWav(float volume)
        {
            double durationSec = 0.14;
            int count = (int)(SampleRate * durationSec);
            short[] samples = new short[count];
            double phase = 0.0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double freq = 480.0 + 420.0 * Math.Pow(t, 0.72);
                phase += freq / SampleRate;
                if (phase >= 1.0) phase -= Math.Floor(phase);

                double trill = 0.74 + 0.26 * Math.Sin(2.0 * Math.PI * 32.0 * i / SampleRate);
                double tone = Math.Sin(2.0 * Math.PI * phase) * 0.75 + Math.Sin(4.0 * Math.PI * phase) * 0.25;
                double env = Math.Pow(Math.Sin(Math.PI * t), 0.72);
                samples[i] = ToPcm16(tone * trill * env * volume * 0.42);
            }
            return EncodeWav(samples);
        }

        private byte[] BuildPurrWav(float volume, float durationSec, float gain)
        {
            int count = (int)(SampleRate * durationSec);
            short[] samples = new short[count];
            Random r = new Random(4217);
            double lp1 = 0, lp2 = 0, lp3 = 0;
            double humPhase = 0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double sec = (double)i / SampleRate;

                double pulse = 0.5 + 0.5 * Math.Sin(2.0 * Math.PI * 24.5 * sec);
                pulse = 0.18 + 0.82 * Math.Pow(pulse, 1.8);
                double breathSwell = 0.65 + 0.35 * Math.Sin(Math.PI * t);

                double n = r.NextDouble() * 2.0 - 1.0;
                lp1 = lp1 * 0.88 + n * 0.12;
                lp2 = lp2 * 0.86 + lp1 * 0.14;
                lp3 = lp3 * 0.82 + lp2 * 0.18;

                humPhase += 78.0 / SampleRate;
                double hum = Math.Sin(2.0 * Math.PI * humPhase) * 0.35 +
                             Math.Sin(4.0 * Math.PI * humPhase) * 0.16;

                double env;
                if (t < 0.18) env = t / 0.18;
                else if (t > 0.78) env = (1.0 - t) / 0.22;
                else env = 1.0;

                double val = (lp3 * 2.4 + hum * 0.45) * pulse * breathSwell * env * volume * gain;
                samples[i] = ToPcm16(val);
            }
            return EncodeWav(samples);
        }

        private byte[] BuildPawTapWav(float volume, double startHz, double endHz)
        {
            double durationSec = 0.052;
            int count = (int)(SampleRate * durationSec);
            short[] samples = new short[count];
            double phase = 0.0;
            Random r = new Random((int)startHz);
            double noiseLp = 0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double freq = (startHz - endHz) * Math.Exp(-t * 6.0) + endHz;
                phase += freq / SampleRate;

                double tone = Math.Sin(2.0 * Math.PI * phase) * 0.82 + Math.Sin(4.0 * Math.PI * phase) * 0.18;
                double n = r.NextDouble() * 2.0 - 1.0;
                noiseLp = noiseLp * 0.65 + n * 0.35;
                double snap = noiseLp * Math.Exp(-t * 28.0) * 0.35;

                double env = Math.Sin(Math.PI * Math.Min(1.0, t * 7.0)) * Math.Exp(-t * 5.5);
                samples[i] = ToPcm16((tone + snap) * env * volume * 0.34);
            }
            return EncodeWav(samples);
        }

        private byte[] BuildPounceWav(float volume)
        {
            double durationSec = 0.18;
            int count = (int)(SampleRate * durationSec);
            short[] samples = new short[count];
            double phase = 0.0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double freq = 260.0 + 440.0 * Math.Sin(t * Math.PI * 0.72) + 60.0 * Math.Sin(t * Math.PI * 6.0);
                phase += freq / SampleRate;
                double tone = Math.Sin(2.0 * Math.PI * phase) * 0.8 + Math.Sin(4.0 * Math.PI * phase) * 0.2;
                double env = Math.Sin(Math.PI * Math.Min(1.0, t * 5.0)) * Math.Exp(-t * 3.2);
                samples[i] = ToPcm16(tone * env * volume * 0.38);
            }
            return EncodeWav(samples);
        }

        private byte[] BuildDragSlideWav(float volume)
        {
            double durationSec = 0.095;
            int count = (int)(SampleRate * durationSec);
            short[] samples = new short[count];
            Random r = new Random(918);
            double bp = 0, bp2 = 0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double n = r.NextDouble() * 2.0 - 1.0;
                bp = ApplyResonator(n, 1450.0 - 400.0 * t, 0.82, ref bp, ref bp2);
                double env = Math.Sin(Math.PI * t);
                samples[i] = ToPcm16(bp * env * volume * 0.22);
            }
            return EncodeWav(samples);
        }

        private byte[] BuildScrollTickWav(float volume)
        {
            double durationSec = 0.042;
            int count = (int)(SampleRate * durationSec);
            short[] samples = new short[count];
            double phase = 0.0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double freq = 420.0 + 280.0 * Math.Exp(-t * 8.0);
                phase += freq / SampleRate;
                double tone = Math.Sin(2.0 * Math.PI * phase);
                double env = Math.Sin(Math.PI * Math.Min(1.0, t * 8.0)) * Math.Exp(-t * 7.5);
                samples[i] = ToPcm16(tone * env * volume * 0.22);
            }
            return EncodeWav(samples);
        }

        private byte[] BuildDizzyFlopWav(float volume)
        {
            double durationSec = 0.54;
            int count = (int)(SampleRate * durationSec);
            short[] samples = new short[count];
            double phase = 0.0;

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double val;
                if (t < 0.72)
                {
                    double u = t / 0.72;
                    double freq = (680.0 - 300.0 * u) + 125.0 * Math.Sin(2.0 * Math.PI * 10.5 * u);
                    phase += freq / SampleRate;
                    double env = Math.Sin(Math.PI * Math.Min(1.0, u * 4.0)) * (1.0 - 0.35 * u);
                    val = Math.Sin(2.0 * Math.PI * phase) * env * 0.42;
                }
                else
                {
                    double u = (t - 0.72) / 0.28;
                    double freq = 190.0 * Math.Exp(-u * 4.2) + 74.0;
                    phase += freq / SampleRate;
                    double env = Math.Sin(Math.PI * Math.Min(1.0, u * 5.0)) * Math.Exp(-u * 4.0);
                    val = (Math.Sin(2.0 * Math.PI * phase) * 0.85 + Math.Sin(4.0 * Math.PI * phase) * 0.15) * env * 0.55;
                }
                samples[i] = ToPcm16(val * volume);
            }
            return EncodeWav(samples);
        }

        private static double ApplyResonator(double x, double freqHz, double r, ref double y1, ref double y2)
        {
            double w = 2.0 * Math.PI * freqHz / SampleRate;
            double a1 = -2.0 * r * Math.Cos(w);
            double a2 = r * r;
            double gain = (1.0 - r) * 1.4;
            double y = gain * x - a1 * y1 - a2 * y2;
            y2 = y1;
            y1 = y;
            return y;
        }

        private static short ToPcm16(double sample)
        {
            if (sample > 0.98) sample = 0.98;
            if (sample < -0.98) sample = -0.98;
            return (short)(sample * 32767.0);
        }

        private static byte[] EncodeWav(short[] samples)
        {
            int dataBytes = samples.Length * 2;
            using (MemoryStream ms = new MemoryStream(44 + dataBytes))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(new char[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new char[] { 'W', 'A', 'V', 'E' });

                bw.Write(new char[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(SampleRate);
                bw.Write(SampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);

                bw.Write(new char[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    bw.Write(samples[i]);
                }
                return ms.ToArray();
            }
        }

        private static void FreeHandle(ref GCHandle h)
        {
            if (h.IsAllocated) h.Free();
        }

        private static void FreeHandleArray(ref GCHandle[] arr)
        {
            if (arr != null)
            {
                for (int i = 0; i < arr.Length; i++) FreeHandle(ref arr[i]);
                arr = null;
            }
        }

        private void ReleaseHandles()
        {
            FreeHandleArray(ref _meowLowHandles);
            FreeHandleArray(ref _meowMidHandles);
            FreeHandleArray(ref _meowHighHandles);
            FreeHandle(ref _chirpHandle);
            FreeHandle(ref _purrHandle);
            FreeHandle(ref _sleepPurrHandle);
            FreeHandle(ref _pawLeftHandle);
            FreeHandle(ref _pawRightHandle);
            FreeHandle(ref _pounceHopHandle);
            FreeHandle(ref _dragSlideHandle);
            FreeHandle(ref _scrollTickHandle);
            FreeHandle(ref _dizzyFlopHandle);
        }

        public void Dispose()
        {
            ReleaseHandles();
        }
    }
}
