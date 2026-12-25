using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using Microsoft.Win32;

namespace PurrPointer
{
    public enum CoatPattern
    {
        Solid = 0,
        Tuxedo = 1,
        Tabby = 2,
        Calico = 3,
        Siamese = 4
    }

    public enum PointerMode
    {
        DotAndCat = 0,
        KeepNormalCursor = 1,
        MinimalPinpoint = 2
    }

    public enum CatRestSide
    {
        FollowMovement = 0,
        RightOfCursor = 1,
        LeftOfCursor = 2
    }

    public class CatPreset
    {
        public string Name;
        public string Subtitle;
        public CoatPattern Pattern;
        public Color FurColor;
        public Color SecondaryColor;
        public Color AccentPatchColor;
        public Color EyeColor;
        public Color InnerEarColor;
        public Color CollarColor;
        public bool ShowCollar;

        public CatPreset(
            string name,
            string subtitle,
            CoatPattern pattern,
            Color fur,
            Color secondary,
            Color accentPatch,
            Color eye,
            Color innerEar,
            Color collar,
            bool showCollar)
        {
            Name = name;
            Subtitle = subtitle;
            Pattern = pattern;
            FurColor = fur;
            SecondaryColor = secondary;
            AccentPatchColor = accentPatch;
            EyeColor = eye;
            InnerEarColor = innerEar;
            CollarColor = collar;
            ShowCollar = showCollar;
        }
    }

    public class AppSettings
    {
        public string PresetName;
        public CoatPattern Pattern;
        public Color FurColor;
        public Color SecondaryColor;
        public Color AccentPatchColor;
        public Color EyeColor;
        public Color InnerEarColor;
        public Color CollarColor;
        public bool ShowCollar;
        public bool StickerOutline;

        public float SizeScale;       // 0.60 to 1.80 (default 1.0)
        public float SpeedScale;      // 0.60 to 1.60 (default 1.0)
        public PointerMode PointerMode;
        public CatRestSide RestSide;
        public bool SoundEnabled;
        public bool ClickSoundEnabled;
        public float Volume;          // 0.0 to 1.0 (default 0.45)
        public bool ShowParticles;    // zZz, hearts, musical notes, swat ticks
        public float NapDelaySeconds; // default 11s

        public static readonly CatPreset[] Presets = new CatPreset[]
        {
            new CatPreset(
                "Midnight",
                "Sleek black void with amber eyes",
                CoatPattern.Solid,
                Color.FromArgb(26, 26, 30),
                Color.FromArgb(46, 46, 54),
                Color.FromArgb(240, 185, 58),
                Color.FromArgb(245, 192, 56),
                Color.FromArgb(82, 62, 68),
                Color.FromArgb(215, 72, 72),
                false),
            new CatPreset(
                "Marmalade",
                "Warm ginger tabby with emerald eyes",
                CoatPattern.Tabby,
                Color.FromArgb(236, 146, 66),
                Color.FromArgb(196, 98, 34),
                Color.FromArgb(252, 224, 188),
                Color.FromArgb(92, 196, 108),
                Color.FromArgb(244, 178, 168),
                Color.FromArgb(52, 140, 128),
                true),
            new CatPreset(
                "Tuxedo",
                "Dapper black coat & white mittens",
                CoatPattern.Tuxedo,
                Color.FromArgb(30, 32, 38),
                Color.FromArgb(247, 247, 245),
                Color.FromArgb(247, 247, 245),
                Color.FromArgb(108, 212, 136),
                Color.FromArgb(232, 168, 176),
                Color.FromArgb(214, 68, 82),
                true),
            new CatPreset(
                "Snowball",
                "Fluffy cream-white with sky eyes",
                CoatPattern.Solid,
                Color.FromArgb(247, 245, 242),
                Color.FromArgb(232, 228, 224),
                Color.FromArgb(250, 210, 216),
                Color.FromArgb(88, 176, 242),
                Color.FromArgb(246, 186, 194),
                Color.FromArgb(236, 118, 138),
                true),
            new CatPreset(
                "Calico",
                "Cream coat with ginger & cocoa patches",
                CoatPattern.Calico,
                Color.FromArgb(250, 244, 236),
                Color.FromArgb(232, 138, 62),
                Color.FromArgb(58, 46, 44),
                Color.FromArgb(228, 172, 64),
                Color.FromArgb(244, 182, 184),
                Color.FromArgb(96, 168, 134),
                false),
            new CatPreset(
                "Siamese",
                "Warm cream with espresso points",
                CoatPattern.Siamese,
                Color.FromArgb(238, 225, 206),
                Color.FromArgb(72, 54, 46),
                Color.FromArgb(92, 70, 58),
                Color.FromArgb(78, 162, 238),
                Color.FromArgb(118, 86, 78),
                Color.FromArgb(182, 68, 88),
                true),
            new CatPreset(
                "Russian Blue",
                "Velvet slate-blue with lime eyes",
                CoatPattern.Solid,
                Color.FromArgb(108, 120, 136),
                Color.FromArgb(84, 94, 110),
                Color.FromArgb(156, 168, 184),
                Color.FromArgb(164, 220, 88),
                Color.FromArgb(174, 146, 156),
                Color.FromArgb(228, 182, 78),
                false),
            new CatPreset(
                "Mochi",
                "Pastel sakura-cream dream cat",
                CoatPattern.Tuxedo,
                Color.FromArgb(238, 192, 198),
                Color.FromArgb(252, 246, 247),
                Color.FromArgb(252, 246, 247),
                Color.FromArgb(148, 122, 224),
                Color.FromArgb(244, 152, 168),
                Color.FromArgb(242, 198, 92),
                true)
        };

        public AppSettings()
        {
            ApplyPreset(Presets[0]);
            StickerOutline = true;
            SizeScale = 1.0f;
            SpeedScale = 1.0f;
            PointerMode = PointerMode.DotAndCat;
            RestSide = CatRestSide.FollowMovement;
            SoundEnabled = true;
            ClickSoundEnabled = true;
            Volume = 0.45f;
            ShowParticles = true;
            NapDelaySeconds = 8.0f;
        }

        public void ApplyPreset(CatPreset preset)
        {
            PresetName = preset.Name;
            Pattern = preset.Pattern;
            FurColor = preset.FurColor;
            SecondaryColor = preset.SecondaryColor;
            AccentPatchColor = preset.AccentPatchColor;
            EyeColor = preset.EyeColor;
            InnerEarColor = preset.InnerEarColor;
            CollarColor = preset.CollarColor;
            ShowCollar = preset.ShowCollar;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.PresetName = PresetName;
            copy.Pattern = Pattern;
            copy.FurColor = FurColor;
            copy.SecondaryColor = SecondaryColor;
            copy.AccentPatchColor = AccentPatchColor;
            copy.EyeColor = EyeColor;
            copy.InnerEarColor = InnerEarColor;
            copy.CollarColor = CollarColor;
            copy.ShowCollar = ShowCollar;
            copy.StickerOutline = StickerOutline;
            copy.SizeScale = SizeScale;
            copy.SpeedScale = SpeedScale;
            copy.PointerMode = PointerMode;
            copy.RestSide = RestSide;
            copy.SoundEnabled = SoundEnabled;
            copy.ClickSoundEnabled = ClickSoundEnabled;
            copy.Volume = Volume;
            copy.ShowParticles = ShowParticles;
            copy.NapDelaySeconds = NapDelaySeconds;
            return copy;
        }

        public static string GetSettingsPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "PurrPointer");
            return Path.Combine(dir, "settings.ini");
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsPath();
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                List<string> lines = new List<string>();
                lines.Add("PresetName=" + (PresetName ?? "Custom"));
                lines.Add("Pattern=" + ((int)Pattern).ToString(CultureInfo.InvariantCulture));
                lines.Add("FurColor=" + FormatColor(FurColor));
                lines.Add("SecondaryColor=" + FormatColor(SecondaryColor));
                lines.Add("AccentPatchColor=" + FormatColor(AccentPatchColor));
                lines.Add("EyeColor=" + FormatColor(EyeColor));
                lines.Add("InnerEarColor=" + FormatColor(InnerEarColor));
                lines.Add("CollarColor=" + FormatColor(CollarColor));
                lines.Add("ShowCollar=" + (ShowCollar ? "1" : "0"));
                lines.Add("StickerOutline=" + (StickerOutline ? "1" : "0"));
                lines.Add("SizeScale=" + SizeScale.ToString("0.00", CultureInfo.InvariantCulture));
                lines.Add("SpeedScale=" + SpeedScale.ToString("0.00", CultureInfo.InvariantCulture));
                lines.Add("PointerMode=" + ((int)PointerMode).ToString(CultureInfo.InvariantCulture));
                lines.Add("RestSide=" + ((int)RestSide).ToString(CultureInfo.InvariantCulture));
                lines.Add("SoundEnabled=" + (SoundEnabled ? "1" : "0"));
                lines.Add("ClickSoundEnabled=" + (ClickSoundEnabled ? "1" : "0"));
                lines.Add("Volume=" + Volume.ToString("0.00", CultureInfo.InvariantCulture));
                lines.Add("ShowParticles=" + (ShowParticles ? "1" : "0"));
                lines.Add("NapDelaySeconds=" + NapDelaySeconds.ToString("0.0", CultureInfo.InvariantCulture));

                File.WriteAllLines(path, lines.ToArray());
            }
            catch
            {
                // Non-fatal
            }
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                string path = GetSettingsPath();
                if (!File.Exists(path)) return s;

                string[] lines = File.ReadAllLines(path);
                foreach (string raw in lines)
                {
                    int idx = raw.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = raw.Substring(0, idx).Trim();
                    string v = raw.Substring(idx + 1).Trim();

                    if (k == "PresetName") s.PresetName = v;
                    else if (k == "Pattern") s.Pattern = (CoatPattern)ClampInt(ParseInt(v, 0), 0, 4);
                    else if (k == "FurColor") s.FurColor = ParseColor(v, s.FurColor);
                    else if (k == "SecondaryColor") s.SecondaryColor = ParseColor(v, s.SecondaryColor);
                    else if (k == "AccentPatchColor") s.AccentPatchColor = ParseColor(v, s.AccentPatchColor);
                    else if (k == "EyeColor") s.EyeColor = ParseColor(v, s.EyeColor);
                    else if (k == "InnerEarColor") s.InnerEarColor = ParseColor(v, s.InnerEarColor);
                    else if (k == "CollarColor") s.CollarColor = ParseColor(v, s.CollarColor);
                    else if (k == "ShowCollar") s.ShowCollar = (v == "1");
                    else if (k == "StickerOutline") s.StickerOutline = (v == "1");
                    else if (k == "SizeScale") s.SizeScale = ClampFloat(ParseFloat(v, 1.0f), 0.6f, 1.8f);
                    else if (k == "SpeedScale") s.SpeedScale = ClampFloat(ParseFloat(v, 1.0f), 0.6f, 1.6f);
                    else if (k == "PointerMode") s.PointerMode = (PointerMode)ClampInt(ParseInt(v, 0), 0, 2);
                    else if (k == "RestSide") s.RestSide = (CatRestSide)ClampInt(ParseInt(v, 0), 0, 2);
                    else if (k == "SoundEnabled") s.SoundEnabled = (v == "1");
                    else if (k == "ClickSoundEnabled") s.ClickSoundEnabled = (v == "1");
                    else if (k == "Volume") s.Volume = ClampFloat(ParseFloat(v, 0.45f), 0.0f, 1.0f);
                    else if (k == "ShowParticles") s.ShowParticles = (v == "1");
                    else if (k == "NapDelaySeconds") s.NapDelaySeconds = ClampFloat(ParseFloat(v, 11.0f), 4.0f, 60.0f);
                }
            }
            catch
            {
                // Fall back to defaults
            }
            return s;
        }

        private const string StartupRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "PurrPointer";

        public static bool IsStartWithWindowsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRunKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(StartupValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartWithWindows(bool enabled, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRunKey, true))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        key.SetValue(StartupValueName, "\"" + exePath + "\" --minimized");
                    }
                    else
                    {
                        if (key.GetValue(StartupValueName) != null)
                        {
                            key.DeleteValue(StartupValueName, false);
                        }
                    }
                }
            }
            catch
            {
                // Ignore registry restrictions
            }
        }

        private static string FormatColor(Color c)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", c.R, c.G, c.B);
        }

        private static Color ParseColor(string s, Color fallback)
        {
            string[] p = s.Split(',');
            if (p.Length != 3) return fallback;
            int r = ClampInt(ParseInt(p[0], fallback.R), 0, 255);
            int g = ClampInt(ParseInt(p[1], fallback.G), 0, 255);
            int b = ClampInt(ParseInt(p[2], fallback.B), 0, 255);
            return Color.FromArgb(r, g, b);
        }

        private static int ParseInt(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        private static float ParseFloat(string s, float fallback)
        {
            float v;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        private static int ClampInt(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static float ClampFloat(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
