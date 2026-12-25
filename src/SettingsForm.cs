using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PurrPointer
{
    /// <summary>
    /// Interactive PurrPointer studio with live 60 FPS playground (complete with draggable yarn ball
    /// & action tester bar), coat presets, custom colors, size/speed sliders, pointer modes, and sound.
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private readonly AppSettings _settings;
        private readonly OverlayForm _ownerOverlay;

        private readonly PlaygroundPanel _playground;
        private readonly CatState _previewCat;
        private readonly Timer _previewTimer;
        private readonly Stopwatch _previewClock;
        private long _previewLastTicks;
        private bool _darkBackdrop = true;
        private Point _previewMouse = new Point(150, 120);
        private bool _previewMouseInside;

        // Playable Yarn Ball inside the preview canvas!
        private PointF _yarnPos = new PointF(228f, 255f);
        private bool _draggingYarn;

        private ComboBox _patternCombo;
        private Button _furColorBtn;
        private Button _secColorBtn;
        private Button _eyeColorBtn;
        private Button _collarColorBtn;
        private CheckBox _collarCheck;
        private CheckBox _rimCheck;
        private CheckBox _particlesCheck;

        private TrackBar _sizeTrack;
        private Label _sizeValLabel;
        private TrackBar _speedTrack;
        private Label _speedValLabel;

        private RadioButton _rbDotCat;
        private RadioButton _rbNormalCursor;
        private RadioButton _rbTinyPin;
        private ComboBox _sideCombo;

        private CheckBox _soundCheck;
        private CheckBox _clickSoundCheck;
        private TrackBar _volumeTrack;
        private Label _volValLabel;
        private CheckBox _startupCheck;
        private Button _pauseBtn;

        private bool _suppressEvents;

        public SettingsForm(AppSettings settings, OverlayForm ownerOverlay)
        {
            _settings = settings;
            _ownerOverlay = ownerOverlay;

            Text = "PurrPointer - Customize Your Desktop Cat";
            ClientSize = new Size(780, 588);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 244, 240);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            Icon = CatRenderer.CreateTrayIcon(_settings, false);

            _previewCat = new CatState(140f, 155f);
            _previewCat.CatX = 140f;
            _previewCat.CatY = 165f;

            _playground = new PlaygroundPanel();
            _playground.Location = new Point(18, 18);
            _playground.Size = new Size(304, 340);
            _playground.Paint += OnPlaygroundPaint;
            _playground.MouseMove += OnPlaygroundMouseMove;
            _playground.MouseLeave += delegate { _previewMouseInside = false; _draggingYarn = false; };
            _playground.MouseDown += OnPlaygroundMouseDown;
            _playground.MouseUp += delegate { _draggingYarn = false; _previewCat.OnLeftRelease(); };
            _playground.MouseWheel += OnPlaygroundMouseWheel;
            Controls.Add(_playground);

            // Interactive action tester grid (row 1 & row 2)
            FlowLayoutPanel actionBar = new FlowLayoutPanel();
            actionBar.Location = new Point(18, 366);
            actionBar.Size = new Size(308, 68);
            actionBar.Padding = new Padding(0);

            Button bMeow = MakeActionButton("Meow", 56);
            bMeow.Click += delegate
            {
                _previewCat.TriggerVolumeReaction(_settings, _settings.Volume, _settings.Volume <= 0.01f);
                CatSoundKind k = _settings.Volume <= 0.35f ? CatSoundKind.MeowLow : (_settings.Volume <= 0.75f ? CatSoundKind.MeowMid : CatSoundKind.MeowHigh);
                if (_settings.Volume > 0.01f) _ownerOverlay.PlayTestSound(k);
            };

            Button bPurr = MakeActionButton("Purr", 52);
            bPurr.Click += delegate { _previewCat.TriggerGentlePurr(_settings); _ownerOverlay.PlayTestSound(CatSoundKind.Purr); };

            Button bDizzy = MakeActionButton("Dizzy", 56);
            bDizzy.Click += delegate { _previewCat.TriggerDizzyFlop(_settings); _ownerOverlay.PlayTestSound(CatSoundKind.DizzyFlop); };

            Button bHop = MakeActionButton("Pounce", 58);
            bHop.Click += delegate { _previewCat.OnMiddleClick(_previewCat.CatX, _previewCat.CatY, _settings); _ownerOverlay.PlayTestSound(CatSoundKind.PounceHop); };

            Button bDash = MakeActionButton("Dash!", 54);
            bDash.Click += delegate { _previewCat.TriggerDashPreview(_settings); };

            Button bSpin = MakeActionButton("Scroll", 50);
            bSpin.Click += delegate { _previewCat.OnMouseWheel(120, _settings); _ownerOverlay.PlayTestSound(CatSoundKind.ScrollTick); };

            Button bLoad = MakeActionButton("Load", 48);
            bLoad.Click += delegate { _previewCat.TriggerLoadChase(); };

            Button bNap = MakeActionButton("Nap", 46);
            bNap.Click += delegate { _previewCat.TriggerNap(); };

            Button bTheme = MakeActionButton("Light BG", 68);
            bTheme.Click += delegate
            {
                _darkBackdrop = !_darkBackdrop;
                bTheme.Text = _darkBackdrop ? "Light BG" : "Dark BG";
                _playground.Invalidate();
            };

            actionBar.Controls.Add(bMeow);
            actionBar.Controls.Add(bPurr);
            actionBar.Controls.Add(bDizzy);
            actionBar.Controls.Add(bHop);
            actionBar.Controls.Add(bDash);
            actionBar.Controls.Add(bSpin);
            actionBar.Controls.Add(bLoad);
            actionBar.Controls.Add(bNap);
            actionBar.Controls.Add(bTheme);
            Controls.Add(actionBar);

            Label tipLabel = new Label();
            tipLabel.Location = new Point(18, 438);
            tipLabel.Size = new Size(304, 82);
            tipLabel.ForeColor = Color.FromArgb(92, 92, 96);
            tipLabel.Font = new Font("Segoe UI", 8.25f);
            tipLabel.Text = "Try inside the box or anywhere on your PC:\r\n\u2022 Left/Right click to swat  \u2022 Middle click to pounce  \u2022 Drag the yarn!\r\n\u2022 Scroll wheel to spin  \u2022 Gentle shake = purr  \u2022 Hard shake = dizzy!\r\n\u2022 Shortcuts: Ctrl+Alt+P (Pause)  |  Ctrl+Alt+M / Vol keys (Meow)";
            Controls.Add(tipLabel);

            _pauseBtn = new Button();
            _pauseBtn.Location = new Point(18, 528);
            _pauseBtn.Size = new Size(100, 38);
            _pauseBtn.FlatStyle = FlatStyle.Flat;
            _pauseBtn.BackColor = Color.FromArgb(32, 32, 36);
            _pauseBtn.ForeColor = Color.White;
            _pauseBtn.FlatAppearance.BorderSize = 0;
            _pauseBtn.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
            _pauseBtn.Text = _ownerOverlay.IsPaused ? "Resume Cat" : "Pause Cat";
            _pauseBtn.Click += delegate
            {
                _ownerOverlay.TogglePause();
                _pauseBtn.Text = _ownerOverlay.IsPaused ? "Resume Cat" : "Pause Cat";
            };
            Controls.Add(_pauseBtn);

            Button restoreBtn = new Button();
            restoreBtn.Location = new Point(124, 528);
            restoreBtn.Size = new Size(104, 38);
            restoreBtn.FlatStyle = FlatStyle.Flat;
            restoreBtn.BackColor = Color.White;
            restoreBtn.ForeColor = Color.FromArgb(40, 40, 44);
            restoreBtn.FlatAppearance.BorderColor = Color.FromArgb(205, 205, 205);
            restoreBtn.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            restoreBtn.Text = "Reset Cursor";
            restoreBtn.Click += delegate
            {
                _settings.PointerMode = PointerMode.KeepNormalCursor;
                SyncControlsFromSettings();
                SaveAndNotify();
                CursorManager.RestoreSystemCursorsSafe();
            };
            Controls.Add(restoreBtn);

            Button quitBtn = new Button();
            quitBtn.Location = new Point(234, 528);
            quitBtn.Size = new Size(88, 38);
            quitBtn.FlatStyle = FlatStyle.Flat;
            quitBtn.BackColor = Color.FromArgb(218, 66, 76);
            quitBtn.ForeColor = Color.White;
            quitBtn.FlatAppearance.BorderSize = 0;
            quitBtn.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
            quitBtn.Text = "Quit App";
            quitBtn.Click += delegate
            {
                Close();
                _ownerOverlay.Close();
            };
            Controls.Add(quitBtn);

            // Right side customization panel
            Panel rightHost = new Panel();
            rightHost.Location = new Point(338, 14);
            rightHost.Size = new Size(426, 558);
            rightHost.AutoScroll = true;
            Controls.Add(rightHost);

            int y = 4;

            // --- 1. COAT PRESETS ---
            y = AddSectionHeader(rightHost, "Coat Presets", y);
            FlowLayoutPanel presetFlow = new FlowLayoutPanel();
            presetFlow.Location = new Point(0, y);
            presetFlow.Size = new Size(406, 74);
            presetFlow.Padding = new Padding(0);

            for (int i = 0; i < AppSettings.Presets.Length; i++)
            {
                CatPreset preset = AppSettings.Presets[i];
                Button pb = new Button();
                pb.Size = new Size(94, 30);
                pb.Margin = new Padding(0, 0, 6, 6);
                pb.FlatStyle = FlatStyle.Flat;
                pb.BackColor = Color.White;
                pb.ForeColor = Color.FromArgb(30, 30, 34);
                pb.FlatAppearance.BorderColor = Color.FromArgb(210, 210, 208);
                pb.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                pb.Text = "  " + preset.Name;
                pb.TextAlign = ContentAlignment.MiddleLeft;
                pb.ImageAlign = ContentAlignment.MiddleLeft;
                pb.Image = BuildSwatchIcon(preset.FurColor, preset.EyeColor);
                pb.TextImageRelation = TextImageRelation.ImageBeforeText;
                pb.Click += delegate
                {
                    _settings.ApplyPreset(preset);
                    SyncControlsFromSettings();
                    SaveAndNotify();
                };
                presetFlow.Controls.Add(pb);
            }
            rightHost.Controls.Add(presetFlow);
            y += 78;

            // --- 2. CUSTOM COLORS & DETAILS ---
            y = AddSectionHeader(rightHost, "Coat Colors & Details", y);

            Label patLbl = new Label();
            patLbl.Text = "Pattern:";
            patLbl.Location = new Point(2, y + 4);
            patLbl.AutoSize = true;
            rightHost.Controls.Add(patLbl);

            _patternCombo = new ComboBox();
            _patternCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _patternCombo.Location = new Point(62, y);
            _patternCombo.Width = 128;
            _patternCombo.Items.AddRange(new object[] { "Solid", "Tuxedo", "Tabby Stripes", "Calico", "Siamese Points" });
            _patternCombo.SelectedIndexChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.Pattern = (CoatPattern)_patternCombo.SelectedIndex;
                _settings.PresetName = "Custom";
                SaveAndNotify();
            };
            rightHost.Controls.Add(_patternCombo);

            _collarCheck = new CheckBox();
            _collarCheck.Text = "Collar & Bell";
            _collarCheck.Location = new Point(204, y + 2);
            _collarCheck.AutoSize = true;
            _collarCheck.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.ShowCollar = _collarCheck.Checked;
                SaveAndNotify();
            };
            rightHost.Controls.Add(_collarCheck);

            _rimCheck = new CheckBox();
            _rimCheck.Text = "Sticker Rim";
            _rimCheck.Location = new Point(308, y + 2);
            _rimCheck.AutoSize = true;
            _rimCheck.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.StickerOutline = _rimCheck.Checked;
                SaveAndNotify();
            };
            rightHost.Controls.Add(_rimCheck);
            y += 32;

            _furColorBtn = MakeColorButton("Fur", 0, y);
            _furColorBtn.Click += delegate { PickColor(_settings.FurColor, delegate(Color c) { _settings.FurColor = c; _settings.PresetName = "Custom"; }); };
            _secColorBtn = MakeColorButton("Markings", 102, y);
            _secColorBtn.Click += delegate { PickColor(_settings.SecondaryColor, delegate(Color c) { _settings.SecondaryColor = c; _settings.PresetName = "Custom"; }); };
            _eyeColorBtn = MakeColorButton("Eyes", 204, y);
            _eyeColorBtn.Click += delegate { PickColor(_settings.EyeColor, delegate(Color c) { _settings.EyeColor = c; _settings.PresetName = "Custom"; }); };
            _collarColorBtn = MakeColorButton("Collar", 306, y);
            _collarColorBtn.Click += delegate { PickColor(_settings.CollarColor, delegate(Color c) { _settings.CollarColor = c; }); };

            rightHost.Controls.Add(_furColorBtn);
            rightHost.Controls.Add(_secColorBtn);
            rightHost.Controls.Add(_eyeColorBtn);
            rightHost.Controls.Add(_collarColorBtn);
            y += 38;

            // --- 3. SIZE & SPEED ---
            y = AddSectionHeader(rightHost, "Size & Motion", y);

            Label szLbl = new Label();
            szLbl.Text = "Cat Size:";
            szLbl.Location = new Point(2, y + 4);
            szLbl.AutoSize = true;
            rightHost.Controls.Add(szLbl);

            _sizeTrack = new TrackBar();
            _sizeTrack.Minimum = 60;
            _sizeTrack.Maximum = 180;
            _sizeTrack.TickFrequency = 20;
            _sizeTrack.Location = new Point(82, y);
            _sizeTrack.Size = new Size(255, 30);
            _sizeTrack.Scroll += delegate
            {
                if (_suppressEvents) return;
                _settings.SizeScale = _sizeTrack.Value / 100f;
                _sizeValLabel.Text = _sizeTrack.Value + "%";
                SaveAndNotify();
            };
            rightHost.Controls.Add(_sizeTrack);

            _sizeValLabel = new Label();
            _sizeValLabel.Location = new Point(342, y + 4);
            _sizeValLabel.AutoSize = true;
            rightHost.Controls.Add(_sizeValLabel);
            y += 36;

            Label spLbl = new Label();
            spLbl.Text = "Walk Speed:";
            spLbl.Location = new Point(2, y + 4);
            spLbl.AutoSize = true;
            rightHost.Controls.Add(spLbl);

            _speedTrack = new TrackBar();
            _speedTrack.Minimum = 60;
            _speedTrack.Maximum = 160;
            _speedTrack.TickFrequency = 20;
            _speedTrack.Location = new Point(82, y);
            _speedTrack.Size = new Size(255, 30);
            _speedTrack.Scroll += delegate
            {
                if (_suppressEvents) return;
                _settings.SpeedScale = _speedTrack.Value / 100f;
                _speedValLabel.Text = _speedTrack.Value + "%";
                SaveAndNotify();
            };
            rightHost.Controls.Add(_speedTrack);

            _speedValLabel = new Label();
            _speedValLabel.Location = new Point(342, y + 4);
            _speedValLabel.AutoSize = true;
            rightHost.Controls.Add(_speedValLabel);
            y += 38;

            // --- 4. POINTER STYLE ---
            y = AddSectionHeader(rightHost, "Pointer Mode", y);

            _rbDotCat = new RadioButton();
            _rbDotCat.Text = "Minimal Dot + Cat (Swaps arrow for crisp dot)";
            _rbDotCat.Location = new Point(4, y);
            _rbDotCat.AutoSize = true;
            _rbDotCat.CheckedChanged += OnPointerModeChanged;
            rightHost.Controls.Add(_rbDotCat);
            y += 23;

            _rbNormalCursor = new RadioButton();
            _rbNormalCursor.Text = "Keep Normal Windows Arrow (Cat follows as buddy)";
            _rbNormalCursor.Location = new Point(4, y);
            _rbNormalCursor.AutoSize = true;
            _rbNormalCursor.CheckedChanged += OnPointerModeChanged;
            rightHost.Controls.Add(_rbNormalCursor);
            y += 23;

            _rbTinyPin = new RadioButton();
            _rbTinyPin.Text = "Tiny Pinpoint + Cat (Minimal dot, cat closer)";
            _rbTinyPin.Location = new Point(4, y);
            _rbTinyPin.AutoSize = true;
            _rbTinyPin.CheckedChanged += OnPointerModeChanged;
            rightHost.Controls.Add(_rbTinyPin);
            y += 28;

            Label sideLbl = new Label();
            sideLbl.Text = "Cat Side:";
            sideLbl.Location = new Point(4, y + 4);
            sideLbl.AutoSize = true;
            rightHost.Controls.Add(sideLbl);

            _sideCombo = new ComboBox();
            _sideCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _sideCombo.Location = new Point(74, y);
            _sideCombo.Width = 215;
            _sideCombo.Items.AddRange(new object[] { "Follow Movement (Behind Cursor)", "Always Right of Cursor", "Always Left of Cursor" });
            _sideCombo.SelectedIndexChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.RestSide = (CatRestSide)_sideCombo.SelectedIndex;
                SaveAndNotify();
            };
            rightHost.Controls.Add(_sideCombo);
            y += 32;

            // --- 5. SOUND & EXTRAS ---
            y = AddSectionHeader(rightHost, "Sounds & Extras", y);

            _soundCheck = new CheckBox();
            _soundCheck.Text = "Enable Cat Sounds";
            _soundCheck.Location = new Point(4, y);
            _soundCheck.AutoSize = true;
            _soundCheck.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.SoundEnabled = _soundCheck.Checked;
                SaveAndNotify();
            };
            rightHost.Controls.Add(_soundCheck);

            _clickSoundCheck = new CheckBox();
            _clickSoundCheck.Text = "Click & Scroll Sounds";
            _clickSoundCheck.Location = new Point(160, y);
            _clickSoundCheck.AutoSize = true;
            _clickSoundCheck.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.ClickSoundEnabled = _clickSoundCheck.Checked;
                SaveAndNotify();
            };
            rightHost.Controls.Add(_clickSoundCheck);
            y += 26;

            Label volLbl = new Label();
            volLbl.Text = "Volume:";
            volLbl.Location = new Point(4, y + 4);
            volLbl.AutoSize = true;
            rightHost.Controls.Add(volLbl);

            _volumeTrack = new TrackBar();
            _volumeTrack.Minimum = 0;
            _volumeTrack.Maximum = 100;
            _volumeTrack.TickFrequency = 20;
            _volumeTrack.Location = new Point(66, y);
            _volumeTrack.Size = new Size(210, 30);
            _volumeTrack.Scroll += delegate
            {
                if (_suppressEvents) return;
                _settings.Volume = _volumeTrack.Value / 100f;
                _volValLabel.Text = _volumeTrack.Value + "%";
                SaveAndNotify();
            };
            rightHost.Controls.Add(_volumeTrack);

            _volValLabel = new Label();
            _volValLabel.Location = new Point(280, y + 4);
            _volValLabel.Width = 38;
            rightHost.Controls.Add(_volValLabel);

            Button testMeowBtn = MakeActionButton("Test", 68);
            testMeowBtn.Location = new Point(322, y + 1);
            testMeowBtn.Click += delegate
            {
                CatSoundKind k = _settings.Volume <= 0.35f ? CatSoundKind.MeowLow : (_settings.Volume <= 0.75f ? CatSoundKind.MeowMid : CatSoundKind.MeowHigh);
                if (_settings.Volume > 0.01f) _ownerOverlay.PlayTestSound(k);
            };
            rightHost.Controls.Add(testMeowBtn);
            y += 38;

            _particlesCheck = new CheckBox();
            _particlesCheck.Text = "Show Hearts, Notes, & Sleep zZz";
            _particlesCheck.Location = new Point(4, y);
            _particlesCheck.AutoSize = true;
            _particlesCheck.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _settings.ShowParticles = _particlesCheck.Checked;
                SaveAndNotify();
            };
            rightHost.Controls.Add(_particlesCheck);

            _startupCheck = new CheckBox();
            _startupCheck.Text = "Start with Windows";
            _startupCheck.Location = new Point(236, y);
            _startupCheck.AutoSize = true;
            _startupCheck.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                AppSettings.SetStartWithWindows(_startupCheck.Checked, Application.ExecutablePath);
            };
            rightHost.Controls.Add(_startupCheck);

            SyncControlsFromSettings();

            _previewClock = Stopwatch.StartNew();
            _previewLastTicks = _previewClock.ElapsedTicks;
            _previewTimer = new Timer();
            _previewTimer.Interval = 16;
            _previewTimer.Tick += OnPreviewTick;
            _previewTimer.Start();
        }

        private void SyncControlsFromSettings()
        {
            _suppressEvents = true;
            try
            {
                _patternCombo.SelectedIndex = (int)_settings.Pattern;
                _collarCheck.Checked = _settings.ShowCollar;
                _rimCheck.Checked = _settings.StickerOutline;
                _particlesCheck.Checked = _settings.ShowParticles;

                UpdateColorButton(_furColorBtn, _settings.FurColor);
                UpdateColorButton(_secColorBtn, _settings.SecondaryColor);
                UpdateColorButton(_eyeColorBtn, _settings.EyeColor);
                UpdateColorButton(_collarColorBtn, _settings.CollarColor);

                int sz = Math.Max(60, Math.Min(180, (int)Math.Round(_settings.SizeScale * 100f)));
                _sizeTrack.Value = sz;
                _sizeValLabel.Text = sz + "%";

                int sp = Math.Max(60, Math.Min(160, (int)Math.Round(_settings.SpeedScale * 100f)));
                _speedTrack.Value = sp;
                _speedValLabel.Text = sp + "%";

                _rbDotCat.Checked = (_settings.PointerMode == PointerMode.DotAndCat);
                _rbNormalCursor.Checked = (_settings.PointerMode == PointerMode.KeepNormalCursor);
                _rbTinyPin.Checked = (_settings.PointerMode == PointerMode.MinimalPinpoint);
                _sideCombo.SelectedIndex = (int)_settings.RestSide;

                _soundCheck.Checked = _settings.SoundEnabled;
                _clickSoundCheck.Checked = _settings.ClickSoundEnabled;

                int vol = Math.Max(0, Math.Min(100, (int)Math.Round(_settings.Volume * 100f)));
                _volumeTrack.Value = vol;
                _volValLabel.Text = vol + "%";

                _startupCheck.Checked = AppSettings.IsStartWithWindowsEnabled();
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void OnPointerModeChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            if (_rbDotCat.Checked) _settings.PointerMode = PointerMode.DotAndCat;
            else if (_rbNormalCursor.Checked) _settings.PointerMode = PointerMode.KeepNormalCursor;
            else if (_rbTinyPin.Checked) _settings.PointerMode = PointerMode.MinimalPinpoint;
            SaveAndNotify();
        }

        private void PickColor(Color current, Action<Color> apply)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.Color = current;
                dlg.FullOpen = true;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    apply(dlg.Color);
                    SyncControlsFromSettings();
                    SaveAndNotify();
                }
            }
        }

        private void SaveAndNotify()
        {
            _settings.Save();
            _ownerOverlay.OnSettingsUpdated();
            Icon old = Icon;
            Icon = CatRenderer.CreateTrayIcon(_settings, false);
            if (old != null) old.Dispose();
        }

        private void OnPreviewTick(object sender, EventArgs e)
        {
            long now = _previewClock.ElapsedTicks;
            float dt = (float)(now - _previewLastTicks) / Stopwatch.Frequency;
            _previewLastTicks = now;

            float targetX = _previewMouseInside ? _previewMouse.X : 150f;
            float targetY = _previewMouseInside ? _previewMouse.Y : 165f;
            bool leftDown = (Control.MouseButtons & MouseButtons.Left) != 0 && _previewMouseInside;

            _previewCat.Update(dt, targetX, targetY, leftDown, false, _settings, false);

            _previewCat.CatX = Math.Max(48f, Math.Min(_playground.Width - 48f, _previewCat.CatX));
            _previewCat.CatY = Math.Max(54f, Math.Min(_playground.Height - 44f, _previewCat.CatY));

            _playground.Invalidate();
        }

        private void OnPlaygroundMouseMove(object sender, MouseEventArgs e)
        {
            _previewMouseInside = true;
            _previewMouse = e.Location;
            if (_draggingYarn)
            {
                _yarnPos = new PointF(
                    Math.Max(20f, Math.Min(_playground.Width - 20f, e.X)),
                    Math.Max(34f, Math.Min(_playground.Height - 20f, e.Y)));
            }
        }

        private void OnPlaygroundMouseDown(object sender, MouseEventArgs e)
        {
            _playground.Focus();
            _previewMouseInside = true;
            _previewMouse = e.Location;
            if (e.Button == MouseButtons.Left)
            {
                float dx = e.X - _yarnPos.X;
                float dy = e.Y - _yarnPos.Y;
                if (dx * dx + dy * dy <= 22f * 22f)
                {
                    _draggingYarn = true;
                }
                _previewCat.OnLeftClick(e.X, e.Y, _settings);
            }
            else if (e.Button == MouseButtons.Right)
            {
                _previewCat.OnRightClick(e.X, e.Y, _settings);
            }
            else if (e.Button == MouseButtons.Middle)
            {
                _previewCat.OnMiddleClick(e.X, e.Y, _settings);
            }
        }

        private void OnPlaygroundMouseWheel(object sender, MouseEventArgs e)
        {
            _previewCat.OnMouseWheel(e.Delta, _settings);
        }

        private void OnPlaygroundPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.HighQuality;

            Color bg = _darkBackdrop ? Color.FromArgb(26, 28, 34) : Color.FromArgb(248, 247, 244);
            Color grid = _darkBackdrop ? Color.FromArgb(38, 41, 50) : Color.FromArgb(232, 230, 224);
            Color txt = _darkBackdrop ? Color.FromArgb(148, 152, 166) : Color.FromArgb(115, 114, 110);

            g.Clear(bg);

            using (SolidBrush dot = new SolidBrush(grid))
            {
                for (int gx = 16; gx < _playground.Width; gx += 20)
                {
                    for (int gy = 16; gy < _playground.Height; gy += 20)
                    {
                        g.FillEllipse(dot, gx, gy, 2.5f, 2.5f);
                    }
                }
            }

            using (Font f = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(txt))
            {
                g.DrawString("Live Playground  \u2022  " + _previewCat.Action.ToString(), f, tb, 12f, 10f);
            }

            // Draw cute interactive golden Yarn Ball toy!
            DrawYarnBall(g, _yarnPos.X, _yarnPos.Y);

            if (_previewMouseInside)
            {
                if (_previewCat.Action == CatAction.DragHold)
                {
                    using (Bitmap laserBmp = CursorManager.RenderLaserDotBitmap(26))
                    {
                        g.DrawImage(laserBmp, _previewMouse.X - 13f, _previewMouse.Y - 13f, 26f, 26f);
                    }
                }
                else
                {
                    using (SolidBrush ring = new SolidBrush(Color.FromArgb(180, 255, 255, 255)))
                    using (SolidBrush core = new SolidBrush(_settings.EyeColor))
                    {
                        g.FillEllipse(ring, _previewMouse.X - 6f, _previewMouse.Y - 6f, 12f, 12f);
                        g.FillEllipse(core, _previewMouse.X - 3.5f, _previewMouse.Y - 3.5f, 7f, 7f);
                    }
                }
            }

            CatRenderer.Render(g, _previewCat.CatX, _previewCat.CatY, _previewCat, _settings);

            using (Pen border = new Pen(Color.FromArgb(195, 195, 192), 1f))
            {
                g.DrawRectangle(border, 0, 0, _playground.Width - 1, _playground.Height - 1);
            }
        }

        private static void DrawYarnBall(Graphics g, float x, float y)
        {
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            {
                g.FillEllipse(sh, x - 12f, y + 7f, 24f, 6f);
            }
            // Trailing yarn string
            using (Pen str = new Pen(Color.FromArgb(232, 182, 54), 1.8f))
            {
                str.StartCap = LineCap.Round;
                str.EndCap = LineCap.Round;
                g.DrawBezier(str,
                    new PointF(x + 9f, y + 6f),
                    new PointF(x + 19f, y + 11f),
                    new PointF(x + 16f, y + 20f),
                    new PointF(x + 28f, y + 18f));
            }
            using (SolidBrush ball = new SolidBrush(Color.FromArgb(242, 192, 58)))
            using (Pen strand = new Pen(Color.FromArgb(185, 138, 30), 1.3f))
            {
                g.FillEllipse(ball, x - 11f, y - 11f, 22f, 22f);
                g.DrawArc(strand, x - 9f, y - 9f, 18f, 14f, 20, 140);
                g.DrawArc(strand, x - 9f, y - 4f, 18f, 14f, 200, 140);
                g.DrawArc(strand, x - 5f, y - 10f, 12f, 20f, 75, 185);
            }
        }

        private static int AddSectionHeader(Control parent, string title, int y)
        {
            Label lbl = new Label();
            lbl.Text = title;
            lbl.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(30, 30, 34);
            lbl.Location = new Point(0, y);
            lbl.AutoSize = true;
            parent.Controls.Add(lbl);
            return y + 24;
        }

        private static Button MakeActionButton(string text, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Size = new Size(width, 28);
            b.Margin = new Padding(0, 0, 5, 5);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.White;
            b.ForeColor = Color.FromArgb(34, 34, 38);
            b.FlatAppearance.BorderColor = Color.FromArgb(204, 204, 202);
            b.Font = new Font("Segoe UI", 8.25f, FontStyle.Bold);
            return b;
        }

        private static Button MakeColorButton(string label, int x, int y)
        {
            Button b = new Button();
            b.Text = "  " + label;
            b.Location = new Point(x, y);
            b.Size = new Size(96, 28);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.White;
            b.ForeColor = Color.FromArgb(32, 32, 36);
            b.FlatAppearance.BorderColor = Color.FromArgb(206, 206, 204);
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.ImageAlign = ContentAlignment.MiddleLeft;
            b.TextImageRelation = TextImageRelation.ImageBeforeText;
            return b;
        }

        private static void UpdateColorButton(Button btn, Color color)
        {
            Image old = btn.Image;
            btn.Image = BuildSingleSwatch(color);
            if (old != null) old.Dispose();
        }

        private static Bitmap BuildSingleSwatch(Color c)
        {
            Bitmap bmp = new Bitmap(14, 14);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                using (SolidBrush sb = new SolidBrush(c))
                using (Pen p = new Pen(Color.FromArgb(140, 60, 60, 60), 1f))
                {
                    g.FillEllipse(sb, 1, 1, 11, 11);
                    g.DrawEllipse(p, 1, 1, 11, 11);
                }
            }
            return bmp;
        }

        private static Bitmap BuildSwatchIcon(Color fur, Color eye)
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                using (SolidBrush fb = new SolidBrush(fur))
                using (SolidBrush eb = new SolidBrush(eye))
                using (Pen rim = new Pen(Color.FromArgb(120, 80, 80, 80), 1f))
                {
                    g.FillEllipse(fb, 1, 1, 13, 13);
                    g.DrawEllipse(rim, 1, 1, 13, 13);
                    g.FillEllipse(eb, 5, 5, 5, 5);
                }
            }
            return bmp;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _previewTimer.Stop();
            _previewTimer.Dispose();
            base.OnFormClosing(e);
        }

        private sealed class PlaygroundPanel : Panel
        {
            public PlaygroundPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }
        }
    }
}
