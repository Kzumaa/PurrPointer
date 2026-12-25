using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PurrPointer
{
    /// <summary>
    /// Borderless, click-through, per-pixel alpha layered window hosting the animated desktop cat,
    /// global low-level mouse observer (left/right/middle clicks, wheel), volume-key meow listener,
    /// busy-cursor detector, hotkeys (Ctrl+Alt+P pause, Ctrl+Alt+M meow), and system tray menu.
    /// </summary>
    internal sealed class OverlayForm : Form
    {
        public const int WM_OPEN_SETTINGS = 0x8001;
        private const int HOTKEY_PAUSE_ID = 9001;
        private const int HOTKEY_MEOW_ID = 9002;
        private const uint VK_P = 0x50;
        private const uint VK_M = 0x4D;

        private readonly AppSettings _settings;
        private readonly CatState _cat;
        private readonly CursorManager _cursorManager;
        private readonly SoundSynth _soundSynth;
        private readonly AudioVolumeReader _volumeReader;

        private readonly Timer _frameTimer;
        private readonly Stopwatch _clock;
        private long _lastTicks;

        private Bitmap _surface;
        private int _surfaceSize;

        private IntPtr _mouseHook = IntPtr.Zero;
        private NativeMethods.LowLevelMouseProc _mouseProc;

        private volatile int _pendingLeftClick;
        private volatile int _pendingLeftX;
        private volatile int _pendingLeftY;
        private volatile int _pendingLeftRelease;

        private volatile int _pendingRightClick;
        private volatile int _pendingRightX;
        private volatile int _pendingRightY;

        private volatile int _pendingMiddleClick;
        private volatile int _pendingMiddleX;
        private volatile int _pendingMiddleY;

        private volatile int _pendingWheel;
        private volatile int _pendingWheelDelta;

        private bool _volUpWasDown;
        private bool _volDownWasDown;
        private bool _volMuteWasDown;
        private float _volumeDebounceTimer;
        private bool _volumeReactionPending;
        private int _volumePollCounter;
        private bool _hasLastSystemVolume;
        private float _lastSystemVolume;
        private bool _lastSystemMuted;

        private bool _isPaused;
        private int _topmostTickCounter;
        private int _busyPollCounter;
        private bool _lastSystemBusy;

        private NotifyIcon _trayIcon;
        private ToolStripMenuItem _pauseMenuItem;
        private ToolStripMenuItem _soundMenuItem;
        private SettingsForm _settingsForm;

        public OverlayForm(AppSettings settings)
        {
            _settings = settings;
            _cursorManager = new CursorManager();
            _soundSynth = new SoundSynth();
            _volumeReader = new AudioVolumeReader();

            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt))
            {
                pt = new NativeMethods.POINT(600, 400);
            }
            _cat = new CatState(pt.X, pt.Y);

            Text = "PurrPointerOverlayWindow";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(210, 210);
            Location = new Point(pt.X - 105, pt.Y - 105);

            RebuildSurfaceIfNeeded();
            InitializeTrayIcon();

            _clock = Stopwatch.StartNew();
            _lastTicks = _clock.ElapsedTicks;

            _frameTimer = new Timer();
            _frameTimer.Interval = 15; // ~60 FPS
            _frameTimer.Tick += OnFrameTick;

            SystemEvents.SessionEnding += OnSessionEnding;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TRANSPARENT
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            InstallMouseHook();
            RegisterHotkeys();
            ApplyCursorState();
            _soundSynth.EnsureVolume(_settings.Volume);
            _frameTimer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RenderFrameToLayeredWindow();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_PAUSE_ID)
                {
                    TogglePause();
                    return;
                }
                if (id == HOTKEY_MEOW_ID)
                {
                    if (_isPaused) TogglePause();
                    float sysVol;
                    bool sysMuted;
                    if (!_volumeReader.TryGetMasterVolume(out sysVol, out sysMuted))
                    {
                        sysVol = _settings.Volume;
                        sysMuted = false;
                    }
                    _cat.TriggerVolumeReaction(_settings, sysVol, sysMuted);
                    PlayPendingSound();
                    return;
                }
            }
            if (m.Msg == WM_OPEN_SETTINGS)
            {
                OpenSettingsWindow();
                return;
            }
            base.WndProc(ref m);
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            _cursorManager.Restore();
        }

        private void InstallMouseHook()
        {
            _mouseProc = MouseHookCallback;
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr hMod = NativeMethods.GetModuleHandle(curModule.ModuleName);
                _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_isPaused)
            {
                int msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_LBUTTONDOWN)
                {
                    NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                    _pendingLeftX = info.pt.X;
                    _pendingLeftY = info.pt.Y;
                    _pendingLeftClick = 1;
                }
                else if (msg == NativeMethods.WM_LBUTTONUP)
                {
                    _pendingLeftRelease = 1;
                }
                else if (msg == NativeMethods.WM_RBUTTONDOWN)
                {
                    NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                    _pendingRightX = info.pt.X;
                    _pendingRightY = info.pt.Y;
                    _pendingRightClick = 1;
                }
                else if (msg == NativeMethods.WM_MBUTTONDOWN)
                {
                    NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                    _pendingMiddleX = info.pt.X;
                    _pendingMiddleY = info.pt.Y;
                    _pendingMiddleClick = 1;
                }
                else if (msg == NativeMethods.WM_MOUSEWHEEL)
                {
                    NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                    short delta = (short)((info.mouseData >> 16) & 0xFFFF);
                    _pendingWheelDelta = delta;
                    _pendingWheel = 1;
                }
            }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void RegisterHotkeys()
        {
            try
            {
                NativeMethods.RegisterHotKey(
                    Handle, HOTKEY_PAUSE_ID,
                    NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT, VK_P);
                NativeMethods.RegisterHotKey(
                    Handle, HOTKEY_MEOW_ID,
                    NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT, VK_M);
            }
            catch { }
        }

        private void RebuildSurfaceIfNeeded()
        {
            int desired = Math.Max(268, (int)Math.Ceiling(268f * _settings.SizeScale));
            if (desired % 2 != 0) desired++;
            if (_surface != null && _surfaceSize == desired) return;

            if (_surface != null) _surface.Dispose();
            _surfaceSize = desired;
            _surface = new Bitmap(_surfaceSize, _surfaceSize, PixelFormat.Format32bppPArgb);
        }

        private void OnFrameTick(object sender, EventArgs e)
        {
            long nowTicks = _clock.ElapsedTicks;
            float dt = (float)(nowTicks - _lastTicks) / Stopwatch.Frequency;
            _lastTicks = nowTicks;

            if (_isPaused) return;

            if (_pendingLeftClick != 0)
            {
                _pendingLeftClick = 0;
                _cat.OnLeftClick(_pendingLeftX, _pendingLeftY, _settings);
                PlayPendingSound();
            }
            if (_pendingLeftRelease != 0)
            {
                _pendingLeftRelease = 0;
                _cat.OnLeftRelease();
            }
            if (_pendingRightClick != 0)
            {
                _pendingRightClick = 0;
                _cat.OnRightClick(_pendingRightX, _pendingRightY, _settings);
                PlayPendingSound();
            }
            if (_pendingMiddleClick != 0)
            {
                _pendingMiddleClick = 0;
                _cat.OnMiddleClick(_pendingMiddleX, _pendingMiddleY, _settings);
                PlayPendingSound();
            }
            if (_pendingWheel != 0)
            {
                _pendingWheel = 0;
                _cat.OnMouseWheel(_pendingWheelDelta, _settings);
                PlayPendingSound();
            }

            // Detect Windows Master Volume & Mute changes from ANY source (taskbar slider,
            // keyboard volume keys, headset dial, or mute toggle) with a clean 220ms debounce!
            bool volUp = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_VOLUME_UP) & 0x8000) != 0;
            bool volDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_VOLUME_DOWN) & 0x8000) != 0;
            bool volMute = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_VOLUME_MUTE) & 0x8000) != 0;

            if ((volUp && !_volUpWasDown) || (volDown && !_volDownWasDown) || (volMute && !_volMuteWasDown) || volUp || volDown)
            {
                _volumeReactionPending = true;
                _volumeDebounceTimer = 0.22f;
            }
            _volUpWasDown = volUp;
            _volDownWasDown = volDown;
            _volMuteWasDown = volMute;

            _volumePollCounter++;
            if (_volumePollCounter >= 5) // ~every 75ms
            {
                _volumePollCounter = 0;
                float polledVol;
                bool polledMuted;
                if (_volumeReader.TryGetMasterVolume(out polledVol, out polledMuted))
                {
                    if (!_hasLastSystemVolume)
                    {
                        _hasLastSystemVolume = true;
                        _lastSystemVolume = polledVol;
                        _lastSystemMuted = polledMuted;
                    }
                    else if (Math.Abs(polledVol - _lastSystemVolume) >= 0.008f || polledMuted != _lastSystemMuted)
                    {
                        _lastSystemVolume = polledVol;
                        _lastSystemMuted = polledMuted;
                        _volumeReactionPending = true;
                        _volumeDebounceTimer = 0.22f;
                    }
                }
            }

            if (_volumeReactionPending)
            {
                _volumeDebounceTimer -= dt;
                if (_volumeDebounceTimer <= 0f)
                {
                    _volumeReactionPending = false;
                    float sysVol;
                    bool sysMuted;
                    if (_volumeReader.TryGetMasterVolume(out sysVol, out sysMuted))
                    {
                        _lastSystemVolume = sysVol;
                        _lastSystemMuted = sysMuted;
                    }
                    else
                    {
                        sysVol = _settings.Volume;
                        sysMuted = false;
                    }
                    _cat.TriggerVolumeReaction(_settings, sysVol, sysMuted);
                    PlayPendingSound();
                }
            }

            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return;

            bool leftHeld = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0;

            _busyPollCounter++;
            if (_busyPollCounter >= 10)
            {
                _busyPollCounter = 0;
                _lastSystemBusy = NativeMethods.IsSystemCursorBusy();
            }

            _cat.Update(dt, pt.X, pt.Y, leftHeld, _lastSystemBusy, _settings);
            PlayPendingSound();

            // Seamlessly switch hardware cursor dot into glowing Red Laser Dot during DragHold (and back on release!)
            ApplyCursorState();

            RebuildSurfaceIfNeeded();
            RenderFrameToLayeredWindow();

            _topmostTickCounter++;
            if (_topmostTickCounter >= 45)
            {
                _topmostTickCounter = 0;
                NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
        }

        private void PlayPendingSound()
        {
            if (_cat.PendingSound.HasValue)
            {
                _soundSynth.Play(_cat.PendingSound.Value, _settings, false);
                _cat.PendingSound = null;
            }
        }

        private void RenderFrameToLayeredWindow()
        {
            using (Graphics g = Graphics.FromImage(_surface))
            {
                g.Clear(Color.Transparent);
                CatRenderer.Render(g, _surfaceSize * 0.5f, _surfaceSize * 0.54f, _cat, _settings);
            }

            int winX = (int)Math.Round(_cat.CatX - _surfaceSize * 0.5f);
            int winY = (int)Math.Round(_cat.CatY - _surfaceSize * 0.54f);

            PresentBitmap(_surface, winX, winY, 255);
        }

        private void ClearLayeredWindow()
        {
            if (_surface == null) return;
            using (Graphics g = Graphics.FromImage(_surface))
            {
                g.Clear(Color.Transparent);
            }
            PresentBitmap(_surface, Left, Top, 0);
        }

        private void PresentBitmap(Bitmap bmp, int x, int y, byte alpha)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                NativeMethods.SIZE size = new NativeMethods.SIZE(bmp.Width, bmp.Height);
                NativeMethods.POINT srcPt = new NativeMethods.POINT(0, 0);
                NativeMethods.POINT dstPt = new NativeMethods.POINT(x, y);

                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = NativeMethods.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = alpha;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                NativeMethods.UpdateLayeredWindow(
                    Handle,
                    screenDc,
                    ref dstPt,
                    ref size,
                    memDc,
                    ref srcPt,
                    0,
                    ref blend,
                    NativeMethods.ULW_ALPHA);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
                NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        // =========================================================================
        // TRAY MENU & CONTROLS
        // =========================================================================
        private void InitializeTrayIcon()
        {
            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "PurrPointer - Desktop Cat Cursor (Ctrl+Alt+P to pause)";
            _trayIcon.Icon = CatRenderer.CreateTrayIcon(_settings, false);
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { OpenSettingsWindow(); };

            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem customizeItem = new ToolStripMenuItem("Customize & Playground...");
            customizeItem.Font = new Font(customizeItem.Font, FontStyle.Bold);
            customizeItem.Click += delegate { OpenSettingsWindow(); };
            menu.Items.Add(customizeItem);

            _pauseMenuItem = new ToolStripMenuItem("Pause Cat  (Ctrl+Alt+P)");
            _pauseMenuItem.Click += delegate { TogglePause(); };
            menu.Items.Add(_pauseMenuItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem presetsMenu = new ToolStripMenuItem("Cat Coat Presets");
            for (int i = 0; i < AppSettings.Presets.Length; i++)
            {
                CatPreset preset = AppSettings.Presets[i];
                ToolStripMenuItem pItem = new ToolStripMenuItem(preset.Name);
                pItem.Click += delegate
                {
                    _settings.ApplyPreset(preset);
                    _settings.Save();
                    OnSettingsUpdated();
                };
                presetsMenu.DropDownItems.Add(pItem);
            }
            menu.Items.Add(presetsMenu);

            ToolStripMenuItem pointerMenu = new ToolStripMenuItem("Pointer Style");
            ToolStripMenuItem pmDot = new ToolStripMenuItem("Minimal Dot + Cat");
            pmDot.Click += delegate { _settings.PointerMode = PointerMode.DotAndCat; _settings.Save(); OnSettingsUpdated(); };
            ToolStripMenuItem pmNormal = new ToolStripMenuItem("Keep Normal Windows Arrow");
            pmNormal.Click += delegate { _settings.PointerMode = PointerMode.KeepNormalCursor; _settings.Save(); OnSettingsUpdated(); };
            ToolStripMenuItem pmTiny = new ToolStripMenuItem("Tiny Pinpoint + Cat");
            pmTiny.Click += delegate { _settings.PointerMode = PointerMode.MinimalPinpoint; _settings.Save(); OnSettingsUpdated(); };
            pointerMenu.DropDownItems.Add(pmDot);
            pointerMenu.DropDownItems.Add(pmNormal);
            pointerMenu.DropDownItems.Add(pmTiny);
            menu.Items.Add(pointerMenu);

            ToolStripMenuItem sideMenu = new ToolStripMenuItem("Cat Resting Side");
            ToolStripMenuItem sFollow = new ToolStripMenuItem("Follow Movement (Behind Cursor)");
            sFollow.Click += delegate { _settings.RestSide = CatRestSide.FollowMovement; _settings.Save(); OnSettingsUpdated(); };
            ToolStripMenuItem sRight = new ToolStripMenuItem("Always Right of Cursor");
            sRight.Click += delegate { _settings.RestSide = CatRestSide.RightOfCursor; _settings.Save(); OnSettingsUpdated(); };
            ToolStripMenuItem sLeft = new ToolStripMenuItem("Always Left of Cursor");
            sLeft.Click += delegate { _settings.RestSide = CatRestSide.LeftOfCursor; _settings.Save(); OnSettingsUpdated(); };
            sideMenu.DropDownItems.Add(sFollow);
            sideMenu.DropDownItems.Add(sRight);
            sideMenu.DropDownItems.Add(sLeft);
            menu.Items.Add(sideMenu);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem meowItem = new ToolStripMenuItem("Meow!  (Ctrl+Alt+M)");
            meowItem.Click += delegate
            {
                if (_isPaused) TogglePause();
                float sysVol;
                bool sysMuted;
                if (!_volumeReader.TryGetMasterVolume(out sysVol, out sysMuted))
                {
                    sysVol = _settings.Volume;
                    sysMuted = false;
                }
                _cat.TriggerVolumeReaction(_settings, sysVol, sysMuted);
                PlayPendingSound();
            };
            menu.Items.Add(meowItem);

            ToolStripMenuItem purrItem = new ToolStripMenuItem("Gentle Purr");
            purrItem.Click += delegate
            {
                if (_isPaused) TogglePause();
                _cat.TriggerGentlePurr(_settings);
                PlayPendingSound();
            };
            menu.Items.Add(purrItem);

            ToolStripMenuItem dizzyItem = new ToolStripMenuItem("Dizzy Flop");
            dizzyItem.Click += delegate
            {
                if (_isPaused) TogglePause();
                _cat.TriggerDizzyFlop(_settings);
                PlayPendingSound();
            };
            menu.Items.Add(dizzyItem);

            ToolStripMenuItem napItem = new ToolStripMenuItem("Take a Nap");
            napItem.Click += delegate
            {
                if (_isPaused) TogglePause();
                _cat.TriggerNap();
            };
            menu.Items.Add(napItem);

            menu.Items.Add(new ToolStripSeparator());

            _soundMenuItem = new ToolStripMenuItem("Sounds Enabled");
            _soundMenuItem.Checked = _settings.SoundEnabled;
            _soundMenuItem.Click += delegate
            {
                _settings.SoundEnabled = !_settings.SoundEnabled;
                _settings.Save();
                _soundMenuItem.Checked = _settings.SoundEnabled;
            };
            menu.Items.Add(_soundMenuItem);

            ToolStripMenuItem restoreItem = new ToolStripMenuItem("Restore Default Windows Cursor");
            restoreItem.Click += delegate
            {
                _settings.PointerMode = PointerMode.KeepNormalCursor;
                _settings.Save();
                _cursorManager.Restore();
                CursorManager.RestoreSystemCursorsSafe();
            };
            menu.Items.Add(restoreItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit PurrPointer");
            exitItem.Click += delegate { Close(); };
            menu.Items.Add(exitItem);

            _trayIcon.ContextMenuStrip = menu;
        }

        public void TogglePause()
        {
            _isPaused = !_isPaused;
            if (_isPaused)
            {
                _cursorManager.Restore();
                ClearLayeredWindow();
                _pauseMenuItem.Text = "Resume Cat  (Ctrl+Alt+P)";
            }
            else
            {
                ApplyCursorState();
                _pauseMenuItem.Text = "Pause Cat  (Ctrl+Alt+P)";
                NativeMethods.POINT pt;
                if (NativeMethods.GetCursorPos(out pt))
                {
                    _cat.CatX = pt.X + 38f;
                    _cat.CatY = pt.Y + 12f;
                }
                RenderFrameToLayeredWindow();
            }
            RefreshTrayIcon();
        }

        public bool IsPaused
        {
            get { return _isPaused; }
        }

        public void OnSettingsUpdated()
        {
            RebuildSurfaceIfNeeded();
            ApplyCursorState();
            _soundSynth.EnsureVolume(_settings.Volume);
            _soundMenuItem.Checked = _settings.SoundEnabled;
            RefreshTrayIcon();
        }

        public void PlayTestSound(CatSoundKind kind)
        {
            _soundSynth.Play(kind, _settings, true);
        }

        private void ApplyCursorState()
        {
            bool laserActive = (!_isPaused && _cat.Action == CatAction.DragHold);
            _cursorManager.Apply(_settings.PointerMode, _settings.EyeColor, _isPaused, laserActive);
        }

        private void RefreshTrayIcon()
        {
            Icon old = _trayIcon.Icon;
            _trayIcon.Icon = CatRenderer.CreateTrayIcon(_settings, _isPaused);
            if (old != null) old.Dispose();
        }

        public void OpenSettingsWindow()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                if (_settingsForm.WindowState == FormWindowState.Minimized)
                {
                    _settingsForm.WindowState = FormWindowState.Normal;
                }
                _settingsForm.Activate();
                _settingsForm.BringToFront();
                return;
            }

            _settingsForm = new SettingsForm(_settings, this);
            _settingsForm.Show();
            _settingsForm.Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _frameTimer.Stop();
            _cursorManager.Restore();
            CursorManager.RestoreSystemCursorsSafe();

            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
            try { NativeMethods.UnregisterHotKey(Handle, HOTKEY_PAUSE_ID); } catch { }
            try { NativeMethods.UnregisterHotKey(Handle, HOTKEY_MEOW_ID); } catch { }
            SystemEvents.SessionEnding -= OnSessionEnding;

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_surface != null) _surface.Dispose();
            _volumeReader.Dispose();
            _soundSynth.Dispose();
            _cursorManager.Dispose();

            base.OnFormClosing(e);
        }
    }
}
