using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PurrPointer
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = "Local\\PurrPointerDesktopCatMutex_v1";

        [STAThread]
        private static int Main(string[] args)
        {
            NativeMethods.EnableDpiAwareness();

            if (args != null && args.Length > 0)
            {
                if (string.Equals(args[0], "--restore-cursor", StringComparison.OrdinalIgnoreCase))
                {
                    CursorManager.RestoreSystemCursorsSafe();
                    return 0;
                }
                if (string.Equals(args[0], "--render-sheet", StringComparison.OrdinalIgnoreCase) && args.Length >= 2)
                {
                    RenderDashAndAlignmentSheet(args[1]);
                    return 0;
                }
                if (string.Equals(args[0], "--generate-icon", StringComparison.OrdinalIgnoreCase) && args.Length >= 2)
                {
                    GenerateAppIconFile(args[1]);
                    return 0;
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    IntPtr existing = NativeMethods.FindWindow(null, "PurrPointerOverlayWindow");
                    if (existing != IntPtr.Zero)
                    {
                        NativeMethods.PostMessage(existing, OverlayForm.WM_OPEN_SETTINGS, IntPtr.Zero, IntPtr.Zero);
                    }
                    return 0;
                }

                AppDomain.CurrentDomain.ProcessExit += delegate { CursorManager.RestoreSystemCursorsSafe(); };
                AppDomain.CurrentDomain.UnhandledException += delegate { CursorManager.RestoreSystemCursorsSafe(); };
                Application.ThreadException += delegate { CursorManager.RestoreSystemCursorsSafe(); };
                Application.ApplicationExit += delegate { CursorManager.RestoreSystemCursorsSafe(); };

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                AppSettings settings = AppSettings.Load();
                bool startMinimized = (args != null && args.Length > 0 &&
                    string.Equals(args[0], "--minimized", StringComparison.OrdinalIgnoreCase));

                using (OverlayForm overlay = new OverlayForm(settings))
                {
                    if (!startMinimized)
                    {
                        overlay.Shown += delegate { overlay.OpenSettingsWindow(); };
                    }
                    Application.Run(overlay);
                }

                CursorManager.RestoreSystemCursorsSafe();
                return 0;
            }
        }

        /// <summary>
        /// Writes a universally compatible Windows .ico file:
        /// 16, 32, 48px as standard 32-bit BGRA BMP DIBs (compatible with all Win32 & .NET loaders),
        /// plus 256px as crisp PNG-in-ICO for high-DPI Explorer / Desktop / Taskbar display.
        /// </summary>
        private static void GenerateAppIconFile(string outputPath)
        {
            int[] sizes = new int[] { 16, 32, 48, 256 };
            byte[][] chunks = new byte[sizes.Length][];

            AppSettings st = new AppSettings();
            st.ApplyPreset(AppSettings.Presets[0]); // Iconic Midnight cat with amber eyes
            st.StickerOutline = true;

            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                using (Bitmap bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.Clear(Color.Transparent);

                    // Sleek warm-cream rounded tile with warm gold ring
                    float pad = sz * 0.05f;
                    float w = sz - pad * 2f;
                    float rad = sz * 0.24f;
                    using (GraphicsPath tile = CreateRoundedRect(pad, pad, w, w, rad))
                    using (LinearGradientBrush bg = new LinearGradientBrush(
                        new PointF(0, pad), new PointF(0, sz - pad),
                        Color.FromArgb(255, 252, 249, 240),
                        Color.FromArgb(255, 236, 232, 222)))
                    using (Pen border = new Pen(Color.FromArgb(235, 232, 184, 58), Math.Max(1.0f, sz * 0.048f)))
                    {
                        g.FillPath(bg, tile);
                        g.DrawPath(border, tile);
                    }

                    st.SizeScale = sz / 74f;
                    CatState cs = new CatState(0f, 0f);
                    cs.Action = CatAction.IdleSit;
                    cs.Facing = 1f;
                    cs.TargetFacing = 1f;
                    cs.TailSwayPhase = 0.85f;
                    cs.LookX = 0.25f;
                    cs.LookY = -0.1f;

                    CatRenderer.Render(g, sz * 0.54f, sz * 0.56f, cs, st);

                    if (sz >= 256)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            bmp.Save(ms, ImageFormat.Png);
                            chunks[i] = ms.ToArray();
                        }
                    }
                    else
                    {
                        chunks[i] = EncodeBitmapAsIcoDib(bmp);
                    }
                }
            }

            using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write((short)0);
                bw.Write((short)1);
                bw.Write((short)sizes.Length);

                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((short)1);
                    bw.Write((short)32);
                    bw.Write(chunks[i].Length);
                    bw.Write(offset);
                    offset += chunks[i].Length;
                }

                for (int i = 0; i < sizes.Length; i++)
                {
                    bw.Write(chunks[i]);
                }
            }
        }

        private static byte[] EncodeBitmapAsIcoDib(Bitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            int xorStride = w * 4;
            int andStride = ((w + 31) / 32) * 4;
            int xorSize = xorStride * h;
            int andSize = andStride * h;

            using (MemoryStream ms = new MemoryStream(40 + xorSize + andSize))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                // BITMAPINFOHEADER (40 bytes)
                bw.Write(40);             // biSize
                bw.Write(w);              // biWidth
                bw.Write(h * 2);          // biHeight (XOR + AND)
                bw.Write((short)1);       // biPlanes
                bw.Write((short)32);      // biBitCount
                bw.Write(0);              // biCompression (BI_RGB)
                bw.Write(xorSize + andSize);
                bw.Write(0);
                bw.Write(0);
                bw.Write(0);
                bw.Write(0);

                // XOR pixels: bottom-up BGRA
                for (int y = h - 1; y >= 0; y--)
                {
                    for (int x = 0; x < w; x++)
                    {
                        Color c = bmp.GetPixel(x, y);
                        bw.Write(c.B);
                        bw.Write(c.G);
                        bw.Write(c.R);
                        bw.Write(c.A);
                    }
                }

                // AND mask: bottom-up 1bpp (1 where fully transparent, 0 where opaque)
                for (int y = h - 1; y >= 0; y--)
                {
                    byte[] row = new byte[andStride];
                    for (int x = 0; x < w; x++)
                    {
                        if (bmp.GetPixel(x, y).A == 0)
                        {
                            row[x / 8] |= (byte)(0x80 >> (x % 8));
                        }
                    }
                    bw.Write(row);
                }

                return ms.ToArray();
            }
        }

        private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = r * 2f;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void RenderDashAndAlignmentSheet(string outputPath)
        {
            int width = 1040;
            int height = 520;
            using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.Clear(Color.FromArgb(242, 240, 236));

                using (Font titleFont = new Font("Segoe UI", 15f, FontStyle.Bold))
                using (Font capFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                using (SolidBrush darkTxt = new SolidBrush(Color.FromArgb(24, 24, 28)))
                using (SolidBrush lightTxt = new SolidBrush(Color.FromArgb(236, 236, 240)))
                {
                    g.DrawString("PurrPointer - Cursor Side Clearance & Zoomie Dash Verification", titleFont, darkTxt, 24, 16);

                    string[] labels = new string[]
                    {
                        "Right of Cursor (Dot Clear of Face!)",
                        "Left of Cursor (Dot Clear of Face!)",
                        "Zoomie Dash (Light BG)",
                        "Brake Skid-Stop (Light BG)",
                        "Zoomie Dash (Dark BG - Midnight)",
                        "Zoomie Dash (Dark BG - Marmalade)",
                        "Brake Skid-Stop (Dark BG)",
                        "Dash Diagonal Up-Right"
                    };

                    for (int i = 0; i < 8; i++)
                    {
                        int col = i % 4;
                        int row = i / 4;
                        bool dark = (row == 1);
                        Rectangle cell = new Rectangle(24 + col * 250, 56 + row * 224, 238, 210);
                        using (SolidBrush bg = new SolidBrush(dark ? Color.FromArgb(24, 26, 32) : Color.FromArgb(252, 251, 249)))
                        using (Pen bd = new Pen(dark ? Color.FromArgb(54, 58, 70) : Color.FromArgb(215, 212, 206)))
                        {
                            g.FillRectangle(bg, cell);
                            g.DrawRectangle(bd, cell);
                        }

                        AppSettings st = new AppSettings();
                        st.ApplyPreset(AppSettings.Presets[(i == 5 || i == 6) ? 1 : 0]);
                        st.SizeScale = 1.25f;

                        float cx = cell.X + cell.Width * 0.5f;
                        float cy = cell.Y + cell.Height * 0.52f;

                        CatState cs = new CatState(0f, 0f);
                        cs.CatX = 0f; cs.CatY = 0f;
                        cs.TailSwayPhase = 0.8f;

                        if (i == 0 || i == 1)
                        {
                            float side = (i == 0) ? 1f : -1f;
                            cs.Action = CatAction.IdleSit;
                            cs.Facing = -side;
                            cs.TargetFacing = -side;
                            cs.LookX = -side * 0.65f;
                            cs.LookY = -0.15f;

                            // Draw exact cursor dot at (cx - side*22, cy - 8) and cat at exact 38*scale offset!
                            float dotX = cx - side * 24f;
                            float dotY = cy - 6f;
                            float catDrawX = dotX + side * 38f * st.SizeScale;
                            float catDrawY = dotY + 11f * st.SizeScale;

                            CatRenderer.Render(g, catDrawX, catDrawY, cs, st);
                            // Draw actual cursor dot on top so we verify zero overlap with eye!
                            using (SolidBrush ring = new SolidBrush(Color.White))
                            using (SolidBrush core = new SolidBrush(Color.FromArgb(20, 20, 24)))
                            using (Pen sh = new Pen(Color.FromArgb(90, 0, 0, 0), 1.5f))
                            {
                                g.FillEllipse(ring, dotX - 7.5f, dotY - 7.5f, 15f, 15f);
                                g.DrawEllipse(sh, dotX - 7.5f, dotY - 7.5f, 15f, 15f);
                                g.FillEllipse(core, dotX - 5.2f, dotY - 5.2f, 10.4f, 10.4f);
                            }
                        }
                        else if (i == 2 || i == 4 || i == 5 || i == 7)
                        {
                            cs.Action = CatAction.Dash;
                            cs.Facing = 1f;
                            cs.DashPhase = 1.1f;
                            cs.DashAngleDeg = (i == 7) ? -22f : 0f;
                            cs.Excitement = 1f;
                            CatParticle d1 = new CatParticle { Kind = ParticleKind.DustPuff, X = -34f, Y = 12f, Age = 0.06f, MaxAge = 0.3f, Scale = 1.1f };
                            CatParticle d2 = new CatParticle { Kind = ParticleKind.DustPuff, X = -44f, Y = 8f, Age = 0.14f, MaxAge = 0.3f, Scale = 0.85f };
                            cs.Particles.Add(d1);
                            cs.Particles.Add(d2);
                            CatRenderer.Render(g, cx + 8f, cy, cs, st);
                        }
                        else
                        {
                            cs.Action = CatAction.DashSkid;
                            cs.Facing = 1f;
                            cs.Excitement = 1f;
                            CatParticle d1 = new CatParticle { Kind = ParticleKind.DustPuff, X = 20f, Y = 16f, Age = 0.05f, MaxAge = 0.3f, Scale = 1.1f };
                            CatParticle d2 = new CatParticle { Kind = ParticleKind.DustPuff, X = 29f, Y = 12f, Age = 0.12f, MaxAge = 0.3f, Scale = 0.9f };
                            cs.Particles.Add(d1);
                            cs.Particles.Add(d2);
                            CatRenderer.Render(g, cx - 6f, cy + 4f, cs, st);
                        }

                        g.DrawString(labels[i], capFont, dark ? lightTxt : darkTxt, cell.X + 8, cell.Bottom - 24);
                    }
                }
                bmp.Save(outputPath, ImageFormat.Png);
            }
        }

        private static void RenderVerificationSheet(string outputPath)
        {
            int width = 1280;
            int height = 780;
            using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.Clear(Color.FromArgb(242, 240, 236));

                using (Font titleFont = new Font("Segoe UI", 16f, FontStyle.Bold))
                using (Font subFont = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (Font capFont = new Font("Segoe UI", 9f, FontStyle.Regular))
                using (SolidBrush darkTxt = new SolidBrush(Color.FromArgb(24, 24, 28)))
                using (SolidBrush lightTxt = new SolidBrush(Color.FromArgb(236, 236, 240)))
                {
                    g.DrawString("PurrPointer v2 - All 12 Interactive Poses Visual Verification", titleFont, darkTxt, 24, 16);

                    string[] names = new string[]
                    {
                        "1. Move / Walk", "2. Sprint Run", "3. Left Swat", "4. Right Swat",
                        "5. Middle Pounce", "6. Drag Paws", "7. Load Chase", "8. Scroll Spin",
                        "9. Volume / Meow", "10. Gentle Purr", "11. Dizzy Flop", "12. Rest / Nap"
                    };

                    for (int i = 0; i < names.Length; i++)
                    {
                        int col = i % 6;
                        int row = i / 6;
                        bool darkCard = (row == 1);
                        Rectangle cell = new Rectangle(24 + col * 208, 62 + row * 194, 196, 180);

                        using (SolidBrush bg = new SolidBrush(darkCard ? Color.FromArgb(26, 28, 34) : Color.FromArgb(252, 251, 249)))
                        using (Pen bd = new Pen(darkCard ? Color.FromArgb(54, 58, 70) : Color.FromArgb(215, 212, 206)))
                        {
                            g.FillRectangle(bg, cell);
                            g.DrawRectangle(bd, cell);
                        }

                        AppSettings st = new AppSettings();
                        st.ApplyPreset(AppSettings.Presets[darkCard ? 1 : 0]); // Midnight on light, Marmalade on dark
                        st.SizeScale = 1.45f;
                        CatState cs = BuildSampleByIndex(i, st);
                        CatRenderer.Render(g, cell.X + cell.Width * 0.5f, cell.Y + cell.Height * 0.56f, cs, st);
                        g.DrawString(names[i], capFont, darkCard ? lightTxt : darkTxt, cell.X + 8, cell.Bottom - 22);
                    }

                    // Bottom row: All 8 Presets on split dark/light cards
                    g.DrawString("All 8 Coat Presets (Midnight, Marmalade, Tuxedo, Snowball, Calico, Siamese, Russian Blue, Mochi)", subFont, darkTxt, 24, 462);
                    for (int i = 0; i < AppSettings.Presets.Length; i++)
                    {
                        int col = i % 4;
                        int row = i / 4;
                        Rectangle cell = new Rectangle(24 + col * 310, 488 + row * 138, 296, 128);
                        using (SolidBrush leftBg = new SolidBrush(Color.FromArgb(28, 30, 36)))
                        using (SolidBrush rightBg = new SolidBrush(Color.FromArgb(250, 249, 246)))
                        using (Pen bd = new Pen(Color.FromArgb(195, 192, 186)))
                        {
                            g.FillRectangle(leftBg, cell.X, cell.Y, cell.Width / 2, cell.Height);
                            g.FillRectangle(rightBg, cell.X + cell.Width / 2, cell.Y, cell.Width / 2, cell.Height);
                            g.DrawRectangle(bd, cell);
                        }

                        AppSettings st = new AppSettings();
                        st.ApplyPreset(AppSettings.Presets[i]);
                        st.SizeScale = 1.25f;

                        CatState sit = BuildSampleByIndex(8, st);
                        sit.MeowBubbleTimer = 0f;
                        sit.MeowMouthAmount = 0f;
                        CatRenderer.Render(g, cell.X + 74f, cell.Y + 72f, sit, st);

                        CatState walk = BuildSampleByIndex(0, st);
                        CatRenderer.Render(g, cell.X + 220f, cell.Y + 72f, walk, st);

                        g.DrawString(AppSettings.Presets[i].Name, subFont, lightTxt, cell.X + 8, cell.Y + 6);
                    }
                }

                bmp.Save(outputPath, ImageFormat.Png);
            }
        }

        private static CatState BuildSampleByIndex(int idx, AppSettings settings)
        {
            CatState cs = new CatState(0f, 0f);
            cs.CatX = 0f; cs.CatY = 0f;
            cs.Facing = 1f; cs.TargetFacing = 1f;
            cs.WalkPhase = 0.9f;
            cs.TailSwayPhase = 0.9f;
            cs.LookX = 0.4f; cs.LookY = -0.1f;

            if (idx == 0) cs.Action = CatAction.Walk;
            else if (idx == 1) cs.Action = CatAction.Run;
            else if (idx == 2)
            {
                cs.Action = CatAction.Swat;
                cs.SwatProgress = 0.34f;
                cs.SwatPawIndex = 0;
                cs.SwatTargetLocalX = 32f; cs.SwatTargetLocalY = -6f;
                cs.Excitement = 0.9f;
            }
            else if (idx == 3)
            {
                cs.Action = CatAction.Swat;
                cs.SwatProgress = 0.34f;
                cs.SwatPawIndex = 1;
                cs.SwatTargetLocalX = 32f; cs.SwatTargetLocalY = -10f;
                cs.Excitement = 0.9f;
            }
            else if (idx == 4)
            {
                cs.Action = CatAction.PounceHop;
                cs.PounceProgress = 0.5f;
                cs.Excitement = 1.0f;
            }
            else if (idx == 5) cs.Action = CatAction.DragHold;
            else if (idx == 6)
            {
                cs.Action = CatAction.LoadChase;
                cs.LoadSpinPhase = 0.8f;
            }
            else if (idx == 7)
            {
                cs.Action = CatAction.ScrollSpin;
                cs.ScrollSpinAngle = 42f;
                cs.ScrollSpinTimer = 0.3f;
            }
            else if (idx == 8)
            {
                cs.Action = CatAction.IdleSit;
                cs.MeowMouthAmount = 0.95f;
                cs.MeowBubbleTimer = 0.85f;
                cs.MeowBubbleScale = 1.0f;
            }
            else if (idx == 9)
            {
                cs.Action = CatAction.GentlePurr;
                cs.PurrWigglePhase = 0.7f;
                CatParticle h = new CatParticle();
                h.Kind = ParticleKind.Heart;
                h.X = 12f; h.Y = -30f; h.Age = 0.2f; h.MaxAge = 1.1f; h.Scale = 1.0f;
                cs.Particles.Add(h);
            }
            else if (idx == 10)
            {
                cs.Action = CatAction.DizzyFlop;
                cs.DizzyPhase = 0.8f;
            }
            else if (idx == 11)
            {
                cs.Action = CatAction.Nap;
                CatParticle z = new CatParticle();
                z.Kind = ParticleKind.SleepZ;
                z.X = 18f; z.Y = -20f; z.Age = 0.3f; z.MaxAge = 1.8f; z.Scale = 0.95f;
                cs.Particles.Add(z);
            }
            return cs;
        }
    }
}
