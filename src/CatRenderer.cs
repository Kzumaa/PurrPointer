using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PurrPointer
{
    /// <summary>
    /// Original high-craft procedural GDI+ vector cat renderer supporting all 11+ expressive poses,
    /// coat patterns, adaptive sticker outlines, speech bubbles, dizzy stars, and particles.
    /// </summary>
    public static class CatRenderer
    {
        public static void Render(Graphics g, float centerX, float centerY, CatState state, AppSettings settings)
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            GraphicsState saved = g.Save();
            try
            {
                g.TranslateTransform(centerX, centerY);
                g.ScaleTransform(settings.SizeScale, settings.SizeScale);

                // Wake-up hop arc
                float hopY = 0f;
                if (state.WakeHopTimer > 0f)
                {
                    float u = 1f - (state.WakeHopTimer / 0.22f);
                    hopY = -(float)Math.Sin(u * Math.PI) * 11f;
                }
                g.TranslateTransform(0f, hopY);

                Color rimColor = GetAdaptiveRimColor(settings.FurColor);

                if (state.Action == CatAction.Nap)
                {
                    DrawNapPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.Dash)
                {
                    DrawDashPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.DashSkid)
                {
                    DrawDashSkidPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.DizzyFlop)
                {
                    DrawDizzyFlopPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.GentlePurr)
                {
                    DrawGentlePurrPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.PounceHop)
                {
                    DrawPounceHopPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.ScrollSpin)
                {
                    DrawScrollSpinPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.LoadChase)
                {
                    DrawLoadChasePose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.DragHold)
                {
                    DrawLaserCatchPose(g, state, settings, rimColor);
                }
                else if (state.Action == CatAction.Walk || state.Action == CatAction.Run)
                {
                    DrawWalkRunDragPose(g, state, settings, rimColor);
                }
                else
                {
                    DrawSitAndSwatPose(g, state, settings, rimColor);
                }

                // Floating particles (zZz, hearts, musical notes, muted 3 dots, swat sparks, dash puffs)
                if (settings.ShowParticles && state.Particles.Count > 0)
                {
                    DrawParticles(g, state, settings);
                }
            }
            finally
            {
                g.Restore(saved);
            }
        }

        private static Color GetAdaptiveRimColor(Color fur)
        {
            float lum = (0.299f * fur.R + 0.587f * fur.G + 0.114f * fur.B) / 255f;
            if (lum < 0.42f)
            {
                return Color.FromArgb(245, 248, 246, 242);
            }
            return Color.FromArgb(230, 36, 34, 40);
        }

        private static Color Darken(Color c, float factor)
        {
            return Color.FromArgb(
                c.A,
                Math.Max(0, (int)(c.R * factor)),
                Math.Max(0, (int)(c.G * factor)),
                Math.Max(0, (int)(c.B * factor)));
        }

        private static Color Lighten(Color c, float amount)
        {
            return Color.FromArgb(
                c.A,
                Math.Min(255, (int)(c.R + (255 - c.R) * amount)),
                Math.Min(255, (int)(c.G + (255 - c.G) * amount)),
                Math.Min(255, (int)(c.B + (255 - c.B) * amount)));
        }

        private static bool IsDarkCoat(Color fur)
        {
            return (0.299f * fur.R + 0.587f * fur.G + 0.114f * fur.B) < 110f;
        }

        // =========================================================================
        // 1. SITTING, GROOMING, DROWSY, AND LEFT/RIGHT CLICK SWAT POSE
        // =========================================================================
        private static void DrawSitAndSwatPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            float breath = (float)Math.Sin(state.BreathPhase);
            float breathScaleY = 1f + breath * 0.025f;
            float breathScaleX = 1f - breath * 0.015f;

            float swatEased = 0f;
            bool isSwatting = (state.Action == CatAction.Swat && state.SwatProgress > 0f);
            if (isSwatting)
            {
                float p = state.SwatProgress;
                if (p < 0.34f)
                {
                    float u = p / 0.34f;
                    swatEased = 1f - (1f - u) * (1f - u) * (1f - u);
                }
                else
                {
                    float u = (p - 0.34f) / 0.66f;
                    swatEased = 1f - (u * u * (3f - 2f * u));
                }
            }

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(46, 0, 0, 0)))
            {
                g.FillEllipse(sh, -21f, 15.5f, 40f, 9f);
            }

            PointF[] tailPts = BuildSitTailPoints(state, isSwatting ? swatEased : 0f);
            GraphicsPath bodyPath = CreateSitBodyPath(breathScaleX, breathScaleY, isSwatting ? swatEased * 3.5f : 0f);

            float headX = 5.5f + (isSwatting ? swatEased * 3.5f : 0f);
            float headY = -12.5f - breath * 0.7f + (state.Action == CatAction.Drowsy ? 1.8f : 0f);
            float headTilt = state.HeadTiltDeg * flip + (state.Action == CatAction.Groom ? -10f + (float)Math.Sin(state.GroomPhase) * 6f : 0f);

            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);
            GraphicsPath leftEarPath = CreateEarPath(headX, headY, headTilt, -1f, state.EarTwitchLeft, state.Action == CatAction.Drowsy ? 0.35f : 0f, isSwatting);
            GraphicsPath rightEarPath = CreateEarPath(headX, headY, headTilt, 1f, state.EarTwitchRight, state.Action == CatAction.Drowsy ? 0.35f : 0f, isSwatting);

            PointF backFrontPaw = new PointF(13f, 17.5f);
            PointF nearFrontPaw = new PointF(5.5f, 18.5f);

            PointF swatPawTip = new PointF(state.SwatTargetLocalX * flip, state.SwatTargetLocalY);
            bool swatNearPaw = (state.SwatPawIndex == 0);
            PointF activeSwatOrigin = swatNearPaw ? new PointF(7f, 3f) : new PointF(12f, 2f);
            PointF activeSwatEnd = new PointF(
                activeSwatOrigin.X + (swatPawTip.X - activeSwatOrigin.X) * swatEased,
                activeSwatOrigin.Y + (swatPawTip.Y - activeSwatOrigin.Y) * swatEased);

            PointF groomPawPos = new PointF(
                headX + 8.8f + (float)Math.Cos(state.GroomPhase) * 2.8f,
                headY + 1.2f + (float)Math.Sin(state.GroomPhase) * 3.0f);

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.2f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    rimPen.StartCap = LineCap.Round;
                    rimPen.EndCap = LineCap.Round;

                    DrawTailStroke(g, tailPts, 10.6f, rimColor);
                    g.DrawPath(rimPen, bodyPath);
                    g.DrawPath(rimPen, leftEarPath);
                    g.DrawPath(rimPen, rightEarPath);
                    g.DrawPath(rimPen, headPath);

                    if (isSwatting)
                    {
                        DrawExtendedPawStroke(g, activeSwatOrigin, activeSwatEnd, 11.5f, rimColor);
                    }
                    else if (state.Action == CatAction.Groom)
                    {
                        DrawExtendedPawStroke(g, new PointF(6.5f, 6f), groomPawPos, 10.6f, rimColor);
                    }
                    DrawPawOutline(g, backFrontPaw.X, backFrontPaw.Y, 5.2f, 3.6f, rimColor, 4.6f);
                    DrawPawOutline(g, nearFrontPaw.X, nearFrontPaw.Y, 5.5f, 3.8f, rimColor, 4.6f);
                }
            }

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.2f, tailColor, settings);

            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, false);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            if (settings.ShowCollar)
            {
                DrawCollar(g, headX - 2.5f, headY + 13.5f, 11.5f, settings.CollarColor);
            }

            if (isSwatting && !swatNearPaw)
            {
                DrawExtendedSwatPaw(g, activeSwatOrigin, activeSwatEnd, settings, true);
            }
            else
            {
                DrawCutePaw(g, backFrontPaw.X, backFrontPaw.Y, 5.0f, 3.5f, settings, true);
            }

            DrawEars(g, leftEarPath, rightEarPath, headX, headY, headTilt, state, settings, isSwatting);
            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, false, false);

            if (isSwatting && swatNearPaw)
            {
                DrawExtendedSwatPaw(g, activeSwatOrigin, activeSwatEnd, settings, false);
            }
            else if (state.Action == CatAction.Groom)
            {
                DrawGroomingPaw(g, new PointF(6.5f, 6.0f), groomPawPos, settings);
            }
            else
            {
                DrawCutePaw(g, nearFrontPaw.X, nearFrontPaw.Y, 5.4f, 3.7f, settings, false);
            }

            bodyPath.Dispose();
            headPath.Dispose();
            leftEarPath.Dispose();
            rightEarPath.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 2. WALKING, RUNNING, AND TWO-PAW DRAG HOLD POSE
        // =========================================================================
        private static void DrawWalkRunDragPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            bool isRunning = (state.Action == CatAction.Run);
            bool isDrag = (state.Action == CatAction.DragHold);
            float phase = state.WalkPhase;

            float bob = isDrag ? (float)Math.Sin(phase) * 1.1f : -(float)Math.Abs(Math.Sin(phase)) * (isRunning ? 3.8f : 1.8f);
            float bodyTilt = isDrag ? -5.0f : (isRunning ? (float)Math.Sin(phase) * 6.5f : (float)Math.Sin(phase) * 2.2f);
            float stretch = isRunning ? 1.14f : (isDrag ? 1.10f : 1.0f);

            PointF backLegFar;
            PointF backLegNear;
            PointF frontLegFar;
            PointF frontLegNear;

            if (isDrag)
            {
                // Both front paws stretched eagerly forward grabbing the dragged item!
                float tug = (float)Math.Sin(phase) * 2.5f;
                backLegFar = new PointF(-15f - tug, 16.0f);
                backLegNear = new PointF(-10f + tug, 17.0f);
                frontLegFar = new PointF(28f, 6.0f);
                frontLegNear = new PointF(25f, 12.5f);
            }
            else if (isRunning)
            {
                float gall = (float)Math.Sin(phase);
                float gallCos = (float)Math.Cos(phase);
                backLegFar = new PointF(-17f - gall * 8.5f, 14.5f - Math.Max(0f, -gallCos) * 4.5f);
                backLegNear = new PointF(-13f - gall * 9.5f, 16.0f - Math.Max(0f, -gallCos) * 5.0f);
                frontLegFar = new PointF(13f + gall * 8.5f, 14.5f - Math.Max(0f, gallCos) * 4.5f);
                frontLegNear = new PointF(17f + gall * 9.5f, 15.5f - Math.Max(0f, gallCos) * 5.0f);
            }
            else
            {
                backLegFar = ComputeLegFoot(-12f, 15.5f, phase + (float)Math.PI, 5.8f, 3.2f);
                backLegNear = ComputeLegFoot(-10f, 16.5f, phase, 5.8f, 3.2f);
                frontLegFar = ComputeLegFoot(10f, 15.5f, phase, 5.8f, 3.2f);
                frontLegNear = ComputeLegFoot(12f, 16.5f, phase + (float)Math.PI, 5.8f, 3.2f);
            }

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
            {
                float sw = (isRunning || isDrag) ? 46f : 40f;
                g.FillEllipse(sh, -sw * 0.5f, 16.5f, sw, 7.5f);
            }

            g.TranslateTransform(0f, bob);
            g.RotateTransform(state.MoveTiltDeg * 0.55f);

            PointF[] tailPts = BuildWalkTailPoints(state, isRunning);
            GraphicsPath bodyPath = CreateWalkBodyPath(stretch, bodyTilt);

            float headX = 14.5f * stretch;
            float headY = -6.5f - (isRunning ? 1.5f : 0f) + (isDrag ? 1.2f : (float)Math.Sin(phase * 2f) * 0.7f);
            float headTilt = (isRunning ? 6f : (isDrag ? 8f : 2f)) + state.HeadTiltDeg * flip * 0.4f;

            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);
            GraphicsPath leftEarPath = CreateEarPath(headX, headY, headTilt, -1f, state.EarTwitchLeft, isRunning ? 0.18f : 0f, isRunning || isDrag);
            GraphicsPath rightEarPath = CreateEarPath(headX, headY, headTilt, 1f, state.EarTwitchRight, isRunning ? 0.18f : 0f, isRunning || isDrag);

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.2f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 10.4f, rimColor);
                    DrawLegStroke(g, new PointF(-11f, 5f), backLegFar, 10.4f, rimColor);
                    DrawLegStroke(g, new PointF(9f, 5f), frontLegFar, 10.4f, rimColor);
                    g.DrawPath(rimPen, bodyPath);
                    DrawLegStroke(g, new PointF(-9f, 6f), backLegNear, 10.6f, rimColor);
                    DrawLegStroke(g, new PointF(11f, 6f), frontLegNear, 10.6f, rimColor);
                    g.DrawPath(rimPen, leftEarPath);
                    g.DrawPath(rimPen, rightEarPath);
                    g.DrawPath(rimPen, headPath);
                }
            }

            DrawWalkingLeg(g, new PointF(-11f, 5f), backLegFar, settings, true);
            DrawWalkingLeg(g, new PointF(9f, 5f), frontLegFar, settings, true);

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.0f, tailColor, settings);

            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, true);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            DrawWalkingLeg(g, new PointF(-9f, 6f), backLegNear, settings, false);
            DrawWalkingLeg(g, new PointF(11f, 6f), frontLegNear, settings, false);

            if (settings.ShowCollar)
            {
                DrawCollar(g, headX - 5.5f, headY + 12f, 10.5f, settings.CollarColor);
            }

            DrawEars(g, leftEarPath, rightEarPath, headX, headY, headTilt, state, settings, isRunning || isDrag);
            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, false, false);

            bodyPath.Dispose();
            headPath.Dispose();
            leftEarPath.Dispose();
            rightEarPath.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 2B. FAST CURSOR ZOOMIE DASH POSE (AERODYNAMIC STRETCH + SPEED LINES!)
        // =========================================================================
        private static void DrawDashPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            float pulse = (float)Math.Sin(state.DashPhase);
            float lift = -5.5f - Math.Abs(pulse) * 2.5f;

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            // Long sleek speed shadow below
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(30, 0, 0, 0)))
            {
                g.FillEllipse(sh, -32f, 15.5f, 64f, 6.0f);
            }

            g.TranslateTransform(0f, lift);
            g.RotateTransform(state.DashAngleDeg);

            // Crisp anime/cartoon speed lines streaking behind the cat!
            DrawDashSpeedLines(g, state.DashPhase, settings);

            // Subtle trailing motion-blur ghost silhouette for extra zoomie punch!
            using (SolidBrush ghost = new SolidBrush(Color.FromArgb(52, settings.FurColor)))
            {
                g.FillEllipse(ghost, -40f, -6.5f, 44f, 15.5f);
                g.FillEllipse(ghost, -24f, -9.5f, 18f, 14f);
            }

            // Streaming horizontal comet tail!
            PointF[] tailPts = new PointF[]
            {
                new PointF(-21f, 0f),
                new PointF(-33f, -1.5f + pulse * 2.2f),
                new PointF(-44f, -3.0f - pulse * 2.5f),
                new PointF(-54f, -1.5f + pulse * 1.8f)
            };

            // Aerodynamic stretched torpedo body (1.38x long, sleek profile)
            GraphicsPath bodyPath = new GraphicsPath();
            bodyPath.AddEllipse(-23.5f, -6.2f, 45.5f, 15.6f);

            float headX = 21.5f;
            float headY = -3.8f;
            float headTilt = 10f;
            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);

            // Classic full-zoomie swept-back "airplane ears"!
            GraphicsPath earL = CreateAirplaneEarPath(headX, headY, headTilt, -1f);
            GraphicsPath earR = CreateAirplaneEarPath(headX, headY, headTilt, 1f);

            // Superman-cat outstretched front paws & kicked-back hind paws!
            PointF frontFar = new PointF(35.5f, 2.5f + pulse * 1.5f);
            PointF frontNear = new PointF(33.5f, 7.2f - pulse * 1.5f);
            PointF backFar = new PointF(-33.5f, 6.5f - pulse * 1.8f);
            PointF backNear = new PointF(-29.5f, 10.5f + pulse * 1.8f);

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.0f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 9.8f, rimColor);
                    DrawLegStroke(g, new PointF(-18f, 3f), backFar, 9.8f, rimColor);
                    DrawLegStroke(g, new PointF(15f, 3f), frontFar, 9.6f, rimColor);
                    g.DrawPath(rimPen, bodyPath);
                    DrawLegStroke(g, new PointF(-15f, 5f), backNear, 10.0f, rimColor);
                    DrawLegStroke(g, new PointF(17f, 5f), frontNear, 9.8f, rimColor);
                    g.DrawPath(rimPen, earL);
                    g.DrawPath(rimPen, earR);
                    g.DrawPath(rimPen, headPath);
                }
            }

            DrawWalkingLeg(g, new PointF(-18f, 3f), backFar, settings, true);
            DrawWalkingLeg(g, new PointF(15f, 3f), frontFar, settings, true);

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 5.6f, tailColor, settings);

            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, true);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            DrawWalkingLeg(g, new PointF(-15f, 5f), backNear, settings, false);
            DrawWalkingLeg(g, new PointF(17f, 5f), frontNear, settings, false);

            if (settings.ShowCollar)
            {
                DrawCollar(g, headX - 6.5f, headY + 9.5f, 9.5f, settings.CollarColor);
            }

            Color earFur = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            using (SolidBrush eb = new SolidBrush(earFur))
            {
                g.FillPath(eb, earL);
                g.FillPath(eb, earR);
            }

            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, false, false);

            bodyPath.Dispose();
            headPath.Dispose();
            earL.Dispose();
            earR.Dispose();
            g.Restore(st);
        }

        private static GraphicsPath CreateAirplaneEarPath(float cx, float cy, float tiltDeg, float side)
        {
            GraphicsPath path = new GraphicsPath();
            // Flattened aerodynamic ears swept sharply backward (-X)!
            float yOff = side < 0f ? -10.5f : -8.5f;
            float xBase = side < 0f ? -3.0f : 3.5f;
            path.AddPolygon(new PointF[]
            {
                new PointF(xBase + 3.0f, yOff + 1.5f),
                new PointF(xBase - 14.5f, yOff - 5.5f),
                new PointF(xBase - 5.0f, yOff + 6.0f)
            });

            Matrix m = new Matrix();
            m.Translate(cx, cy);
            m.Rotate(tiltDeg);
            path.Transform(m);
            m.Dispose();
            return path;
        }

        private static void DrawDashSpeedLines(Graphics g, float phase, AppSettings settings)
        {
            float shift = ((phase * 7.5f) % 18f);
            Color lineCore = IsDarkCoat(settings.FurColor)
                ? Color.FromArgb(205, 250, 246, 236)
                : Color.FromArgb(185, settings.EyeColor);
            Color lineHalo = IsDarkCoat(settings.FurColor)
                ? Color.FromArgb(135, 32, 32, 38)
                : Color.FromArgb(145, 255, 255, 255);

            float[] ys = new float[] { -14.5f, -4.0f, 8.5f, 15.0f };
            float[] lens = new float[] { 24f, 30f, 22f, 17f };
            float[] starts = new float[] { -22f, -30f, -26f, -18f };

            using (Pen haloPen = new Pen(lineHalo, 3.8f))
            using (Pen corePen = new Pen(lineCore, 2.0f))
            {
                haloPen.StartCap = LineCap.Round; haloPen.EndCap = LineCap.Round;
                corePen.StartCap = LineCap.Round; corePen.EndCap = LineCap.Round;

                for (int i = 0; i < ys.Length; i++)
                {
                    float x1 = starts[i] - ((shift + i * 5f) % 14f);
                    float x2 = x1 - lens[i];
                    g.DrawLine(haloPen, x1, ys[i], x2, ys[i]);
                    g.DrawLine(corePen, x1, ys[i], x2, ys[i]);
                }
            }
        }

        // =========================================================================
        // 2C. DASH BRAKE SKID-STOP POSE (BRACED PAWS LEANING BACK!)
        // =========================================================================
        private static void DrawDashSkidPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(46, 0, 0, 0)))
            {
                g.FillEllipse(sh, -23f, 15.5f, 46f, 8.5f);
            }

            // Lean back dramatically into the skid!
            g.RotateTransform(-11f);

            PointF[] tailPts = new PointF[]
            {
                new PointF(-15f, 10f),
                new PointF(-28f, 4f),
                new PointF(-32f, -9f),
                new PointF(-24f, -19f)
            };

            GraphicsPath bodyPath = CreateSitBodyPath(1.06f, 0.92f, -3.5f);
            float headX = 1.5f;
            float headY = -12.0f;
            float headTilt = -9f;
            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);
            GraphicsPath earL = CreateEarPath(headX, headY, headTilt, -1f, 0.5f, 0f, true);
            GraphicsPath earR = CreateEarPath(headX, headY, headTilt, 1f, 0.5f, 0f, true);

            // Both front paws planted stiffly forward braking!
            PointF braceFar = new PointF(21.5f, 16.0f);
            PointF braceNear = new PointF(16.5f, 18.0f);

            if (settings.StickerOutline)
            {
                using (Pen rp = new Pen(rimColor, 5.2f))
                {
                    rp.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 10.4f, rimColor);
                    DrawLegStroke(g, new PointF(9f, 5f), braceFar, 10.2f, rimColor);
                    g.DrawPath(rp, bodyPath);
                    DrawLegStroke(g, new PointF(5f, 7f), braceNear, 10.4f, rimColor);
                    g.DrawPath(rp, earL);
                    g.DrawPath(rp, earR);
                    g.DrawPath(rp, headPath);
                }
            }

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.0f, tailColor, settings);
            DrawWalkingLeg(g, new PointF(9f, 5f), braceFar, settings, true);

            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, false);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            DrawWalkingLeg(g, new PointF(5f, 7f), braceNear, settings, false);
            if (settings.ShowCollar)
            {
                DrawCollar(g, headX - 2.0f, headY + 13.5f, 11.0f, settings.CollarColor);
            }

            DrawEars(g, earL, earR, headX, headY, headTilt, state, settings, true);
            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, false, false);

            bodyPath.Dispose();
            headPath.Dispose();
            earL.Dispose();
            earR.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 2D. HOLD LEFT-CLICK: BOTH-HANDS LASER POINTER TAP & HOLD POSE!
        //     No duplicate laser dot drawn here (the hardware Windows cursor itself
        //     turns into the glowing red laser dot!). Cat uses BOTH front paws together
        //     to raise, pounce-tap down, and pin/hold the laser — or bound after it!
        // =========================================================================
        private static void DrawLaserCatchPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            float phase = state.LaserCatchPhase;
            float tapT = state.LaserTapTimer;
            bool isChasing = (state.LaserChaseSpeed > 42f);

            // Compute actual cursor/laser direction in cat-local flipped coordinates
            float scale = Math.Max(0.5f, settings.SizeScale);
            float rawLaserX = ((state.CursorX - state.CatX) / scale) * flip;
            float rawLaserY = (state.CursorY - state.CatY) / scale;
            float laserDist = (float)Math.Sqrt(rawLaserX * rawLaserX + rawLaserY * rawLaserY);
            if (laserDist < 22f)
            {
                rawLaserX = 42f;
                rawLaserY = -2f;
            }
            else if (laserDist > 64f)
            {
                rawLaserX *= 64f / laserDist;
                rawLaserY *= 64f / laserDist;
            }

            // Target spot just in front of the cat where both paws tap & hold the laser
            float holdX = Math.Max(29f, Math.Min(rawLaserX - 4.0f, 38.0f));
            float holdY = Math.Max(2f, Math.Min(rawLaserY + 6.5f, 15.5f));

            // Double-paw raise -> slap down -> pin & hold (plus occasional cute re-pat every ~1.3s!)
            float raiseLift = 0f;
            float pressSquash = 0f;
            float bodyTilt = 6f;

            if (!isChasing)
            {
                if (tapT < 0.09f)
                {
                    // Quick eager raise: both paws lift up together ready to pounce!
                    float u = tapT / 0.09f;
                    raiseLift = (float)Math.Sin(u * Math.PI * 0.5f) * 14.5f;
                    bodyTilt = -4f * u;
                }
                else if (tapT < 0.22f)
                {
                    // Snappy slap down together onto the laser dot!
                    float u = (tapT - 0.09f) / 0.13f;
                    raiseLift = (1f - u * u) * 14.5f;
                    pressSquash = (u > 0.7f) ? (u - 0.7f) / 0.3f * 2.2f : 0f;
                    bodyTilt = -4f + 12f * u;
                }
                else
                {
                    // Pin & hold both paws down together, with a cute gentle double-paw re-pat every ~1.3s!
                    float cycle = (tapT - 0.22f) % 1.30f;
                    if (cycle > 1.02f)
                    {
                        float u = (cycle - 1.02f) / 0.28f;
                        raiseLift = (float)Math.Sin(u * Math.PI) * 5.8f;
                    }
                    pressSquash = 0.8f + 0.5f * (float)Math.Sin(phase * 1.4f);
                    bodyTilt = 7.5f;
                }
            }

            float crouchBob = isChasing
                ? -(float)Math.Abs(Math.Sin(state.WalkPhase)) * 3.8f
                : (-raiseLift * 0.22f + pressSquash * 0.55f);

            PointF frontFar;
            PointF frontNear;
            PointF backFar;
            PointF backNear;

            if (isChasing)
            {
                // Double-paw bounding chase: BOTH front paws lunge forward together toward the moving laser!
                float bound = (float)Math.Sin(state.WalkPhase);
                float lunge = 0.55f + 0.45f * Math.Max(0f, bound);
                float pawArcY = -Math.Max(0f, bound) * 6.5f;

                frontFar = new PointF(21f + (holdX - 21f) * lunge + 2.0f, 12.5f + (holdY - 12.5f) * lunge + pawArcY - 2.2f);
                frontNear = new PointF(18f + (holdX - 18f) * lunge - 1.0f, 14.5f + (holdY - 14.5f) * lunge + pawArcY + 1.0f);

                // Hind legs kick back together in joyful bunny-hop bounds!
                float kick = -bound * 8.5f;
                float hindLift = Math.Max(0f, -bound) * 5.0f;
                backFar = new PointF(-15f + kick, 15.5f - hindLift);
                backNear = new PointF(-11f + kick * 0.9f, 16.5f - hindLift);
                bodyTilt = -bound * 8.5f;
            }
            else
            {
                // BOTH front paws side-by-side tapping & holding the laser together!
                float tapRetract = raiseLift * 0.35f;
                frontFar = new PointF(holdX + 1.5f - tapRetract, holdY - 2.6f - raiseLift + pressSquash * 0.4f);
                frontNear = new PointF(holdX - 2.5f - tapRetract, holdY + 0.8f - raiseLift + pressSquash * 0.4f);

                backFar = new PointF(-15.5f, 16.0f);
                backNear = new PointF(-11.5f, 17.0f);
            }

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(42, 0, 0, 0)))
            {
                g.FillEllipse(sh, -24f, 16.0f, 48f, 8.0f);
            }

            g.TranslateTransform(0f, crouchBob);

            // Excited low hunter tail flicking back & forth!
            float tailFlick = (float)Math.Sin(phase * 1.8f) * 6.0f;
            PointF[] tailPts = new PointF[]
            {
                new PointF(-18f, 3f),
                new PointF(-29f, 5f + tailFlick * 0.35f),
                new PointF(-37f, -1f + tailFlick * 0.7f),
                new PointF(-33f + tailFlick * 0.4f, -11f + tailFlick * 0.4f)
            };

            // Low crouched predator torso shifted back so face stays cleanly clear of the red laser cursor
            GraphicsPath bodyPath = new GraphicsPath();
            Matrix bm = new Matrix();
            bm.RotateAt(bodyTilt, new PointF(-2f, 4f));
            bodyPath.AddEllipse(-20f, -3.5f, 34.5f, 17.5f);
            bodyPath.Transform(bm);
            bm.Dispose();

            float headX = 10.8f + (isChasing ? 1.5f : (pressSquash * 0.7f));
            float headY = -5.0f + (isChasing ? -0.5f : (1.2f - raiseLift * 0.14f + pressSquash * 0.5f));
            float headTilt = 9f - raiseLift * 0.55f;

            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);
            GraphicsPath leftEarPath = CreateEarPath(headX, headY, headTilt, -1f, 0.25f, 0.08f, true);
            GraphicsPath rightEarPath = CreateEarPath(headX, headY, headTilt, 1f, 0.25f, 0.08f, true);

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.2f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 10.4f, rimColor);
                    DrawLegStroke(g, new PointF(-14f, 6f), backFar, 10.2f, rimColor);
                    DrawLegStroke(g, new PointF(11f, 4.5f), frontFar, 10.2f, rimColor);
                    g.DrawPath(rimPen, bodyPath);
                    DrawLegStroke(g, new PointF(-10f, 7f), backNear, 10.4f, rimColor);
                    DrawLegStroke(g, new PointF(9f, 6.5f), frontNear, 10.4f, rimColor);
                    g.DrawPath(rimPen, leftEarPath);
                    g.DrawPath(rimPen, rightEarPath);
                    g.DrawPath(rimPen, headPath);
                }
            }

            DrawWalkingLeg(g, new PointF(-14f, 6f), backFar, settings, true);
            DrawWalkingLeg(g, new PointF(11f, 4.5f), frontFar, settings, true);

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.0f, tailColor, settings);

            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, true);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            DrawWalkingLeg(g, new PointF(-10f, 7f), backNear, settings, false);
            DrawWalkingLeg(g, new PointF(9f, 6.5f), frontNear, settings, false);

            if (settings.ShowCollar)
            {
                DrawCollar(g, headX - 5.5f, headY + 11.5f, 10.0f, settings.CollarColor);
            }

            DrawEars(g, leftEarPath, rightEarPath, headX, headY, headTilt, state, settings, true);
            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, false, false);

            bodyPath.Dispose();
            headPath.Dispose();
            leftEarPath.Dispose();
            rightEarPath.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 3. MIDDLE CLICK: JOYFUL AIRBORNE POUNCE HOP POSE
        // =========================================================================
        private static void DrawPounceHopPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            float arc = (float)Math.Sin(state.PounceProgress * Math.PI);
            float liftY = -arc * 18f;
            float pitch = -16f * arc;

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            // Soft shrinking ground shadow below the jumping cat
            using (SolidBrush sh = new SolidBrush(Color.FromArgb((int)(42 * (1f - arc * 0.45f)), 0, 0, 0)))
            {
                float sw = 38f * (1f - arc * 0.35f);
                g.FillEllipse(sh, -sw * 0.5f, 17f, sw, 6.5f);
            }

            g.TranslateTransform(0f, liftY);
            g.RotateTransform(pitch);

            PointF[] tailPts = new PointF[]
            {
                new PointF(-12f, 6f),
                new PointF(-24f, 10f),
                new PointF(-31f, 2f),
                new PointF(-28f, -10f)
            };

            GraphicsPath bodyPath = new GraphicsPath();
            bodyPath.AddEllipse(-15f, -7f, 30f, 22f);

            float headX = 7f;
            float headY = -12f;
            GraphicsPath headPath = CreateHeadPath(headX, headY, 8f);
            GraphicsPath leftEarPath = CreateEarPath(headX, headY, 8f, -1f, 0.3f, 0f, true);
            GraphicsPath rightEarPath = CreateEarPath(headX, headY, 8f, 1f, 0.3f, 0f, true);

            // All 4 paws happily flung out in an adorable star-pounce!
            PointF fl = new PointF(21f, -3f);
            PointF fr = new PointF(18f, 5f);
            PointF bl = new PointF(-19f, 15f);
            PointF br = new PointF(-11f, 18f);

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.2f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 10.4f, rimColor);
                    DrawLegStroke(g, new PointF(-9f, 6f), bl, 10.2f, rimColor);
                    DrawLegStroke(g, new PointF(-5f, 8f), br, 10.2f, rimColor);
                    DrawLegStroke(g, new PointF(10f, 1f), fl, 10.2f, rimColor);
                    DrawLegStroke(g, new PointF(8f, 5f), fr, 10.2f, rimColor);
                    g.DrawPath(rimPen, bodyPath);
                    g.DrawPath(rimPen, leftEarPath);
                    g.DrawPath(rimPen, rightEarPath);
                    g.DrawPath(rimPen, headPath);
                }
            }

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.0f, tailColor, settings);
            DrawWalkingLeg(g, new PointF(-9f, 6f), bl, settings, true);
            DrawWalkingLeg(g, new PointF(10f, 1f), fl, settings, true);

            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, false);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            DrawWalkingLeg(g, new PointF(-5f, 8f), br, settings, false);
            DrawWalkingLeg(g, new PointF(8f, 5f), fr, settings, false);

            DrawEars(g, leftEarPath, rightEarPath, headX, headY, 8f, state, settings, true);
            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, 8f, settings);
            DrawFace(g, headX, headY, 8f, state, settings, flip, false, false);

            bodyPath.Dispose();
            headPath.Dispose();
            leftEarPath.Dispose();
            rightEarPath.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 4. MOUSE WHEEL SCROLL: TUMBLING FUZZBALL SPIN POSE
        // =========================================================================
        private static void DrawScrollSpinPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            GraphicsState st = g.Save();

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
            {
                g.FillEllipse(sh, -18f, 16f, 36f, 7f);
            }

            // Cute swirling motion arcs around the rolling ball!
            Color swirlCol = IsDarkCoat(settings.FurColor)
                ? Color.FromArgb(145, 248, 246, 240)
                : Color.FromArgb(135, 45, 42, 48);
            using (Pen swPen = new Pen(swirlCol, 2.0f))
            {
                swPen.StartCap = LineCap.Round;
                swPen.EndCap = LineCap.Round;
                g.DrawArc(swPen, -27f, -25f, 54f, 54f, (state.ScrollSpinAngle * 0.7f) % 360f, 55f);
                g.DrawArc(swPen, -27f, -25f, 54f, 54f, (state.ScrollSpinAngle * 0.7f + 180f) % 360f, 55f);
            }

            g.TranslateTransform(0f, 1f);
            g.RotateTransform(state.ScrollSpinAngle);

            GraphicsPath ball = new GraphicsPath();
            ball.AddEllipse(-18f, -18f, 36f, 36f);

            GraphicsPath ear1 = CreateEarPath(0f, -6f, -15f, -1f, 0f, 0.35f, false);
            GraphicsPath ear2 = CreateEarPath(0f, -6f, -15f, 1f, 0f, 0.35f, false);

            PointF[] tailPts = new PointF[]
            {
                new PointF(-14f, 11f),
                new PointF(-20f, 2f),
                new PointF(-17f, -10f),
                new PointF(-8f, -17f)
            };

            if (settings.StickerOutline)
            {
                using (Pen rp = new Pen(rimColor, 5.0f))
                {
                    rp.LineJoin = LineJoin.Round;
                    g.DrawPath(rp, ear1);
                    g.DrawPath(rp, ear2);
                    g.DrawPath(rp, ball);
                    DrawTailStroke(g, tailPts, 10.0f, rimColor);
                }
            }

            DrawEars(g, ear1, ear2, 0f, -6f, -15f, state, settings, false);
            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, ball);
            }
            DrawBodyMarkings(g, ball, settings, true);
            DrawSoftBodyShading(g, ball, settings.FurColor);

            // Tucked happy face peeking on the spinning ball
            DrawFace(g, 2f, -3f, 0f, state, settings, 1f, true, false);

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 5.8f, tailColor, settings);

            ball.Dispose();
            ear1.Dispose();
            ear2.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 5. BUSY / LOADING CURSOR: PLAYFUL TAIL-CHASE SPIN POSE
        // =========================================================================
        private static void DrawLoadChasePose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            GraphicsState st = g.Save();

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(42, 0, 0, 0)))
            {
                g.FillEllipse(sh, -22f, 14f, 44f, 8f);
            }

            // Orbiting curved chase posture
            float spinDeg = (state.LoadSpinPhase * 57.3f) % 360f;
            float hop = -(float)Math.Abs(Math.Sin(state.LoadSpinPhase * 2f)) * 3.5f;
            g.TranslateTransform(0f, hop);

            // Crisp loading orbit indicator framing the chasing cat
            using (Pen orbit = new Pen(Color.FromArgb(190, settings.EyeColor), 2.5f))
            {
                orbit.StartCap = LineCap.Round;
                orbit.EndCap = LineCap.Round;
                g.DrawArc(orbit, -31f, -26f, 62f, 52f, spinDeg, 125f);
                g.DrawArc(orbit, -31f, -26f, 62f, 52f, spinDeg + 180f, 75f);
            }

            // Cat turns left/right rhythmically while chasing its curving tail!
            float flip = Math.Cos(state.LoadSpinPhase) >= 0 ? 1f : -1f;
            g.ScaleTransform(flip, 1f);

            PointF[] tailPts = new PointF[]
            {
                new PointF(-12f, 8f),
                new PointF(-24f, 3f),
                new PointF(-22f, -12f),
                new PointF(-8f, -16f)
            };

            GraphicsPath bodyPath = CreateSitBodyPath(1.04f, 0.96f, 2f);
            float headX = 5f;
            float headY = -12f;
            float tilt = -12f + (float)Math.Sin(state.LoadSpinPhase * 2f) * 8f;
            GraphicsPath headPath = CreateHeadPath(headX, headY, tilt);
            GraphicsPath earL = CreateEarPath(headX, headY, tilt, -1f, 0.4f, 0f, true);
            GraphicsPath earR = CreateEarPath(headX, headY, tilt, 1f, 0.4f, 0f, true);

            if (settings.StickerOutline)
            {
                using (Pen rp = new Pen(rimColor, 5.2f))
                {
                    rp.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 10.4f, rimColor);
                    g.DrawPath(rp, bodyPath);
                    g.DrawPath(rp, earL);
                    g.DrawPath(rp, earR);
                    g.DrawPath(rp, headPath);
                }
            }

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.0f, tailColor, settings);

            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, false);
            DrawCutePaw(g, 12f, 17f, 5f, 3.5f, settings, true);
            DrawCutePaw(g, 5f, 18f, 5.2f, 3.6f, settings, false);

            DrawEars(g, earL, earR, headX, headY, tilt, state, settings, true);
            using (SolidBrush fb = new SolidBrush(settings.FurColor))
            {
                g.FillPath(fb, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, tilt, settings);
            DrawFace(g, headX, headY, tilt, state, settings, flip, false, false);

            bodyPath.Dispose();
            headPath.Dispose();
            earL.Dispose();
            earR.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 6. PETTING / GENTLE SHAKE: CALM, STILL, HAPPY PURR POSE
        // =========================================================================
        private static void DrawGentlePurrPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            float breath = (float)Math.Sin(state.BreathPhase * 1.15f);
            float purrPulse = (float)Math.Sin(state.PurrWigglePhase);

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(46, 0, 0, 0)))
            {
                g.FillEllipse(sh, -21f, 15.5f, 40f, 9f);
            }

            // Soft cozy purr arcs gently pulsing beside the still sitting cat
            Color vibCol = IsDarkCoat(settings.FurColor)
                ? Color.FromArgb(145, 250, 224, 155)
                : Color.FromArgb(135, 220, 128, 148);
            using (Pen vp = new Pen(vibCol, 1.7f))
            {
                vp.StartCap = LineCap.Round;
                vp.EndCap = LineCap.Round;
                g.DrawArc(vp, -26f + purrPulse * 0.8f, -14f, 9f, 20f, 130, 100);
                g.DrawArc(vp, 21f - purrPulse * 0.8f, -14f, 9f, 20f, -50, 100);
            }

            PointF[] tailPts = BuildSitTailPoints(state, 0.15f);
            GraphicsPath bodyPath = CreateSitBodyPath(1f - breath * 0.015f, 1f + breath * 0.028f, 0f);

            float headX = 5.5f;
            float headY = -12.0f - breath * 0.6f;
            float headTilt = 3.5f + breath * 1.5f;

            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);
            GraphicsPath leftEarPath = CreateEarPath(headX, headY, headTilt, -1f, 0f, 0.14f, false);
            GraphicsPath rightEarPath = CreateEarPath(headX, headY, headTilt, 1f, 0f, 0.14f, false);

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.2f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 10.6f, rimColor);
                    g.DrawPath(rimPen, bodyPath);
                    g.DrawPath(rimPen, leftEarPath);
                    g.DrawPath(rimPen, rightEarPath);
                    g.DrawPath(rimPen, headPath);
                    DrawPawOutline(g, 13f, 17.5f, 5.2f, 3.6f, rimColor, 4.6f);
                    DrawPawOutline(g, 5.5f, 18.5f, 5.5f, 3.8f, rimColor, 4.6f);
                }
            }

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.2f, tailColor, settings);

            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, false);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            if (settings.ShowCollar)
            {
                DrawCollar(g, headX - 2.5f, headY + 13.5f, 11.5f, settings.CollarColor);
            }

            DrawCutePaw(g, 13f, 17.5f, 5.0f, 3.5f, settings, true);
            DrawEars(g, leftEarPath, rightEarPath, headX, headY, headTilt, state, settings, false);
            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, true, false);
            DrawCutePaw(g, 5.5f, 18.5f, 5.4f, 3.7f, settings, false);

            bodyPath.Dispose();
            headPath.Dispose();
            leftEarPath.Dispose();
            rightEarPath.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // 7. HARD SHAKE: DIZZY FLOP OVER ON BACK WITH ORBITING STARS!
        // =========================================================================
        private static void DrawDizzyFlopPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            float t = state.DizzyPhase;
            float wiggle = (float)Math.Sin(t * 7.5f);
            float wiggle2 = (float)Math.Cos(t * 9.0f);

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(44, 0, 0, 0)))
            {
                g.FillEllipse(sh, -25f, 12f, 50f, 9f);
            }

            g.RotateTransform(wiggle * 5.0f);

            PointF[] tailPts = new PointF[]
            {
                new PointF(-18f, 8f),
                new PointF(-28f, 10f + wiggle * 3.5f),
                new PointF(-32f, 0f + wiggle2 * 4f),
                new PointF(-26f, -9f + wiggle * 3f)
            };

            GraphicsPath bodyPath = new GraphicsPath();
            bodyPath.AddEllipse(-21f, -6f, 38f, 23f);

            float headX = 14f;
            float headY = 2.5f;
            float headTilt = -22f + wiggle * 6f;

            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);
            GraphicsPath leftEarPath = CreateEarPath(headX, headY, headTilt, -1f, 0f, 0.35f, false);
            GraphicsPath rightEarPath = CreateEarPath(headX, headY, headTilt, 1f, 0f, 0.35f, false);

            PointF p1Base = new PointF(7.5f, -2.5f);
            PointF p2Base = new PointF(2.5f, -3.5f);
            PointF p3Base = new PointF(-9.5f, -2.5f);
            PointF p4Base = new PointF(-14.5f, -1.5f);

            PointF p1 = new PointF(5.0f + wiggle * 3.0f, -12.0f - wiggle2 * 2.2f);
            PointF p2 = new PointF(-0.5f - wiggle * 2.8f, -13.5f + wiggle2 * 2.0f);
            PointF p3 = new PointF(-10.5f + wiggle2 * 3.0f, -12.0f - wiggle * 2.2f);
            PointF p4 = new PointF(-16.5f - wiggle2 * 2.8f, -10.0f + wiggle * 2.0f);

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.2f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    DrawTailStroke(g, tailPts, 10.2f, rimColor);
                    g.DrawPath(rimPen, bodyPath);
                    DrawLegStroke(g, p1Base, p1, 10.2f, rimColor);
                    DrawLegStroke(g, p2Base, p2, 10.2f, rimColor);
                    DrawLegStroke(g, p3Base, p3, 10.2f, rimColor);
                    DrawLegStroke(g, p4Base, p4, 10.2f, rimColor);
                    g.DrawPath(rimPen, leftEarPath);
                    g.DrawPath(rimPen, rightEarPath);
                    g.DrawPath(rimPen, headPath);
                }
            }

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 5.8f, tailColor, settings);

            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, bodyPath);
            }

            Color bellyColor = (settings.Pattern == CoatPattern.Tuxedo || settings.Pattern == CoatPattern.Calico)
                ? settings.SecondaryColor
                : Lighten(settings.FurColor, IsDarkCoat(settings.FurColor) ? 0.16f : 0.35f);
            using (SolidBrush bellyBrush = new SolidBrush(bellyColor))
            {
                g.FillEllipse(bellyBrush, -13f, -5.5f, 22f, 13f);
            }

            DrawRollAirLeg(g, p2Base, p2, settings, true);
            DrawRollAirLeg(g, p4Base, p4, settings, true);
            DrawRollAirLeg(g, p1Base, p1, settings, false);
            DrawRollAirLeg(g, p3Base, p3, settings, false);

            DrawEars(g, leftEarPath, rightEarPath, headX, headY, headTilt, state, settings, false);
            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, false, true);

            // Orbiting golden dizzy stars right above the cat's spinning head!
            DrawDizzyStars(g, headX + 2f, headY - 17f, t * 4.5f);

            bodyPath.Dispose();
            headPath.Dispose();
            leftEarPath.Dispose();
            rightEarPath.Dispose();
            g.Restore(st);
        }

        private static void DrawDizzyStars(Graphics g, float cx, float cy, float angleOffset)
        {
            using (Pen halo = new Pen(Color.FromArgb(180, 34, 30, 38), 1.8f))
            using (SolidBrush starBrush = new SolidBrush(Color.FromArgb(250, 250, 206, 62)))
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = angleOffset + i * (float)(Math.PI * 2.0 / 3.0);
                    float sx = cx + (float)Math.Cos(a) * 14f;
                    float sy = cy + (float)Math.Sin(a) * 5.2f;
                    DrawTinyStar(g, sx, sy, 4.4f, starBrush, halo);
                }
            }
        }

        private static void DrawTinyStar(Graphics g, float cx, float cy, float r, Brush fill, Pen outline)
        {
            PointF[] pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                float rad = (i % 2 == 0) ? r : r * 0.45f;
                float ang = (float)(-Math.PI * 0.5 + i * Math.PI / 5.0);
                pts[i] = new PointF(cx + (float)Math.Cos(ang) * rad, cy + (float)Math.Sin(ang) * rad);
            }
            g.DrawPolygon(outline, pts);
            g.FillPolygon(fill, pts);
        }

        // =========================================================================
        // 8. CURLED-UP SLEEPING CINNAMON ROLL POSE (NAP)
        // =========================================================================
        private static void DrawNapPose(Graphics g, CatState state, AppSettings settings, Color rimColor)
        {
            float flip = state.Facing >= 0f ? 1f : -1f;
            float breath = (float)Math.Sin(state.BreathPhase);
            float sx = 1f + breath * 0.035f;
            float sy = 1f - breath * 0.025f;

            GraphicsState st = g.Save();
            g.ScaleTransform(flip, 1f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(46, 0, 0, 0)))
            {
                g.FillEllipse(sh, -25f, 10f, 50f, 10f);
            }

            g.ScaleTransform(sx, sy);

            GraphicsPath bodyPath = new GraphicsPath();
            bodyPath.AddEllipse(-22f, -9f, 42f, 26f);

            float headX = 10.5f;
            float headY = 2.8f;
            float headTilt = 16f;

            GraphicsPath headPath = CreateHeadPath(headX, headY, headTilt);
            GraphicsPath leftEarPath = CreateEarPath(headX, headY, headTilt, -1f, 0f, 0.50f, false);
            GraphicsPath rightEarPath = CreateEarPath(headX, headY, headTilt, 1f, 0f, 0.50f, false);

            PointF[] tailPts = new PointF[]
            {
                new PointF(-20f, 6.5f),
                new PointF(-16f, 17.5f),
                new PointF(-2f, 19.5f),
                new PointF(12.5f, 17.2f + breath * 0.5f)
            };

            if (settings.StickerOutline)
            {
                using (Pen rimPen = new Pen(rimColor, 5.2f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    g.DrawPath(rimPen, bodyPath);
                    g.DrawPath(rimPen, leftEarPath);
                    g.DrawPath(rimPen, rightEarPath);
                    g.DrawPath(rimPen, headPath);
                    DrawTailStroke(g, tailPts, 10.6f, rimColor);
                }
            }

            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, bodyPath);
            }
            DrawBodyMarkings(g, bodyPath, settings, true);
            DrawSoftBodyShading(g, bodyPath, settings.FurColor);

            DrawCutePaw(g, 13.5f, 13.5f, 5.2f, 3.3f, settings, false);

            DrawEars(g, leftEarPath, rightEarPath, headX, headY, headTilt, state, settings, false);
            using (SolidBrush furBrush = new SolidBrush(settings.FurColor))
            {
                g.FillPath(furBrush, headPath);
            }
            DrawHeadMarkings(g, headPath, headX, headY, headTilt, settings);
            DrawFace(g, headX, headY, headTilt, state, settings, flip, false, false);

            Color tailColor = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            DrawTail(g, tailPts, 6.2f, tailColor, settings);

            bodyPath.Dispose();
            headPath.Dispose();
            leftEarPath.Dispose();
            rightEarPath.Dispose();
            g.Restore(st);
        }

        // =========================================================================
        // SHARED ANATOMY HELPERS
        // =========================================================================
        private static GraphicsPath CreateSitBodyPath(float sx, float sy, float leanX)
        {
            GraphicsPath path = new GraphicsPath();
            PointF[] pts = new PointF[]
            {
                new PointF((-5f + leanX * 0.6f) * sx, -5f * sy),
                new PointF((10f + leanX) * sx, -4f * sy),
                new PointF((15f + leanX * 0.5f) * sx, 8f * sy),
                new PointF(12f * sx, 18.5f * sy),
                new PointF(-8f * sx, 19.5f * sy),
                new PointF(-18f * sx, 14f * sy),
                new PointF(-15f * sx, 2f * sy)
            };
            path.AddClosedCurve(pts, 0.55f);
            return path;
        }

        private static GraphicsPath CreateWalkBodyPath(float stretch, float tiltDeg)
        {
            GraphicsPath path = new GraphicsPath();
            Matrix m = new Matrix();
            m.RotateAt(tiltDeg, new PointF(0f, 2f));
            path.AddEllipse(-17f * stretch, -6.5f, 33f * stretch, 18.5f);
            path.Transform(m);
            m.Dispose();
            return path;
        }

        private static GraphicsPath CreateHeadPath(float cx, float cy, float tiltDeg)
        {
            GraphicsPath path = new GraphicsPath();
            PointF[] pts = new PointF[]
            {
                new PointF(0f, -12.5f),
                new PointF(11.5f, -9.5f),
                new PointF(14.8f, 1.5f),
                new PointF(9.5f, 10.5f),
                new PointF(0f, 12.0f),
                new PointF(-9.5f, 10.5f),
                new PointF(-14.8f, 1.5f),
                new PointF(-11.5f, -9.5f)
            };
            path.AddClosedCurve(pts, 0.45f);

            Matrix m = new Matrix();
            m.Translate(cx, cy);
            m.Rotate(tiltDeg);
            path.Transform(m);
            m.Dispose();
            return path;
        }

        private static GraphicsPath CreateEarPath(
            float cx, float cy, float tiltDeg, float side, float twitch, float droop, bool alert)
        {
            GraphicsPath path = new GraphicsPath();
            float twitchAngle = side * twitch * 14f;
            float droopAngle = side * droop * 22f;
            float alertLift = alert ? -2.2f : 0f;

            float baseInnerX = side * 3.2f;
            float baseOuterX = side * 12.6f;
            float tipX = side * (11.2f + droop * 3.5f);
            float tipY = -21.5f + alertLift + droop * 4.5f;

            path.AddBezier(
                new PointF(baseInnerX, -10.5f),
                new PointF(baseInnerX + side * 2.5f, -16.5f),
                new PointF(tipX - side * 1.8f, tipY - 0.5f),
                new PointF(tipX, tipY));
            path.AddBezier(
                new PointF(tipX, tipY),
                new PointF(tipX + side * 2.0f, tipY + 2.0f),
                new PointF(baseOuterX + side * 1.4f, -11.5f),
                new PointF(baseOuterX, -3.5f));
            path.CloseFigure();

            Matrix m = new Matrix();
            m.Translate(cx, cy);
            m.Rotate(tiltDeg + twitchAngle + droopAngle);
            path.Transform(m);
            m.Dispose();
            return path;
        }

        private static void DrawEars(
            Graphics g, GraphicsPath leftEar, GraphicsPath rightEar,
            float headX, float headY, float headTilt, CatState state, AppSettings settings, bool alert)
        {
            Color earFur = (settings.Pattern == CoatPattern.Siamese) ? settings.SecondaryColor : settings.FurColor;
            Color rightEarFur = (settings.Pattern == CoatPattern.Calico) ? settings.SecondaryColor : earFur;
            Color leftEarFur = (settings.Pattern == CoatPattern.Calico) ? settings.AccentPatchColor : earFur;

            using (SolidBrush bL = new SolidBrush(leftEarFur))
            using (SolidBrush bR = new SolidBrush(rightEarFur))
            {
                g.FillPath(bL, leftEar);
                g.FillPath(bR, rightEar);
            }

            float droop = (state.Action == CatAction.Nap) ? 0.50f
                : (state.Action == CatAction.Drowsy ? 0.35f
                : (state.Action == CatAction.DizzyFlop ? 0.35f : 0f));
            DrawInnerEar(g, headX, headY, headTilt, -1f, state.EarTwitchLeft, droop, alert, settings.InnerEarColor);
            DrawInnerEar(g, headX, headY, headTilt, 1f, state.EarTwitchRight, droop, alert, settings.InnerEarColor);
        }

        private static void DrawInnerEar(
            Graphics g, float cx, float cy, float tiltDeg, float side,
            float twitch, float droop, bool alert, Color innerColor)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(tiltDeg + side * twitch * 14f + side * droop * 22f);

            float alertLift = alert ? -1.4f : 0f;
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddPolygon(new PointF[]
                {
                    new PointF(side * 5.2f, -10.0f),
                    new PointF(side * (10.4f + droop * 2.5f), -18.2f + alertLift + droop * 3.5f),
                    new PointF(side * 10.8f, -6.2f)
                });
                using (SolidBrush b = new SolidBrush(Color.FromArgb(205, innerColor)))
                {
                    g.FillPath(b, p);
                }
            }
            g.Restore(st);
        }

        private static void DrawFace(
            Graphics g, float headX, float headY, float headTilt,
            CatState state, AppSettings settings, float flip, bool happyClosed, bool dizzyEyes)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(headX, headY);
            g.RotateTransform(headTilt);

            float fx = 2.0f;
            float fy = 1.0f;

            bool isSleepClosed = (state.Action == CatAction.Nap);
            bool isWidePlayful = (state.Action == CatAction.Swat || state.Action == CatAction.Run || state.Action == CatAction.Dash || state.Action == CatAction.DashSkid || state.Action == CatAction.PounceHop || state.Action == CatAction.LoadChase || state.Excitement > 0.45f);

            Color lineColor = IsDarkCoat(settings.FurColor)
                ? Color.FromArgb(225, 240, 230, 220)
                : Color.FromArgb(230, 42, 36, 40);

            float leftEyeX = fx - 5.2f;
            float rightEyeX = fx + 5.2f;
            float eyeY = fy - 1.5f;

            if (dizzyEyes)
            {
                DrawDizzySwirlEye(g, leftEyeX, eyeY, state.DizzyPhase * 6f, settings);
                DrawDizzySwirlEye(g, rightEyeX, eyeY, -state.DizzyPhase * 6f, settings);
            }
            else if (isSleepClosed)
            {
                using (Pen ep = new Pen(lineColor, 1.9f))
                {
                    ep.StartCap = LineCap.Round;
                    ep.EndCap = LineCap.Round;
                    g.DrawArc(ep, leftEyeX - 3.3f, eyeY - 1.5f, 6.6f, 4.6f, 15, 150);
                    g.DrawArc(ep, rightEyeX - 3.3f, eyeY - 1.5f, 6.6f, 4.6f, 15, 150);
                }
            }
            else if (happyClosed)
            {
                using (Pen ep = new Pen(lineColor, 2.0f))
                {
                    ep.StartCap = LineCap.Round;
                    ep.EndCap = LineCap.Round;
                    g.DrawArc(ep, leftEyeX - 3.4f, eyeY - 2.0f, 6.8f, 5.2f, 195, 150);
                    g.DrawArc(ep, rightEyeX - 3.4f, eyeY - 2.0f, 6.8f, 5.2f, 195, 150);
                }
                using (SolidBrush blush = new SolidBrush(Color.FromArgb(105, 245, 128, 150)))
                {
                    g.FillEllipse(blush, leftEyeX - 4.8f, eyeY + 3.0f, 5.2f, 3.0f);
                    g.FillEllipse(blush, rightEyeX - 0.4f, eyeY + 3.0f, 5.2f, 3.0f);
                }
            }
            else
            {
                float openFactor = Math.Max(0.08f, 1f - state.BlinkAmount);
                float gx = state.LookX * flip * 1.5f;
                float gy = state.LookY * 1.1f;

                DrawSingleEye(g, leftEyeX, eyeY, openFactor, gx, gy, isWidePlayful, settings);
                DrawSingleEye(g, rightEyeX, eyeY, openFactor, gx, gy, isWidePlayful, settings);
            }

            Color noseColor = (settings.Pattern == CoatPattern.Siamese)
                ? Darken(settings.SecondaryColor, 0.7f)
                : Color.FromArgb(242, 148, 162);
            if (IsDarkCoat(settings.FurColor) && settings.Pattern == CoatPattern.Solid)
            {
                noseColor = Color.FromArgb(236, 156, 168);
            }

            PointF[] noseTri = new PointF[]
            {
                new PointF(fx - 2.0f, fy + 2.4f),
                new PointF(fx + 2.0f, fy + 2.4f),
                new PointF(fx, fy + 4.5f)
            };
            using (SolidBrush nb = new SolidBrush(noseColor))
            {
                g.FillPolygon(nb, noseTri);
            }

            if (dizzyEyes)
            {
                // Cute dizzy wavy mouth with tiny pink tongue blep!
                using (SolidBrush blep = new SolidBrush(Color.FromArgb(240, 244, 126, 146)))
                {
                    g.FillEllipse(blep, fx - 1.4f, fy + 5.0f, 3.4f, 4.0f);
                }
                using (Pen mp = new Pen(lineColor, 1.35f))
                {
                    mp.StartCap = LineCap.Round;
                    mp.EndCap = LineCap.Round;
                    g.DrawArc(mp, fx - 3.4f, fy + 3.6f, 3.4f, 2.8f, 10, 155);
                    g.DrawArc(mp, fx, fy + 3.6f, 3.4f, 2.8f, 15, 155);
                }
            }
            else if (state.MeowMouthAmount > 0.12f)
            {
                float mh = 2.4f + state.MeowMouthAmount * 4.2f;
                float mw = 3.4f + state.MeowMouthAmount * 2.2f;
                using (SolidBrush mouthDark = new SolidBrush(Color.FromArgb(230, 150, 56, 72)))
                using (SolidBrush tongue = new SolidBrush(Color.FromArgb(240, 244, 134, 152)))
                {
                    g.FillEllipse(mouthDark, fx - mw * 0.5f, fy + 4.2f, mw, mh);
                    g.FillEllipse(tongue, fx - mw * 0.34f, fy + 4.4f + mh * 0.42f, mw * 0.68f, mh * 0.48f);
                }
            }
            else if (!isSleepClosed)
            {
                using (Pen mp = new Pen(Color.FromArgb(190, lineColor), 1.35f))
                {
                    mp.StartCap = LineCap.Round;
                    mp.EndCap = LineCap.Round;
                    g.DrawArc(mp, fx - 3.6f, fy + 3.4f, 3.6f, 3.0f, 10, 155);
                    g.DrawArc(mp, fx, fy + 3.4f, 3.6f, 3.0f, 15, 155);
                }
            }

            Color whiskerColor = IsDarkCoat(settings.FurColor)
                ? Color.FromArgb(145, 240, 240, 240)
                : Color.FromArgb(135, 65, 58, 60);
            using (Pen wp = new Pen(whiskerColor, 1.05f))
            {
                wp.StartCap = LineCap.Round;
                wp.EndCap = LineCap.Round;
                g.DrawLine(wp, fx + 8.5f, fy + 2.2f, fx + 17.5f, fy + 0.6f);
                g.DrawLine(wp, fx + 8.5f, fy + 4.2f, fx + 17.2f, fy + 4.8f);
                g.DrawLine(wp, fx - 8.5f, fy + 2.2f, fx - 16.5f, fy + 0.8f);
                g.DrawLine(wp, fx - 8.5f, fy + 4.2f, fx - 16.0f, fy + 5.0f);
            }

            g.Restore(st);
        }

        private static void DrawDizzySwirlEye(Graphics g, float ex, float ey, float spinRad, AppSettings settings)
        {
            using (SolidBrush bg = new SolidBrush(settings.EyeColor))
            {
                g.FillEllipse(bg, ex - 3.8f, ey - 3.8f, 7.6f, 7.6f);
            }
            PointF[] pts = new PointF[14];
            for (int i = 0; i < pts.Length; i++)
            {
                float u = i / (float)(pts.Length - 1);
                float r = u * 3.1f;
                float a = spinRad + u * 9.5f;
                pts[i] = new PointF(ex + (float)Math.Cos(a) * r, ey + (float)Math.Sin(a) * r);
            }
            using (Pen sp = new Pen(Color.FromArgb(245, 18, 18, 22), 1.3f))
            {
                sp.StartCap = LineCap.Round;
                sp.EndCap = LineCap.Round;
                g.DrawCurve(sp, pts);
            }
        }

        private static void DrawSingleEye(
            Graphics g, float ex, float ey, float openFactor,
            float gazeX, float gazeY, bool widePupil, AppSettings settings)
        {
            float rx = 3.8f;
            float ry = 4.1f * openFactor;

            if (openFactor < 0.22f)
            {
                Color lidCol = IsDarkCoat(settings.FurColor)
                    ? Color.FromArgb(220, 230, 220, 200)
                    : Color.FromArgb(220, 42, 36, 40);
                using (Pen p = new Pen(lidCol, 1.8f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawLine(p, ex - 3.3f, ey, ex + 3.3f, ey);
                }
                return;
            }

            using (SolidBrush irisBrush = new SolidBrush(settings.EyeColor))
            {
                g.FillEllipse(irisBrush, ex - rx, ey - ry, rx * 2f, ry * 2f);
            }
            using (Pen irisRim = new Pen(Color.FromArgb(75, Darken(settings.EyeColor, 0.45f)), 0.9f))
            {
                g.DrawEllipse(irisRim, ex - rx, ey - ry, rx * 2f, ry * 2f);
            }

            float prx = widePupil ? 2.55f : 1.95f;
            float pry = Math.Min(ry * 0.88f, widePupil ? 2.95f : 2.85f);
            float px = ex + gazeX * 0.72f;
            float py = ey + gazeY * 0.55f * openFactor;

            using (SolidBrush pupilBrush = new SolidBrush(Color.FromArgb(250, 14, 14, 18)))
            {
                g.FillEllipse(pupilBrush, px - prx, py - pry, prx * 2f, pry * 2f);
            }
            using (SolidBrush glint = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
            {
                g.FillEllipse(glint, px - prx * 0.65f, py - pry * 0.65f, 2.0f, 2.0f * openFactor);
                g.FillEllipse(glint, px + prx * 0.25f, py + pry * 0.15f, 1.0f, 1.0f * openFactor);
            }
        }

        private static void DrawBodyMarkings(Graphics g, GraphicsPath bodyPath, AppSettings settings, bool horizontal)
        {
            if (settings.Pattern == CoatPattern.Solid) return;

            GraphicsState st = g.Save();
            g.SetClip(bodyPath, CombineMode.Intersect);

            if (settings.Pattern == CoatPattern.Tuxedo)
            {
                using (SolidBrush sb = new SolidBrush(settings.SecondaryColor))
                {
                    if (horizontal) g.FillEllipse(sb, -6f, 2f, 26f, 13f);
                    else g.FillEllipse(sb, 1f, -4f, 16f, 22f);
                }
            }
            else if (settings.Pattern == CoatPattern.Tabby)
            {
                using (Pen stripePen = new Pen(Color.FromArgb(175, settings.SecondaryColor), 3.1f))
                {
                    stripePen.StartCap = LineCap.Round;
                    stripePen.EndCap = LineCap.Round;
                    if (horizontal)
                    {
                        g.DrawArc(stripePen, -14f, -10f, 9f, 16f, 20, 140);
                        g.DrawArc(stripePen, -6f, -10f, 9f, 16f, 20, 140);
                        g.DrawArc(stripePen, 2f, -10f, 9f, 16f, 20, 140);
                    }
                    else
                    {
                        g.DrawArc(stripePen, -20f, 0f, 18f, 8f, -50, 110);
                        g.DrawArc(stripePen, -20f, 6f, 18f, 8f, -50, 110);
                        g.DrawArc(stripePen, -18f, 12f, 16f, 8f, -50, 110);
                    }
                }
                using (SolidBrush belly = new SolidBrush(Color.FromArgb(145, settings.AccentPatchColor)))
                {
                    if (horizontal) g.FillEllipse(belly, -6f, 4f, 24f, 11f);
                    else g.FillEllipse(belly, 3f, 0f, 14f, 18f);
                }
            }
            else if (settings.Pattern == CoatPattern.Calico)
            {
                using (SolidBrush ginger = new SolidBrush(settings.SecondaryColor))
                using (SolidBrush dark = new SolidBrush(settings.AccentPatchColor))
                {
                    g.FillEllipse(ginger, -20f, -6f, 22f, 18f);
                    g.FillEllipse(dark, -14f, 6f, 16f, 15f);
                    g.FillEllipse(ginger, 2f, -6f, 14f, 12f);
                }
            }
            else if (settings.Pattern == CoatPattern.Siamese)
            {
                using (SolidBrush toast = new SolidBrush(Color.FromArgb(55, settings.SecondaryColor)))
                {
                    g.FillEllipse(toast, -22f, -10f, 26f, 22f);
                }
            }

            g.Restore(st);
        }

        private static void DrawHeadMarkings(Graphics g, GraphicsPath headPath, float hx, float hy, float tiltDeg, AppSettings settings)
        {
            if (settings.Pattern == CoatPattern.Solid) return;

            GraphicsState st = g.Save();
            g.SetClip(headPath, CombineMode.Intersect);
            g.TranslateTransform(hx, hy);
            g.RotateTransform(tiltDeg);

            if (settings.Pattern == CoatPattern.Tuxedo)
            {
                using (SolidBrush sb = new SolidBrush(settings.SecondaryColor))
                {
                    g.FillEllipse(sb, -5.5f, 1.5f, 15f, 11.5f);
                }
            }
            else if (settings.Pattern == CoatPattern.Tabby)
            {
                using (Pen tp = new Pen(Color.FromArgb(185, settings.SecondaryColor), 2.1f))
                {
                    tp.StartCap = LineCap.Round;
                    tp.EndCap = LineCap.Round;
                    g.DrawLine(tp, 2f, -11.5f, 2f, -6.5f);
                    g.DrawLine(tp, -2.5f, -11f, -1.0f, -6.8f);
                    g.DrawLine(tp, 6.5f, -11f, 5.0f, -6.8f);
                }
            }
            else if (settings.Pattern == CoatPattern.Calico)
            {
                using (SolidBrush ginger = new SolidBrush(settings.SecondaryColor))
                using (SolidBrush dark = new SolidBrush(settings.AccentPatchColor))
                {
                    g.FillEllipse(ginger, 1f, -14f, 15f, 13f);
                    g.FillEllipse(dark, -15f, -13f, 13f, 12f);
                }
            }
            else if (settings.Pattern == CoatPattern.Siamese)
            {
                using (SolidBrush mask = new SolidBrush(Color.FromArgb(215, settings.SecondaryColor)))
                {
                    g.FillEllipse(mask, -8.5f, -5.5f, 20.5f, 15f);
                }
            }

            g.Restore(st);
        }

        private static void DrawSoftBodyShading(Graphics g, GraphicsPath bodyPath, Color fur)
        {
            GraphicsState st = g.Save();
            g.SetClip(bodyPath, CombineMode.Intersect);
            Color shade = IsDarkCoat(fur)
                ? Color.FromArgb(28, 255, 255, 255)
                : Color.FromArgb(26, 40, 20, 10);
            using (SolidBrush sb = new SolidBrush(shade))
            {
                if (IsDarkCoat(fur)) g.FillEllipse(sb, -14f, -10f, 26f, 14f);
                else g.FillEllipse(sb, -20f, 10f, 40f, 14f);
            }
            g.Restore(st);
        }

        private static void DrawCollar(Graphics g, float x, float y, float halfW, Color collarColor)
        {
            using (Pen cp = new Pen(collarColor, 3.0f))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                g.DrawArc(cp, x - halfW, y - 6f, halfW * 2f, 10f, 18, 144);
            }
            using (SolidBrush bell = new SolidBrush(Color.FromArgb(250, 246, 200, 68)))
            using (Pen bellRim = new Pen(Color.FromArgb(220, 172, 124, 24), 0.9f))
            {
                g.FillEllipse(bell, x + 2.2f, y + 2.5f, 5.2f, 5.2f);
                g.DrawEllipse(bellRim, x + 2.2f, y + 2.5f, 5.2f, 5.2f);
            }
        }

        private static PointF[] BuildSitTailPoints(CatState state, float swatEnergy)
        {
            float sway = (float)Math.Sin(state.TailSwayPhase) * (4.2f + swatEnergy * 5.0f);
            float sway2 = (float)Math.Cos(state.TailSwayPhase * 0.85f) * 3.0f;
            float lag = state.TailVelLag * 9f;

            return new PointF[]
            {
                new PointF(-15f, 13f),
                new PointF(-26f + lag, 11f + sway2 * 0.5f),
                new PointF(-31f + sway * 0.6f + lag, -2f),
                new PointF(-24f + sway + lag, -14f + sway2)
            };
        }

        private static PointF[] BuildWalkTailPoints(CatState state, bool isRunning)
        {
            float sway = (float)Math.Sin(state.TailSwayPhase) * (isRunning ? 5.5f : 3.8f);
            if (isRunning)
            {
                return new PointF[]
                {
                    new PointF(-16f, 0f),
                    new PointF(-26f, -3f + sway * 0.4f),
                    new PointF(-35f, -6f + sway * 0.8f),
                    new PointF(-41f, -12f + sway)
                };
            }
            return new PointF[]
            {
                new PointF(-14f, 0f),
                new PointF(-23f, -6f),
                new PointF(-26f + sway * 0.5f, -16f),
                new PointF(-20f + sway, -22f)
            };
        }

        private static void DrawTailStroke(Graphics g, PointF[] pts, float width, Color color)
        {
            using (Pen p = new Pen(color, width))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                g.DrawCurve(p, pts, 0.55f);
            }
        }

        private static void DrawTail(Graphics g, PointF[] pts, float width, Color color, AppSettings settings)
        {
            DrawTailStroke(g, pts, width, color);
            if (settings.Pattern == CoatPattern.Tuxedo && pts.Length >= 4)
            {
                using (SolidBrush tip = new SolidBrush(settings.SecondaryColor))
                {
                    PointF end = pts[pts.Length - 1];
                    g.FillEllipse(tip, end.X - width * 0.52f, end.Y - width * 0.52f, width * 1.04f, width * 1.04f);
                }
            }
            else if (settings.Pattern == CoatPattern.Tabby && pts.Length >= 4)
            {
                using (Pen ring = new Pen(Color.FromArgb(165, settings.SecondaryColor), 2.3f))
                {
                    ring.StartCap = LineCap.Round;
                    ring.EndCap = LineCap.Round;
                    g.DrawLine(ring, pts[1].X - 1.5f, pts[1].Y - 1.5f, pts[1].X + 1.5f, pts[1].Y + 1.5f);
                    g.DrawLine(ring, pts[2].X - 1.5f, pts[2].Y - 1.5f, pts[2].X + 1.5f, pts[2].Y + 1.5f);
                }
            }
        }

        private static Color GetPawColor(AppSettings settings)
        {
            if (settings.Pattern == CoatPattern.Tuxedo || settings.Pattern == CoatPattern.Siamese)
            {
                return settings.SecondaryColor;
            }
            return settings.FurColor;
        }

        private static void DrawPawOutline(Graphics g, float x, float y, float rx, float ry, Color rimColor, float width)
        {
            using (Pen p = new Pen(rimColor, width))
            {
                g.DrawEllipse(p, x - rx, y - ry, rx * 2f, ry * 2f);
            }
        }

        private static void DrawCutePaw(Graphics g, float x, float y, float rx, float ry, AppSettings settings, bool isFar)
        {
            Color col = GetPawColor(settings);
            if (isFar) col = Darken(col, 0.86f);
            using (SolidBrush b = new SolidBrush(col))
            {
                g.FillEllipse(b, x - rx, y - ry, rx * 2f, ry * 2f);
            }
            if (!IsDarkCoat(col))
            {
                using (Pen outline = new Pen(Color.FromArgb(145, 42, 40, 46), 1.1f))
                {
                    g.DrawEllipse(outline, x - rx, y - ry, rx * 2f, ry * 2f);
                }
            }
            Color toeLine = IsDarkCoat(col)
                ? Color.FromArgb(80, 255, 255, 255)
                : Color.FromArgb(95, 40, 32, 32);
            using (Pen tp = new Pen(toeLine, 0.9f))
            {
                g.DrawLine(tp, x + rx * 0.25f, y + ry * 0.2f, x + rx * 0.25f, y + ry * 0.88f);
                g.DrawLine(tp, x + rx * 0.62f, y + ry * 0.1f, x + rx * 0.62f, y + ry * 0.78f);
            }
        }

        private static void DrawRollAirLeg(Graphics g, PointF hip, PointF paw, AppSettings settings, bool isFar)
        {
            Color armCol = isFar ? Darken(settings.FurColor, 0.86f) : settings.FurColor;
            using (Pen lp = new Pen(armCol, 5.2f))
            {
                lp.StartCap = LineCap.Round;
                lp.EndCap = LineCap.Round;
                g.DrawLine(lp, hip, paw);
            }
            Color col = GetPawColor(settings);
            if (isFar) col = Darken(col, 0.88f);
            using (SolidBrush b = new SolidBrush(col))
            {
                g.FillEllipse(b, paw.X - 4.4f, paw.Y - 3.6f, 8.8f, 7.2f);
            }
            if (!IsDarkCoat(col))
            {
                using (Pen outline = new Pen(Color.FromArgb(140, 42, 40, 46), 1.0f))
                {
                    g.DrawEllipse(outline, paw.X - 4.4f, paw.Y - 3.6f, 8.8f, 7.2f);
                }
            }
            using (SolidBrush bean = new SolidBrush(Color.FromArgb(225, settings.InnerEarColor)))
            {
                g.FillEllipse(bean, paw.X - 1.6f, paw.Y - 1.2f, 3.2f, 2.4f);
            }
        }

        private static void DrawGroomingPaw(Graphics g, PointF start, PointF end, AppSettings settings)
        {
            Color sepCol = IsDarkCoat(settings.FurColor)
                ? Color.FromArgb(170, 240, 238, 234)
                : Color.FromArgb(145, 42, 38, 44);
            using (Pen sep = new Pen(sepCol, 8.0f))
            {
                sep.StartCap = LineCap.Round;
                sep.EndCap = LineCap.Round;
                g.DrawLine(sep, start, end);
            }
            DrawExtendedSwatPaw(g, start, end, settings, false);
        }

        private static void DrawExtendedPawStroke(Graphics g, PointF start, PointF end, float width, Color color)
        {
            using (Pen p = new Pen(color, width))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, start, end);
            }
        }

        private static void DrawExtendedSwatPaw(Graphics g, PointF start, PointF end, AppSettings settings, bool isFar)
        {
            Color armColor = isFar ? Darken(settings.FurColor, 0.86f) : settings.FurColor;
            Color pawTipColor = isFar ? Darken(GetPawColor(settings), 0.86f) : GetPawColor(settings);

            using (Pen armPen = new Pen(armColor, 6.2f))
            {
                armPen.StartCap = LineCap.Round;
                armPen.EndCap = LineCap.Round;
                g.DrawLine(armPen, start, end);
            }

            using (SolidBrush tip = new SolidBrush(pawTipColor))
            {
                g.FillEllipse(tip, end.X - 4.8f, end.Y - 4.2f, 9.6f, 8.4f);
            }
            using (SolidBrush pad = new SolidBrush(Color.FromArgb(205, settings.InnerEarColor)))
            {
                g.FillEllipse(pad, end.X - 1.8f, end.Y - 1.4f, 3.6f, 2.8f);
            }
        }

        private static PointF ComputeLegFoot(float baseX, float baseY, float phase, float strideX, float liftY)
        {
            float sx = (float)Math.Sin(phase) * strideX;
            float cy = Math.Max(0f, (float)Math.Cos(phase)) * liftY;
            return new PointF(baseX + sx, baseY - cy);
        }

        private static void DrawLegStroke(Graphics g, PointF hip, PointF foot, float width, Color color)
        {
            using (Pen p = new Pen(color, width))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, hip, foot);
            }
        }

        private static void DrawWalkingLeg(Graphics g, PointF hip, PointF foot, AppSettings settings, bool isFar)
        {
            Color legCol = isFar ? Darken(settings.FurColor, 0.84f) : settings.FurColor;
            Color pawCol = isFar ? Darken(GetPawColor(settings), 0.84f) : GetPawColor(settings);

            using (Pen lp = new Pen(legCol, 5.6f))
            {
                lp.StartCap = LineCap.Round;
                lp.EndCap = LineCap.Round;
                g.DrawLine(lp, hip, foot);
            }
            using (SolidBrush pb = new SolidBrush(pawCol))
            {
                g.FillEllipse(pb, foot.X - 3.8f, foot.Y - 3.0f, 8.0f, 6.0f);
            }
            if (!IsDarkCoat(pawCol))
            {
                using (Pen outline = new Pen(Color.FromArgb(145, 42, 40, 46), 1.0f))
                {
                    g.DrawEllipse(outline, foot.X - 3.8f, foot.Y - 3.0f, 8.0f, 6.0f);
                }
            }
        }

        private static void DrawParticles(Graphics g, CatState state, AppSettings settings)
        {
            for (int i = 0; i < state.Particles.Count; i++)
            {
                CatParticle p = state.Particles[i];
                float life = 1f - (p.Age / p.MaxAge);
                float fadeIn = Math.Min(1f, p.Age / 0.14f);
                int alpha = (int)(Math.Max(0f, Math.Min(1f, life * fadeIn)) * 235f);
                if (alpha <= 5) continue;

                if (p.Kind == ParticleKind.SleepZ)
                {
                    using (Font f = new Font("Segoe UI", 8.5f * p.Scale, FontStyle.Bold, GraphicsUnit.Point))
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                    using (SolidBrush fg = new SolidBrush(Color.FromArgb(alpha, 96, 120, 178)))
                    {
                        g.DrawString("z", f, bg, p.X - 1f, p.Y - 1f);
                        g.DrawString("z", f, bg, p.X + 1f, p.Y + 1f);
                        g.DrawString("z", f, fg, p.X, p.Y);
                    }
                }
                else if (p.Kind == ParticleKind.Heart)
                {
                    DrawHeartShape(g, p.X, p.Y, 5.2f * p.Scale, alpha);
                }
                else if (p.Kind == ParticleKind.MusicNote)
                {
                    using (Font f = new Font("Segoe UI Symbol", 11.5f * p.Scale, FontStyle.Bold, GraphicsUnit.Point))
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                    using (SolidBrush fg = new SolidBrush(Color.FromArgb(alpha, settings.EyeColor.R, settings.EyeColor.G, settings.EyeColor.B)))
                    {
                        g.DrawString("\u266A", f, bg, p.X - 1f, p.Y - 1f);
                        g.DrawString("\u266A", f, bg, p.X + 1f, p.Y + 1f);
                        g.DrawString("\u266A", f, fg, p.X, p.Y);
                    }
                }
                else if (p.Kind == ParticleKind.MuteDots)
                {
                    // Three clean floating muted dots (...), softly pulsing in wave order
                    using (SolidBrush halo = new SolidBrush(Color.FromArgb((int)(alpha * 0.85f), 255, 255, 255)))
                    using (SolidBrush dot = new SolidBrush(Color.FromArgb(alpha, 128, 130, 142)))
                    {
                        for (int d = 0; d < 3; d++)
                        {
                            float dx = p.X + (d - 1) * 7.2f;
                            float bounce = (float)Math.Sin(p.Age * 9.0f - d * 1.1f) * 1.4f;
                            float dy = p.Y + bounce;
                            g.FillEllipse(halo, dx - 3.3f, dy - 3.3f, 6.6f, 6.6f);
                            g.FillEllipse(dot, dx - 2.2f, dy - 2.2f, 4.4f, 4.4f);
                        }
                    }
                }
                else if (p.Kind == ParticleKind.SwatSpark)
                {
                    float len = 7.2f * life;
                    float dx = (float)Math.Cos(p.Angle) * len;
                    float dy = (float)Math.Sin(p.Angle) * len;
                    using (Pen halo = new Pen(Color.FromArgb(alpha, 30, 30, 36), 4.0f))
                    using (Pen sp = new Pen(Color.FromArgb(alpha, settings.EyeColor), 2.2f))
                    {
                        halo.StartCap = LineCap.Round;
                        halo.EndCap = LineCap.Round;
                        sp.StartCap = LineCap.Round;
                        sp.EndCap = LineCap.Round;
                        g.DrawLine(halo, p.X - dx * 0.5f, p.Y - dy * 0.5f, p.X + dx, p.Y + dy);
                        g.DrawLine(sp, p.X - dx * 0.5f, p.Y - dy * 0.5f, p.X + dx, p.Y + dy);
                    }
                }
                else if (p.Kind == ParticleKind.DustPuff)
                {
                    float r = (3.6f + (1f - life) * 3.0f) * p.Scale;
                    int puffAlpha = (int)(life * 168f);
                    using (Pen rim = new Pen(Color.FromArgb((int)(puffAlpha * 0.36f), 115, 112, 120), 1.1f))
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(puffAlpha, 244, 242, 238)))
                    {
                        g.FillEllipse(fill, p.X - r, p.Y - r, r * 2f, r * 2f);
                        g.DrawEllipse(rim, p.X - r, p.Y - r, r * 2f, r * 2f);
                    }
                }
            }
        }

        private static void DrawHeartShape(Graphics g, float x, float y, float s, int alpha)
        {
            using (GraphicsPath hp = new GraphicsPath())
            {
                hp.AddBezier(
                    new PointF(x, y + s * 0.7f),
                    new PointF(x - s * 1.3f, y - s * 0.1f),
                    new PointF(x - s * 0.7f, y - s * 1.2f),
                    new PointF(x, y - s * 0.45f));
                hp.AddBezier(
                    new PointF(x, y - s * 0.45f),
                    new PointF(x + s * 0.7f, y - s * 1.2f),
                    new PointF(x + s * 1.3f, y - s * 0.1f),
                    new PointF(x, y + s * 0.7f));
                using (Pen outline = new Pen(Color.FromArgb(alpha, 255, 255, 255), 2.0f))
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha, 240, 96, 128)))
                {
                    g.DrawPath(outline, hp);
                    g.FillPath(fill, hp);
                }
            }
        }

        public static Icon CreateTrayIcon(AppSettings settings, bool paused)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    Color fur = paused ? Color.FromArgb(145, 145, 152) : settings.FurColor;
                    Color eye = paused ? Color.FromArgb(220, 220, 224) : settings.EyeColor;
                    Color rim = GetAdaptiveRimColor(fur);

                    GraphicsPath head = CreateHeadPath(16f, 18.5f, 0f);
                    GraphicsPath earL = CreateEarPath(16f, 18.5f, 0f, -1f, 0f, 0f, false);
                    GraphicsPath earR = CreateEarPath(16f, 18.5f, 0f, 1f, 0f, 0f, false);

                    Matrix m = new Matrix();
                    m.Scale(0.76f, 0.76f);
                    m.Translate(5.0f, 6.2f);
                    head.Transform(m);
                    earL.Transform(m);
                    earR.Transform(m);
                    m.Dispose();

                    using (Pen rp = new Pen(rim, 3.0f))
                    {
                        rp.LineJoin = LineJoin.Round;
                        g.DrawPath(rp, earL);
                        g.DrawPath(rp, earR);
                        g.DrawPath(rp, head);
                    }
                    using (SolidBrush fb = new SolidBrush(fur))
                    {
                        g.FillPath(fb, earL);
                        g.FillPath(fb, earR);
                        g.FillPath(fb, head);
                    }
                    using (SolidBrush eb = new SolidBrush(eye))
                    {
                        g.FillEllipse(eb, 10.0f, 16.5f, 4.4f, 4.4f);
                        g.FillEllipse(eb, 17.6f, 16.5f, 4.4f, 4.4f);
                    }
                    using (SolidBrush pb = new SolidBrush(Color.FromArgb(245, 18, 18, 22)))
                    {
                        g.FillEllipse(pb, 11.4f, 17.5f, 1.8f, 2.6f);
                        g.FillEllipse(pb, 19.0f, 17.5f, 1.8f, 2.6f);
                    }

                    head.Dispose();
                    earL.Dispose();
                    earR.Dispose();
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tmp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }
}
