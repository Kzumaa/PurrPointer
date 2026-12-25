using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PurrPointer
{
    /// <summary>
    /// Safely applies and restores custom system pointer cursors.
    /// Always calls SystemParametersInfo(SPI_SETCURSORS) to cleanly revert to Windows defaults.
    /// </summary>
    internal sealed class CursorManager : IDisposable
    {
        private bool _applied;
        private PointerMode _appliedMode = PointerMode.KeepNormalCursor;
        private Color _appliedAccent = Color.Empty;

        public void Apply(PointerMode mode, Color accentColor, bool isPaused)
        {
            if (isPaused || mode == PointerMode.KeepNormalCursor)
            {
                Restore();
                return;
            }

            if (_applied && _appliedMode == mode && _appliedAccent == accentColor)
            {
                return;
            }

            // Always reset cleanly before installing fresh cursors
            Restore();

            if (mode == PointerMode.DotAndCat)
            {
                // Sleek high-contrast target dot for normal arrow, warm glowing ring dot for links
                IntPtr hNormal = CreateDotCursor(20, 5.5f, Color.FromArgb(20, 20, 24), Color.White, 2.2f);
                IntPtr hHand = CreateDotCursor(22, 6.2f, accentColor, Color.White, 2.4f);

                if (hNormal != IntPtr.Zero)
                {
                    NativeMethods.SetSystemCursor(hNormal, NativeMethods.OCR_NORMAL);
                }
                if (hHand != IntPtr.Zero)
                {
                    NativeMethods.SetSystemCursor(hHand, NativeMethods.OCR_HAND);
                }
                _applied = true;
                _appliedMode = mode;
                _appliedAccent = accentColor;
            }
            else if (mode == PointerMode.MinimalPinpoint)
            {
                // Ultra-tiny delicate pinpoint so the cat takes center stage
                IntPtr hNormal = CreateDotCursor(14, 3.0f, Color.FromArgb(215, 24, 24, 28), Color.FromArgb(220, 255, 255, 255), 1.4f);
                IntPtr hHand = CreateDotCursor(16, 4.0f, accentColor, Color.White, 1.8f);

                if (hNormal != IntPtr.Zero)
                {
                    NativeMethods.SetSystemCursor(hNormal, NativeMethods.OCR_NORMAL);
                }
                if (hHand != IntPtr.Zero)
                {
                    NativeMethods.SetSystemCursor(hHand, NativeMethods.OCR_HAND);
                }
                _applied = true;
                _appliedMode = mode;
                _appliedAccent = accentColor;
            }
        }

        public void Restore()
        {
            if (_applied)
            {
                RestoreSystemCursorsSafe();
                _applied = false;
                _appliedMode = PointerMode.KeepNormalCursor;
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

                    // Soft drop shadow for visibility on pure white surfaces
                    using (SolidBrush shadow = new SolidBrush(Color.FromArgb(55, 0, 0, 0)))
                    {
                        float sr = radius + ringWidth * 0.65f + 0.8f;
                        g.FillEllipse(shadow, cx - sr, cy - sr + 0.8f, sr * 2f, sr * 2f);
                    }

                    // Outer ring
                    using (SolidBrush ringBrush = new SolidBrush(ringColor))
                    {
                        float or = radius + ringWidth;
                        g.FillEllipse(ringBrush, cx - or, cy - or, or * 2f, or * 2f);
                    }

                    // Core dot
                    using (SolidBrush coreBrush = new SolidBrush(fillColor))
                    {
                        g.FillEllipse(coreBrush, cx - radius, cy - radius, radius * 2f, radius * 2f);
                    }

                    // Tiny specular glint
                    using (SolidBrush glint = new SolidBrush(Color.FromArgb(110, 255, 255, 255)))
                    {
                        float gr = Math.Max(1.1f, radius * 0.28f);
                        g.FillEllipse(glint, cx - radius * 0.45f, cy - radius * 0.45f, gr * 2f, gr * 2f);
                    }
                }

                IntPtr hColor = bmp.GetHbitmap(Color.FromArgb(0, 0, 0, 0));
                IntPtr hMask = IntPtr.Zero;

                try
                {
                    using (Bitmap maskBmp = new Bitmap(size, size, PixelFormat.Format1bppIndexed))
                    {
                        hMask = maskBmp.GetHbitmap();
                    }

                    NativeMethods.ICONINFO info = new NativeMethods.ICONINFO();
                    info.fIcon = false; // cursor!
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
        }

        public void Dispose()
        {
            Restore();
        }
    }
}
