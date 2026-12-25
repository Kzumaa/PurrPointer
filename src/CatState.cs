using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PurrPointer
{
    public enum CatAction
    {
        IdleSit,
        Walk,
        Run,
        Dash,
        DashSkid,
        Swat,
        PounceHop,
        DragHold,
        ScrollSpin,
        LoadChase,
        Groom,
        GentlePurr,
        DizzyFlop,
        Drowsy,
        Nap
    }

    public enum ParticleKind
    {
        SleepZ,
        Heart,
        MusicNote,
        MuteDots,
        SwatSpark,
        DustPuff
    }

    public struct CatParticle
    {
        public ParticleKind Kind;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Age;
        public float MaxAge;
        public float Scale;
        public float Angle;
    }

    /// <summary>
    /// Full expressive feline physics, side-offset positioning (so the cursor dot never covers the cat's eyes),
    /// high-speed Dash zoomie + skid-stop, dual shake detector, scroll spin, busy chase, and autonomous idle AI.
    /// </summary>
    public sealed class CatState
    {
        public float CatX;
        public float CatY;
        public float VelX;
        public float VelY;

        public float CursorX;
        public float CursorY;
        public float PrevCursorX;
        public float PrevCursorY;
        public float SmoothedCursorSpeed;

        // Smooth visual orientation (-1 = facing left, +1 = facing right) + travel tilt
        public float Facing = -1f;
        public float TargetFacing = -1f;
        public float MoveTiltDeg;
        public float DashAngleDeg;
        public float DashPhase;
        public float DashSkidTimer;
        private float _dashDustTimer;
        private float _dashCooldown;
        private float _trailSideSign = -1f; // -1 = left of cursor (after moving right), +1 = right of cursor (after moving left)
        private float _horizMoveAccum;

        public CatAction Action = CatAction.IdleSit;
        public float ActionTimer;
        public float IdleDuration;
        public float TotalTime;

        // Animation phases
        public float WalkPhase;
        public float BreathPhase;
        public float GroomPhase;
        public float PurrWigglePhase;
        public float LaserCatchPhase;
        public float LaserChaseSpeed;
        public float LaserTapTimer;
        private bool _wasChasingLaser;
        public float PounceProgress;
        public float ScrollSpinAngle;
        public float ScrollSpinTimer;
        public float LoadSpinPhase;
        public float DizzyPhase;
        public float WakeHopTimer;

        // Swat / Click tracking (Left click -> paw 0, Right click -> paw 1)
        public float SwatProgress;
        public float SwatDuration = 0.21f;
        public float SwatTargetLocalX;
        public float SwatTargetLocalY;
        public int SwatPawIndex;
        public bool LeftButtonDown;
        private bool _dragSoundPlayed;

        // Expressive facial animations & comic speech bubble
        public float BlinkAmount;
        public float NextBlinkIn = 2.6f;
        public float BlinkPhase;
        public bool IsBlinking;

        public float EarTwitchLeft;
        public float EarTwitchRight;
        public float NextEarTwitchIn = 3.0f;

        public float HeadTiltDeg;
        public float TargetHeadTiltDeg;
        public float MeowMouthAmount;
        public float MeowBubbleTimer;
        public float MeowBubbleScale = 1.0f;
        public string MeowBubbleText = "meow!";
        public float Excitement;
        public float LookX;
        public float LookY;

        public float TailSwayPhase;
        public float TailVelLag;

        // Dual shake detector: gentle shake -> Purr, vigorous shake -> Dizzy Flop!
        private int _shakeReversals;
        private float _lastShakeDxSign;
        private float _shakeWindowTimer;
        private float _shakePeakSpeed;
        private float _shakeCooldown;
        private float _purrSoundTimer;
        private float _sleepZTimer;
        private float _sleepPurrTimer;
        private float _nextIdleTrickIn = 4.2f;

        public readonly List<CatParticle> Particles = new List<CatParticle>();
        private readonly Random _rng = new Random();

        public CatSoundKind? PendingSound;

        public CatState(float startX, float startY)
        {
            CatX = startX + 38f;
            CatY = startY + 12f;
            CursorX = startX;
            CursorY = startY;
            PrevCursorX = startX;
            PrevCursorY = startY;
        }

        public void OnLeftClick(float clickX, float clickY, AppSettings settings)
        {
            TriggerSwat(clickX, clickY, 0, settings);
            LeftButtonDown = true;
            _dragSoundPlayed = false;
            PendingSound = CatSoundKind.PawLeft;
        }

        public void OnRightClick(float clickX, float clickY, AppSettings settings)
        {
            TriggerSwat(clickX, clickY, 1, settings);
            TargetHeadTiltDeg = (TargetHeadTiltDeg > 0f ? -10f : 10f);
            PendingSound = CatSoundKind.PawRight;
        }

        public void OnMiddleClick(float clickX, float clickY, AppSettings settings)
        {
            CursorX = clickX;
            CursorY = clickY;
            WakeUpIfSleeping();

            Action = CatAction.PounceHop;
            ActionTimer = 0f;
            PounceProgress = 0.001f;
            IdleDuration = 0f;
            Excitement = 1.0f;
            EarTwitchLeft = 1f;
            EarTwitchRight = 1f;
            PendingSound = CatSoundKind.PounceHop;

            if (settings.ShowParticles)
            {
                SpawnSwatSparks(0f, -18f);
            }
        }

        public void OnMouseWheel(int wheelDelta, AppSettings settings)
        {
            WakeUpIfSleeping();
            IdleDuration = 0f;
            Action = CatAction.ScrollSpin;
            ActionTimer = 0f;
            ScrollSpinTimer = 0.36f;
            float dir = (wheelDelta >= 0 ? -1f : 1f) * (Facing >= 0f ? 1f : -1f);
            ScrollSpinAngle += dir * 75f;
            PendingSound = CatSoundKind.ScrollTick;
        }

        private void TriggerSwat(float clickX, float clickY, int pawIndex, AppSettings settings)
        {
            CursorX = clickX;
            CursorY = clickY;
            WakeUpIfSleeping();

            float scale = Math.Max(0.5f, settings.SizeScale);
            float dx = (clickX - CatX) / scale;
            float dy = (clickY - CatY) / scale;

            if (Math.Abs(dx) > 3f)
            {
                TargetFacing = dx >= 0f ? 1f : -1f;
            }

            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            float maxReach = 44f;
            if (dist > maxReach && dist > 0.001f)
            {
                dx = dx * (maxReach / dist);
                dy = dy * (maxReach / dist);
            }
            else if (dist < 16f)
            {
                dx = TargetFacing * 28f;
                dy = -4f;
            }

            SwatTargetLocalX = dx;
            SwatTargetLocalY = dy;
            SwatPawIndex = pawIndex;
            SwatProgress = 0.001f;
            SwatDuration = 0.21f;
            Action = CatAction.Swat;
            ActionTimer = 0f;
            IdleDuration = 0f;
            Excitement = Math.Min(1f, Excitement + 0.5f);

            if (settings.ShowParticles)
            {
                SpawnSwatSparks(dx, dy);
            }
        }

        public void OnLeftRelease()
        {
            LeftButtonDown = false;
            _dragSoundPlayed = false;
            if (Action == CatAction.DragHold)
            {
                Action = CatAction.IdleSit;
                ActionTimer = 0f;
            }
        }

        public void TriggerMeow(AppSettings settings, float bubbleScale)
        {
            TriggerVolumeReaction(settings, 0.55f, false);
        }

        /// <summary>
        /// Range-based volume meow reaction using real embedded meow WAV clips:
        /// Muted (0%) -> silent with floating 3 dots (...),
        /// Low (1-35%) -> tiny soft mew + small note,
        /// Medium (36-75%) -> warm normal meow + note,
        /// High (76-100%) -> loud bright meow + twin notes.
        /// </summary>
        public void TriggerVolumeReaction(AppSettings settings, float volumeLevel0To1, bool isMuted)
        {
            WakeUpIfSleeping();
            IdleDuration = 0f;

            if (isMuted || volumeLevel0To1 <= 0.005f)
            {
                MeowMouthAmount = 0.20f;
                TargetHeadTiltDeg = -8f;
                PendingSound = null;

                if (settings.ShowParticles)
                {
                    CatParticle dots = new CatParticle();
                    dots.Kind = ParticleKind.MuteDots;
                    dots.X = Facing * 10f;
                    dots.Y = -32f;
                    dots.Vx = 0f;
                    dots.Vy = -11f;
                    dots.Age = 0f;
                    dots.MaxAge = 1.15f;
                    dots.Scale = 1.0f;
                    Particles.Add(dots);
                }
                return;
            }

            int noteCount = 1;
            float noteScale = 1.0f;
            if (volumeLevel0To1 <= 0.35f)
            {
                MeowMouthAmount = 0.55f;
                TargetHeadTiltDeg = (_rng.Next(2) == 0 ? -6f : 6f);
                EarTwitchLeft = 0.5f;
                noteScale = 0.80f;
                PendingSound = CatSoundKind.MeowLow;
            }
            else if (volumeLevel0To1 <= 0.75f)
            {
                MeowMouthAmount = 0.85f;
                TargetHeadTiltDeg = (_rng.Next(2) == 0 ? -9f : 9f);
                EarTwitchLeft = 0.85f;
                EarTwitchRight = 0.85f;
                noteScale = 1.02f;
                PendingSound = CatSoundKind.MeowMid;
            }
            else
            {
                MeowMouthAmount = 1.0f;
                TargetHeadTiltDeg = (_rng.Next(2) == 0 ? -12f : 12f);
                EarTwitchLeft = 1.0f;
                EarTwitchRight = 1.0f;
                noteCount = 2;
                noteScale = 1.15f;
                PendingSound = CatSoundKind.MeowHigh;
            }

            if (settings.ShowParticles)
            {
                for (int i = 0; i < noteCount; i++)
                {
                    CatParticle p = new CatParticle();
                    p.Kind = ParticleKind.MusicNote;
                    p.X = Facing * (14f + i * 10f);
                    p.Y = -28f - i * 6f;
                    p.Vx = Facing * (10f + i * 5f);
                    p.Vy = -24f - i * 4f;
                    p.Age = 0f;
                    p.MaxAge = 1.05f + i * 0.12f;
                    p.Scale = noteScale;
                    Particles.Add(p);
                }
            }
        }

        public void TriggerGentlePurr(AppSettings settings)
        {
            WakeUpIfSleeping();
            Action = CatAction.GentlePurr;
            ActionTimer = 0f;
            PurrWigglePhase = 0f;
            IdleDuration = 0f;
            _purrSoundTimer = 0.85f;
            PendingSound = CatSoundKind.Purr;
            if (settings.ShowParticles)
            {
                SpawnHeart();
            }
        }

        public void TriggerDizzyFlop(AppSettings settings)
        {
            WakeUpIfSleeping();
            Action = CatAction.DizzyFlop;
            ActionTimer = 0f;
            DizzyPhase = 0f;
            IdleDuration = 0f;
            _shakeCooldown = 2.6f;
            PendingSound = CatSoundKind.DizzyFlop;
        }

        public void TriggerDashPreview(AppSettings settings)
        {
            WakeUpIfSleeping();
            Action = CatAction.Dash;
            ActionTimer = 0f;
            DashPhase = 0f;
            DashAngleDeg = 0f;
            Excitement = 1.0f;
            if (settings.ShowParticles)
            {
                SpawnDustBurst(-Facing * 18f, 12f, 2);
            }
        }

        public void TriggerLoadChase()
        {
            WakeUpIfSleeping();
            Action = CatAction.LoadChase;
            ActionTimer = 0f;
            LoadSpinPhase = 0f;
        }

        public void TriggerNap()
        {
            Action = CatAction.Nap;
            ActionTimer = 0f;
            VelX = 0f;
            VelY = 0f;
            IdleDuration = 20f;
            _sleepZTimer = 0.4f;
            _sleepPurrTimer = 0.9f;
        }

        private void WakeUpIfSleeping()
        {
            if (Action == CatAction.Nap || Action == CatAction.Drowsy)
            {
                Action = CatAction.IdleSit;
                ActionTimer = 0f;
                WakeHopTimer = 0.22f;
                EarTwitchLeft = 1f;
                EarTwitchRight = 1f;
            }
        }

        /// <summary>
        /// Computes a clean resting target cleanly to the right or left of the cursor dot,
        /// guaranteeing ~16+ scaled pixels of clearance so the cursor NEVER sits over the cat's eyes.
        /// Automatically flips side near monitor edges.
        /// </summary>
        private void ComputeRestAnchor(AppSettings settings, bool checkScreenEdges, out float targetX, out float targetY, out float sideSign)
        {
            float scale = settings.SizeScale;
            if (settings.RestSide == CatRestSide.RightOfCursor)
            {
                sideSign = 1f;
            }
            else if (settings.RestSide == CatRestSide.LeftOfCursor)
            {
                sideSign = -1f;
            }
            else
            {
                // Follow Movement: trails naturally behind cursor travel direction
                // Move right -> stops cleanly on the LEFT (-1) facing right toward dot
                // Move left  -> stops cleanly on the RIGHT (+1) facing left toward dot
                sideSign = _trailSideSign;
            }

            if (checkScreenEdges)
            {
                try
                {
                    Rectangle bounds = Screen.FromPoint(new Point((int)CursorX, (int)CursorY)).Bounds;
                    float margin = 76f * scale;
                    if (sideSign > 0f && CursorX > bounds.Right - margin)
                    {
                        sideSign = -1f;
                    }
                    else if (sideSign < 0f && CursorX < bounds.Left + margin)
                    {
                        sideSign = 1f;
                    }
                }
                catch { }
            }

            // Clean horizontal clearance:
            // At scale 1.0, head center is shifted 5.5px toward cursor and half-width is 14.8px -> ~20.3px reach.
            // Placing cat center at 38px beside cursor gives a crisp ~17.5px gap between cursor dot and cat face!
            float horizGap;
            if (settings.PointerMode == PointerMode.MinimalPinpoint) horizGap = 33f * scale;
            else if (settings.PointerMode == PointerMode.DotAndCat) horizGap = 38f * scale;
            else horizGap = 44f * scale; // Extra room for the standard Windows arrow pointer

            targetX = CursorX + sideSign * horizGap;
            targetY = CursorY + 11f * scale;
        }

        public void Update(float dt, float cursorX, float cursorY, bool leftHeld, bool isSystemBusy, AppSettings settings)
        {
            Update(dt, cursorX, cursorY, leftHeld, isSystemBusy, settings, true);
        }

        public void Update(float dt, float cursorX, float cursorY, bool leftHeld, bool isSystemBusy, AppSettings settings, bool checkScreenEdges)
        {
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;

            PendingSound = null;
            TotalTime += dt;
            ActionTimer += dt;
            BreathPhase += dt * (Action == CatAction.Nap ? 1.5f : 2.7f);
            TailSwayPhase += dt * (Action == CatAction.Dash ? 16.0f : (Action == CatAction.Run ? 9.5f : (Action == CatAction.Walk ? 5.8f : 2.3f)));

            PrevCursorX = CursorX;
            PrevCursorY = CursorY;
            CursorX = cursorX;
            CursorY = cursorY;
            LeftButtonDown = leftHeld;

            float cursorDx = CursorX - PrevCursorX;
            float cursorDy = CursorY - PrevCursorY;
            float cursorMoved = (float)Math.Sqrt(cursorDx * cursorDx + cursorDy * cursorDy);
            float instantCursorSpeed = cursorMoved / Math.Max(0.006f, dt);
            SmoothedCursorSpeed += (instantCursorSpeed - SmoothedCursorSpeed) * Math.Min(1f, dt * 14f);

            // Track intentional horizontal travel direction (ignores tiny <14px click jitters)
            if (Math.Abs(cursorDx) > 0.5f)
            {
                if ((cursorDx > 0f && _horizMoveAccum < 0f) || (cursorDx < 0f && _horizMoveAccum > 0f))
                {
                    _horizMoveAccum = cursorDx;
                }
                else
                {
                    _horizMoveAccum += cursorDx;
                }

                if (_horizMoveAccum >= 14f)
                {
                    // Moving right -> cat trails & stops cleanly on the LEFT of cursor
                    _trailSideSign = -1f;
                }
                else if (_horizMoveAccum <= -14f)
                {
                    // Moving left -> cat trails & stops cleanly on the RIGHT of cursor
                    _trailSideSign = 1f;
                }
            }

            float scale = settings.SizeScale;
            float speedMul = settings.SpeedScale;

            Excitement = Math.Max(0f, Excitement - dt * 0.5f);
            MeowMouthAmount = Math.Max(0f, MeowMouthAmount - dt * 2.4f);
            MeowBubbleTimer = Math.Max(0f, MeowBubbleTimer - dt);
            WakeHopTimer = Math.Max(0f, WakeHopTimer - dt);
            EarTwitchLeft = Math.Max(0f, EarTwitchLeft - dt * 4.5f);
            EarTwitchRight = Math.Max(0f, EarTwitchRight - dt * 4.5f);
            if (_shakeCooldown > 0f) _shakeCooldown -= dt;
            if (_dashCooldown > 0f) _dashCooldown -= dt;

            TargetHeadTiltDeg *= (float)Math.Exp(-dt * 2.5f);
            HeadTiltDeg += (TargetHeadTiltDeg - HeadTiltDeg) * Math.Min(1f, dt * 10f);

            // Detect Gentle Shake (Purr!) vs Hard Vigorous Shake (Dizzy Flop!)
            UpdateShakeDetection(dt, cursorDx, cursorMoved, scale, settings);

            if (cursorMoved > 1.2f)
            {
                if (Action == CatAction.Nap || Action == CatAction.Drowsy)
                {
                    WakeUpIfSleeping();
                }
                IdleDuration = 0f;
                if (cursorMoved > 18f)
                {
                    Excitement = Math.Min(1f, Excitement + dt * 3.0f);
                }
            }
            else if (!LeftButtonDown && Action != CatAction.LoadChase && Action != CatAction.DizzyFlop)
            {
                IdleDuration += dt;
            }

            // Compute clean side-offset rest anchor
            float targetX, targetY, restSideSign;
            ComputeRestAnchor(settings, checkScreenEdges, out targetX, out targetY, out restSideSign);

            float toCursorX = CursorX - CatX;
            float toCursorY = CursorY - CatY;
            float distToCursor = (float)Math.Sqrt(toCursorX * toCursorX + toCursorY * toCursorY);

            float moveDx = targetX - CatX;
            float moveDy = targetY - CatY;
            float distToTarget = (float)Math.Sqrt(moveDx * moveDx + moveDy * moveDy);

            // Check if fast cursor motion should trigger an explosive zoomie DASH!
            bool canStartDash = (Action != CatAction.DizzyFlop && Action != CatAction.PounceHop
                              && Action != CatAction.ScrollSpin && Action != CatAction.Swat
                              && !LeftButtonDown && _dashCooldown <= 0f);
            bool fastCursorTrigger = (SmoothedCursorSpeed > 820f && distToTarget > 72f * scale)
                                  || (instantCursorSpeed > 1350f && distToTarget > 55f * scale)
                                  || (distToTarget > 205f * scale);

            if (canStartDash && Action != CatAction.Dash && fastCursorTrigger)
            {
                Action = CatAction.Dash;
                ActionTimer = 0f;
                DashPhase = 0f;
                _dashDustTimer = 0.12f;
                Excitement = 1.0f;
                if (Math.Abs(moveDx) > 4f) TargetFacing = moveDx >= 0f ? 1f : -1f;
                if (settings.ShowParticles)
                {
                    SpawnDustBurst(-TargetFacing * 18f, 14f, 2);
                }
            }

            // State machine update
            if (Action == CatAction.DizzyFlop)
            {
                DizzyPhase += dt;
                VelX *= (float)Math.Exp(-dt * 10f);
                VelY *= (float)Math.Exp(-dt * 10f);
                CatX += VelX * dt;
                CatY += VelY * dt;
                if (DizzyPhase >= 2.35f)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                    WakeHopTimer = 0.2f;
                }
            }
            else if (Action == CatAction.PounceHop)
            {
                PounceProgress += dt / 0.34f;
                MoveToward(targetX, targetY, dt, 480f * speedMul * scale, 12f);
                if (PounceProgress >= 1f)
                {
                    PounceProgress = 0f;
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                }
            }
            else if (Action == CatAction.ScrollSpin)
            {
                ScrollSpinTimer -= dt;
                ScrollSpinAngle += (Facing >= 0f ? 1f : -1f) * dt * 420f;
                MoveToward(targetX, targetY, dt, 560f * speedMul * scale, 14f);
                if (ScrollSpinTimer <= 0f)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                    ScrollSpinAngle = 0f;
                }
            }
            else if (Action == CatAction.Swat)
            {
                SwatProgress += dt / SwatDuration;
                VelX *= (float)Math.Exp(-dt * 14f);
                VelY *= (float)Math.Exp(-dt * 14f);
                CatX += VelX * dt;
                CatY += VelY * dt;

                // If user starts dragging while holding left-click, switch smoothly into DragHold immediately!
                if (LeftButtonDown && cursorMoved > 3.5f && SwatProgress > 0.25f)
                {
                    SwatProgress = 0f;
                    Action = CatAction.DragHold;
                    ActionTimer = 0f;
                    if (!_dragSoundPlayed)
                    {
                        _dragSoundPlayed = true;
                        PendingSound = CatSoundKind.DragSlide;
                    }
                }
                else if (SwatProgress >= 1f)
                {
                    SwatProgress = 0f;
                    if (LeftButtonDown)
                    {
                        Action = CatAction.DragHold;
                        ActionTimer = 0f;
                    }
                    else
                    {
                        Action = CatAction.IdleSit;
                        ActionTimer = 0f;
                    }
                }
            }
            else if (Action == CatAction.Dash)
            {
                DashPhase += dt * 18f;
                float dashMaxSpeed = 2200f * speedMul * Math.Max(0.85f, scale);
                MoveTowardDash(targetX, targetY, dt, dashMaxSpeed, 26f);

                if (Math.Abs(VelX) > 25f)
                {
                    TargetFacing = VelX >= 0f ? 1f : -1f;
                }

                // Aerodynamic travel pitch aligned smoothly along dash direction
                float rawAngle = (float)(Math.Atan2(VelY, Math.Abs(VelX) + 120f) * (180.0 / Math.PI));
                rawAngle = Math.Max(-38f, Math.Min(38f, rawAngle));
                DashAngleDeg += (rawAngle - DashAngleDeg) * Math.Min(1f, dt * 18f);

                // Light occasional puff during sustained dashes (~2-3 total, never thick)
                _dashDustTimer -= dt;
                if (_dashDustTimer <= 0f && settings.ShowParticles)
                {
                    _dashDustTimer = 0.14f;
                    SpawnDustBurst(-Facing * 24f, 11f, 1);
                }

                // Arrived beside cursor -> brake skid-stop with minimal subtle dust puffs!
                if (distToTarget < 24f * scale && ActionTimer > 0.08f)
                {
                    Action = CatAction.DashSkid;
                    ActionTimer = 0f;
                    DashSkidTimer = 0.17f;
                    _dashCooldown = 0.28f;
                    if (settings.ShowParticles)
                    {
                        SpawnDustBurst(Facing * 10f, 15f, 2);
                    }
                }
                else if (ActionTimer > 1.2f && distToTarget < 48f * scale)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                }
            }
            else if (Action == CatAction.DashSkid)
            {
                DashSkidTimer -= dt;
                CatX += (targetX - CatX) * Math.Min(1f, dt * 18f);
                CatY += (targetY - CatY) * Math.Min(1f, dt * 18f);
                VelX *= (float)Math.Exp(-dt * 16f);
                VelY *= (float)Math.Exp(-dt * 16f);

                if (DashSkidTimer <= 0f)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                    TargetFacing = -restSideSign;
                }
            }
            else if (LeftButtonDown)
            {
                // Both-hands Laser Catch mode: stays active continuously until left mouse button is released!
                if (Action != CatAction.DragHold)
                {
                    Action = CatAction.DragHold;
                    ActionTimer = 0f;
                    LaserCatchPhase = 0f;
                    LaserTapTimer = 0f;
                    _wasChasingLaser = false;
                }
                if (!_dragSoundPlayed && cursorMoved > 3.5f)
                {
                    _dragSoundPlayed = true;
                    PendingSound = CatSoundKind.DragSlide;
                }

                // Clean predator-pounce clearance (~42px) so the red laser cursor stays clearly in front
                // of the cat's face & eyes right where both front paws pounce down to tap & hold it!
                float laserGap = 42f * scale;
                float dragTargetX = CursorX + restSideSign * laserGap;
                float dragTargetY = CursorY + 2f * scale;
                float dragDx = dragTargetX - CatX;
                float dragDy = dragTargetY - CatY;
                float dragDist = (float)Math.Sqrt(dragDx * dragDx + dragDy * dragDy);

                if (dragDist > 2.5f * scale)
                {
                    MoveToward(dragTargetX, dragTargetY, dt, 1450f * speedMul * scale, 24f);
                }
                else
                {
                    VelX *= (float)Math.Exp(-dt * 18f);
                    VelY *= (float)Math.Exp(-dt * 18f);
                    CatX += VelX * dt;
                    CatY += VelY * dt;
                }

                float dragSpd = Speed();
                LaserChaseSpeed += (dragSpd - LaserChaseSpeed) * Math.Min(1f, dt * 14f);

                bool chasingNow = (LaserChaseSpeed > 42f);
                if (chasingNow)
                {
                    _wasChasingLaser = true;
                }
                else if (_wasChasingLaser)
                {
                    // Just caught up to the stopped laser -> fresh double-paw pounce tap!
                    _wasChasingLaser = false;
                    LaserTapTimer = 0f;
                }

                LaserTapTimer += dt;
                LaserCatchPhase += dt * (chasingNow ? 11.5f : 5.2f);
                if (dragSpd > 14f)
                {
                    WalkPhase += dragSpd * dt * (0.052f / Math.Max(0.6f, scale));
                }

                Excitement = 1.0f;
                TargetFacing = -restSideSign;
            }
            else if (isSystemBusy)
            {
                Action = CatAction.LoadChase;
                LoadSpinPhase += dt * 7.2f;
                MoveToward(targetX, targetY, dt, 520f * speedMul * scale, 14f);
            }
            else if (Action == CatAction.LoadChase && !isSystemBusy)
            {
                if (ActionTimer > 1.8f)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                }
                else
                {
                    LoadSpinPhase += dt * 7.2f;
                }
            }
            else if (Action == CatAction.GentlePurr)
            {
                // Stand completely still in place while being petted!
                PurrWigglePhase += dt * 3.8f;
                VelX *= (float)Math.Exp(-dt * 18f);
                VelY *= (float)Math.Exp(-dt * 18f);
                CatX += VelX * dt;
                CatY += VelY * dt;

                _purrSoundTimer -= dt;
                if (_purrSoundTimer <= 0f)
                {
                    _purrSoundTimer = 1.0f;
                    PendingSound = CatSoundKind.Purr;
                    if (settings.ShowParticles) SpawnHeart();
                }

                // Stay planted while cursor stays nearby petting; resume walking if cursor moves away
                if (ActionTimer > 2.0f || distToCursor > 92f * scale)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                }
            }
            else if (Action == CatAction.Groom)
            {
                GroomPhase += dt * 5.8f;
                VelX *= (float)Math.Exp(-dt * 12f);
                VelY *= (float)Math.Exp(-dt * 12f);
                if (distToTarget > 42f * scale || ActionTimer > 2.5f)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                }
            }
            else if (distToTarget > (Action == CatAction.Walk || Action == CatAction.Run ? 3.5f : 10f) * scale)
            {
                float maxSpeed = (distToTarget > 110f * scale ? 960f : 560f) * speedMul * Math.Max(0.8f, scale);
                MoveToward(targetX, targetY, dt, maxSpeed, 16f);

                float spd = Speed();
                Action = (spd > 360f * speedMul * Math.Max(0.8f, scale) || distToTarget > 125f * scale)
                    ? CatAction.Run
                    : CatAction.Walk;

                WalkPhase += spd * dt * (0.044f / Math.Max(0.65f, scale));

                if (Math.Abs(VelX) > 14f)
                {
                    TargetFacing = VelX >= 0f ? 1f : -1f;
                }
            }
            else
            {
                VelX *= (float)Math.Exp(-dt * 16f);
                VelY *= (float)Math.Exp(-dt * 16f);
                CatX += VelX * dt;
                CatY += VelY * dt;

                if (Action == CatAction.Walk || Action == CatAction.Run || Action == CatAction.DragHold)
                {
                    Action = CatAction.IdleSit;
                    ActionTimer = 0f;
                }

                // Always face toward the cursor dot when sitting beside it!
                if (Action == CatAction.IdleSit)
                {
                    TargetFacing = -restSideSign;
                }

                if (IdleDuration >= settings.NapDelaySeconds + 2.0f)
                {
                    if (Action != CatAction.Nap)
                    {
                        Action = CatAction.Nap;
                        ActionTimer = 0f;
                        _sleepZTimer = 0.5f;
                        _sleepPurrTimer = 0.8f;
                    }
                }
                else if (IdleDuration >= settings.NapDelaySeconds)
                {
                    if (Action != CatAction.Drowsy && Action != CatAction.Nap)
                    {
                        Action = CatAction.Drowsy;
                        ActionTimer = 0f;
                    }
                }
                else if (Action == CatAction.IdleSit)
                {
                    _nextIdleTrickIn -= dt;
                    if (_nextIdleTrickIn <= 0f && IdleDuration > 2.2f && IdleDuration < settings.NapDelaySeconds - 2.5f)
                    {
                        _nextIdleTrickIn = 5.0f + (float)_rng.NextDouble() * 4.5f;
                        if (_rng.Next(100) < 55)
                        {
                            Action = CatAction.Groom;
                            ActionTimer = 0f;
                            GroomPhase = 0f;
                        }
                    }
                }
            }

            Facing += (TargetFacing - Facing) * Math.Min(1f, dt * 16f);
            if (Math.Abs(Facing) < 0.05f) Facing = TargetFacing >= 0f ? 0.05f : -0.05f;

            float desiredTilt = (Action == CatAction.Walk || Action == CatAction.Run)
                ? Math.Max(-14f, Math.Min(14f, (VelY * 0.032f) * (Facing >= 0f ? 1f : -1f)))
                : 0f;
            MoveTiltDeg += (desiredTilt - MoveTiltDeg) * Math.Min(1f, dt * 10f);

            float desiredTailLag = Math.Max(-1.2f, Math.Min(1.2f, -VelX * 0.0018f));
            TailVelLag += (desiredTailLag - TailVelLag) * Math.Min(1f, dt * 8f);

            float gazeScale = 48f * scale;
            float gx = Math.Max(-1f, Math.Min(1f, toCursorX / gazeScale));
            float gy = Math.Max(-1f, Math.Min(1f, toCursorY / gazeScale));
            LookX += (gx - LookX) * Math.Min(1f, dt * 14f);
            LookY += (gy - LookY) * Math.Min(1f, dt * 14f);

            UpdateBlinkingAndEars(dt);

            if (Action == CatAction.Nap)
            {
                if (settings.ShowParticles)
                {
                    _sleepZTimer -= dt;
                    if (_sleepZTimer <= 0f)
                    {
                        _sleepZTimer = 1.35f;
                        CatParticle z = new CatParticle();
                        z.Kind = ParticleKind.SleepZ;
                        z.X = Facing * 10f + ((float)_rng.NextDouble() - 0.5f) * 6f;
                        z.Y = -14f;
                        z.Vx = Facing * 8f;
                        z.Vy = -18f;
                        z.Age = 0f;
                        z.MaxAge = 1.9f;
                        z.Scale = 0.72f + (float)_rng.NextDouble() * 0.35f;
                        Particles.Add(z);
                    }
                }
                _sleepPurrTimer -= dt;
                if (_sleepPurrTimer <= 0f)
                {
                    _sleepPurrTimer = 2.6f;
                    PendingSound = CatSoundKind.SleepPurr;
                }
            }

            UpdateParticles(dt);
        }

        private void MoveToward(float tx, float ty, float dt, float maxSpeed, float accel)
        {
            float dx = tx - CatX;
            float dy = ty - CatY;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist < 0.001f) return;

            float desiredSpeed = Math.Min(maxSpeed, dist * 11.5f);
            float dvx = (dx / dist) * desiredSpeed;
            float dvy = (dy / dist) * desiredSpeed;

            float blend = Math.Min(1f, dt * accel);
            VelX += (dvx - VelX) * blend;
            VelY += (dvy - VelY) * blend;

            CatX += VelX * dt;
            CatY += VelY * dt;
        }

        private void MoveTowardDash(float tx, float ty, float dt, float maxSpeed, float accel)
        {
            float dx = tx - CatX;
            float dy = ty - CatY;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist < 0.001f) return;

            // Aggressive speed floor during dash so it stays zippy all the way until brake skid!
            float desiredSpeed = Math.Min(maxSpeed, Math.Max(780f, dist * 17.0f));
            float dvx = (dx / dist) * desiredSpeed;
            float dvy = (dy / dist) * desiredSpeed;

            float blend = Math.Min(1f, dt * accel);
            VelX += (dvx - VelX) * blend;
            VelY += (dvy - VelY) * blend;

            float stepX = VelX * dt;
            float stepY = VelY * dt;
            // Prevent overshooting past target on a single frame
            float stepLen = (float)Math.Sqrt(stepX * stepX + stepY * stepY);
            if (stepLen > dist)
            {
                CatX = tx;
                CatY = ty;
            }
            else
            {
                CatX += stepX;
                CatY += stepY;
            }
        }

        private float Speed()
        {
            return (float)Math.Sqrt(VelX * VelX + VelY * VelY);
        }

        private void UpdateShakeDetection(float dt, float cursorDx, float cursorMoved, float scale, AppSettings settings)
        {
            if (_shakeCooldown > 0f || Action == CatAction.DizzyFlop) return;

            if (Math.Abs(cursorDx) > 3.5f)
            {
                _shakeWindowTimer += dt;
                float speedPerSec = cursorMoved / Math.Max(0.008f, dt);
                if (speedPerSec > _shakePeakSpeed) _shakePeakSpeed = speedPerSec;

                float sign = cursorDx >= 0f ? 1f : -1f;
                if (sign != _lastShakeDxSign)
                {
                    _lastShakeDxSign = sign;
                    _shakeReversals++;

                    if (_shakeReversals >= 5 && _shakePeakSpeed > 2200f)
                    {
                        _shakeReversals = 0;
                        _shakeWindowTimer = 0f;
                        _shakePeakSpeed = 0f;
                        TriggerDizzyFlop(settings);
                        return;
                    }
                    if (_shakeReversals >= 4 && _shakePeakSpeed >= 260f && _shakePeakSpeed <= 1850f)
                    {
                        _shakeReversals = 0;
                        _shakeWindowTimer = 0f;
                        _shakePeakSpeed = 0f;
                        if (Action != CatAction.GentlePurr)
                        {
                            TriggerGentlePurr(settings);
                        }
                        else
                        {
                            ActionTimer = 0.2f;
                        }
                        return;
                    }
                }
            }
            else
            {
                _shakeWindowTimer += dt * 1.4f;
            }

            if (_shakeWindowTimer > 0.95f)
            {
                _shakeWindowTimer = 0f;
                _shakeReversals = 0;
                _shakePeakSpeed = 0f;
            }
        }

        private void UpdateBlinkingAndEars(float dt)
        {
            if (Action == CatAction.Nap || Action == CatAction.GentlePurr)
            {
                BlinkAmount = 1f;
                IsBlinking = false;
                return;
            }

            if (IsBlinking)
            {
                BlinkPhase += dt * 11.5f;
                BlinkAmount = (float)Math.Sin(Math.Min(Math.PI, BlinkPhase));
                if (BlinkPhase >= Math.PI)
                {
                    IsBlinking = false;
                    BlinkAmount = 0f;
                    NextBlinkIn = (_rng.Next(6) == 0) ? 0.22f : (2.2f + (float)_rng.NextDouble() * 3.6f);
                }
            }
            else
            {
                BlinkAmount = (Action == CatAction.Drowsy) ? (0.45f + 0.25f * (float)Math.Sin(TotalTime * 2.2f)) : 0f;
                NextBlinkIn -= dt;
                if (NextBlinkIn <= 0f)
                {
                    IsBlinking = true;
                    BlinkPhase = 0f;
                }
            }

            NextEarTwitchIn -= dt;
            if (NextEarTwitchIn <= 0f)
            {
                NextEarTwitchIn = 2.4f + (float)_rng.NextDouble() * 4.5f;
                if (_rng.Next(2) == 0) EarTwitchLeft = 0.85f;
                else EarTwitchRight = 0.85f;
            }
        }

        private void SpawnHeart()
        {
            CatParticle p = new CatParticle();
            p.Kind = ParticleKind.Heart;
            p.X = ((float)_rng.NextDouble() - 0.5f) * 24f;
            p.Y = -20f - (float)_rng.NextDouble() * 8f;
            p.Vx = ((float)_rng.NextDouble() - 0.5f) * 16f;
            p.Vy = -26f - (float)_rng.NextDouble() * 12f;
            p.Age = 0f;
            p.MaxAge = 1.15f;
            p.Scale = 0.85f + (float)_rng.NextDouble() * 0.35f;
            Particles.Add(p);
        }

        private void SpawnSwatSparks(float localX, float localY)
        {
            float baseAngle = (float)Math.Atan2(localY, localX);
            for (int i = -1; i <= 1; i++)
            {
                float a = baseAngle + i * 0.55f;
                CatParticle p = new CatParticle();
                p.Kind = ParticleKind.SwatSpark;
                p.X = localX + (float)Math.Cos(a) * 6f;
                p.Y = localY + (float)Math.Sin(a) * 6f;
                p.Vx = (float)Math.Cos(a) * 34f;
                p.Vy = (float)Math.Sin(a) * 34f;
                p.Age = 0f;
                p.MaxAge = 0.22f;
                p.Scale = 1.0f;
                p.Angle = a;
                Particles.Add(p);
            }
        }

        private void SpawnDustBurst(float localX, float localY, int count)
        {
            for (int i = 0; i < count; i++)
            {
                CatParticle p = new CatParticle();
                p.Kind = ParticleKind.DustPuff;
                p.X = localX + ((float)_rng.NextDouble() - 0.5f) * 9f;
                p.Y = localY + ((float)_rng.NextDouble() - 0.5f) * 5f;
                p.Vx = -Facing * (18f + (float)_rng.NextDouble() * 20f);
                p.Vy = -6f - (float)_rng.NextDouble() * 10f;
                p.Age = 0f;
                p.MaxAge = 0.24f + (float)_rng.NextDouble() * 0.08f;
                p.Scale = 0.82f + (float)_rng.NextDouble() * 0.36f;
                Particles.Add(p);
            }
        }

        private void UpdateParticles(float dt)
        {
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                CatParticle p = Particles[i];
                p.Age += dt;
                if (p.Age >= p.MaxAge)
                {
                    Particles.RemoveAt(i);
                    continue;
                }
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                if (p.Kind == ParticleKind.SleepZ)
                {
                    p.X += (float)Math.Sin(p.Age * 4.5f) * 6f * dt;
                }
                else if (p.Kind == ParticleKind.SwatSpark || p.Kind == ParticleKind.DustPuff)
                {
                    p.Vx *= (float)Math.Exp(-dt * 7f);
                    p.Vy *= (float)Math.Exp(-dt * 5f);
                }
                Particles[i] = p;
            }
        }
    }
}
