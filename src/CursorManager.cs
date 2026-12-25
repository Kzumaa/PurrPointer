using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PurrPointer
{
    /// <summary>
    /// Safely applies and restores custom system pointer cursors, including atomic zero-flicker
    /// switching between the minimal dot and a glowing red laser dot while holding left-click.
    /// Always calls SystemParametersInfo(SPI_SETCURSORS) to cleanly revert to Windows defaults.
    /// </summary>
    internal sealed class CursorManager : IDisposable
    {
        private bool _applied;
        private PointerMode _appliedMode = PointerMode.KeepNormalCursor;
        private Color _appliedAccent = Color.Empty;
        private bool _appliedLaser;

        public void Apply(PointerMode mode, Color accentColor, bool isPaused, bool laserActive)
        {
            if (isPaused || mode == PointerMode.KeepNormalCursor)
            {
                Restore();
                return;
            }

            if (_applied && _appliedMode == mode && _appliedAccent == accentColor && _appliedLaser == laserActive)
            {
                return;
            }

            if (laserActive)
            {
                // Atomic swap directly to glowing Red Laser Dot (no SPI_SETCURSORS reset in between -> zero arrow flicker!)
                int sz = (mode == PointerMode.MinimalPinpoint) ? 20 : 26;
                IntPtr hLaser = CreateLaserDotCursor(sz);
                IntPtr hLaserHand = CreateLaserDotCursor(sz);

                if (hLaser != IntPtr.Zero) NativeMethods.SetSystemCursor(hLaser, NativeMethods.OCR_NORMAL);
                if (hLaserHand != IntPtr.Zero) NativeMethods.SetSystemCursor(hLaserHand, NativeMethods.OCR_HAND);

                _applied = true;
                _appliedMode = mode;
                _appliedAccent = accentColor;
                _appliedLaser = true;
                return;
            }

            if (mode == PointerMode.DotAndCat)
            {
                IntPtr hNormal = CreateDotCursor(20, 5.5f, Color.FromArgb(20, 20, 24), Color.White, 2.2f);
                IntPtr hHand = CreateDotCursor(22, 6.2f, accentColor, Color.White, 2.4f);

                if (hNormal != IntPtr.Zero) NativeMethods.SetSystemCursor(hNormal, NativeMethods.OCR_NORMAL);
                if (hHand != IntPtr.Zero) NativeMethods.SetSystemCursor(hHand, NativeMethods.OCR_HAND);

                _applied = true;
                _appliedMode = mode;
                _appliedAccent = accentColor;
                _appliedLaser = false;
            }
            else if (mode == PointerMode.MinimalPinpoint)
            {
                IntPtr hNormal = CreateDotCursor(14, 3.0f, Color.FromArgb(215, 24, 24, 28), Color.FromArgb(220, 255, 255, 255), 1.4f);
                IntPtr hHand = CreateDotCursor(16, 4.0f, accentColor, Color.White, 1.8f);

                if (hNormal != IntPtr.Zero) NativeMethods.SetSystemCursor(hNormal, NativeMethods.OCR_NORMAL);
                if (hHand != IntPtr.Zero) NativeMethods.SetSystemCursor(hHand, NativeMethods.OCR_HAND);

                _applied = true;
                _appliedMode = mode;
                _appliedAccent = accentColor;
                _appliedLaser = false;
            }
        }

        public void Restore()
        {
            if (_applied)
            {
                RestoreSystemCursorsSafe();
                _applied = false;
                _appliedMode = PointerMode.KeepNormalCursor;
                _appliedLaser = false;
            }
        }

        public static void RestoreSystemCursorsSafe()
        {
            try
            {
                NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
            }
            catch
            {
                // Best effort
            }
        }

        private static IntPtr CreateDotCursor(int size, float radius, Color fillColor, Color ringColor, float ringWidth)
        {
            using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    float cx = size * 0.5f;
                    float cy = size * 0.5f;

                    using (SolidBrush shadow = new SolidBrush(Color.FromArgb(55, 0, 0, 0)))
                    {
                        float sr = radius + ringWidth * 0.65f + 0.8f;
                        g.FillEllipse(shadow, cx - sr, cy - sr + 0.8f, sr * 2f, sr * 2f);
                    }
                    using (SolidBrush ringBrush = new SolidBrush(ringColor))
                    {
                        float or = radius + ringWidth;
                        g.FillEllipse(ringBrush, cx - or, cy - or, or * 2f, or * 2f);
                    }
                    using (SolidBrush coreBrush = new SolidBrush(fillColor))
                    {
                        g.FillEllipse(coreBrush, cx - radius, cy - radius, radius * 2f, radius * 2f);
                    }
                    using (SolidBrush glint = new SolidBrush(Color.FromArgb(110, 255, 255, 255)))
                    {
                        float gr = Math.Max(1.1f, radius * 0.28f);
                        g.FillEllipse(glint, cx - radius * 0.45f, cy - radius * 0.45f, gr * 2f, gr * 2f);
                    }
                }

                return BitmapToCenteredCursor(bmp);
            }
        }

        /// <summary>
        /// Renders a crisp, high-visibility glowing red laser pointer dot directly as the Windows cursor.
        /// </summary>
        public static Bitmap RenderLaserDotBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float cx = size * 0.5f;
                float cy = size * 0.5f;
                float rOuter = size * 0.44f;
                float rMid = size * 0.28f;
                float rCore = size * 0.14f;

                // Soft glowing crimson aura
                using (SolidBrush aura1 = new SolidBrush(Color.FromArgb(52, 255, 28, 44)))
                using (SolidBrush aura2 = new SolidBrush(Color.FromArgb(115, 255, 40, 56)))
                using (SolidBrush ring = new SolidBrush(Color.FromArgb(235, 255, 48, 62)))
                using (Pen contrast = new Pen(Color.FromArgb(115, 130, 10, 20), 1.0f))
                using (SolidBrush core = new SolidBrush(Color.FromArgb(252, 255, 232, 234)))
                {
                    g.FillEllipse(aura1, cx - rOuter, cy - rOuter, rOuter * 2f, rOuter * 2f);
                    g.FillEllipse(aura2, cx - rMid * 1.25f, cy - rMid * 1.25f, rMid * 2.5f, rMid * 2.5f);
                    g.FillEllipse(ring, cx - rMid, cy - rMid, rMid * 2f, rMid * 2f);
                    g.DrawEllipse(contrast, cx - rMid, cy - rMid, rMid * 2f, rMid * 2f);
                    g.FillEllipse(core, cx - rCore, cy - rCore, rCore * 2f, rCore * 2f);
                }
            }
            return bmp;
        }

        private static IntPtr CreateLaserDotCursor(int size)
        {
            using (Bitmap bmp = RenderLaserDotBitmap(size))
            {
                return BitmapToCenteredCursor(bmp);
            }
        }

        private static IntPtr BitmapToCenteredCursor(Bitmap bmp)
        {
            int size = bmp.Width;
            IntPtr hColor = bmp.GetHbitmap(Color.FromArgb(0, 0, 0, 0));
            IntPtr hMask = IntPtr.Zero;

            try
            {
                using (Bitmap maskBmp = new Bitmap(size, size, PixelFormat.Format1bppIndexed))
                {
                    hMask = maskBmp.GetHbitmap();
                }

                NativeMethods.ICONINFO info = new NativeMethods.ICONINFO();
                info.fIcon = false;
                info.xHotspot = size / 2;
                info.yHotspot = size / 2;
                info.hbmColor = hColor;
                info.hbmMask = hMask;

                return NativeMethods.CreateIconIndirect(ref info);
            }
            finally
            {
                if (hColor != IntPtr.Zero) NativeMethods.DeleteObject(hColor);
                if (hMask != IntPtr.Zero) NativeMethods.DeleteObject(hMask);
            }
        }

        public void Dispose()
        {
            Restore();
        }
    }
}
