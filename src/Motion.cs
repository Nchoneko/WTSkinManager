using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace WtSkin
{
    // 所有控件共用 UI 线程的时钟。快照允许在回调中切换页面、回收卡片或启动其他过渡。
    internal sealed class Tween : IDisposable
    {
        private static readonly List<Tween> Active = new List<Tween>();
        private static readonly List<Tween> Frame = new List<Tween>();
        private static readonly Timer Clock = new Timer { Interval = 15 };
        private static bool ticking;
        private readonly Control owner;
        private readonly Action<float> changed;
        private long start;
        private float from, target;
        private int duration;
        private bool disposed;
        public float Value;
        public bool Running { get; private set; }
        public bool EaseOut;

        static Tween()
        {
            Clock.Tick += delegate
            {
                if (ticking) return;
                ticking = true;
                try
                {
                    Frame.AddRange(Active);
                    foreach (Tween tween in Frame) tween.Step();
                }
                finally
                {
                    Frame.Clear();
                    ticking = false;
                    if (Active.Count == 0) Clock.Stop();
                }
            };
        }

        public Tween(Control control, float initial) : this(control, initial, null) { }

        public Tween(Control control, float initial, Action<float> onChange)
        {
            owner = control;
            changed = onChange;
            target = Value = initial;
            owner.Disposed += OwnerDisposed;
        }

        private void OwnerDisposed(object sender, EventArgs e) { Dispose(); }

        public void To(float value, int milliseconds)
        {
            if (disposed || owner.IsDisposed) return;
            if (!Ui.Animations || !owner.IsHandleCreated || !owner.Visible || milliseconds <= 0)
            {
                Snap(value);
                return;
            }
            if (Running && target == value) return;
            if (Math.Abs(value - Value) < 0.001f)
            {
                Snap(value);
                return;
            }
            from = Value;
            target = value;
            duration = milliseconds;
            start = Stopwatch.GetTimestamp();
            if (Running) return;
            Running = true;
            Active.Add(this);
            if (!Clock.Enabled) Clock.Start();
        }

        public void Stop()
        {
            if (!Running) return;
            Running = false;
            Active.Remove(this);
            if (!ticking && Active.Count == 0) Clock.Stop();
        }

        public void Snap(float value)
        {
            Stop();
            target = value;
            SetValue(value);
        }

        private void SetValue(float value)
        {
            if (disposed || owner.IsDisposed || owner.Disposing || Value == value) return;
            Value = value;
            if (changed != null) changed(value);
            else if (owner.IsHandleCreated) owner.Invalidate();
        }

        public void Step()
        {
            if (!Running) return;
            if (!owner.IsHandleCreated || owner.IsDisposed || owner.Disposing) { Stop(); return; }
            double t = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency / duration;
            if (!Ui.Animations || !owner.Visible || t >= 1)
            {
                Snap(target);
                return;
            }
            double eased = EaseOut ? t * (2 - t) : t * t * (3 - 2 * t);
            SetValue(from + (target - from) * (float)eased);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Stop();
            owner.Disposed -= OwnerDisposed;
        }
    }

    internal class MotionControl : Control
    {
        private readonly Tween hover;
        private Tween press;
        protected float HoverAmount { get { return hover.Value; } }
        protected float PressAmount { get { return press == null ? 0 : press.Value; } }

        protected MotionControl()
        {
            hover = new Tween(this, 0);
        }

        protected Color SurfaceColor(Color normal)
        {
            return Ui.Mix(Ui.Mix(normal, Ui.PanelHover, HoverAmount), Ui.PanelActive, PressAmount);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover.To(1, Tok.MotionMs);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover.To(0, Tok.MotionMs);
            ReleasePress();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (press == null) press = new Tween(this, 0);
                press.To(1, 80);
            }
            base.OnMouseDown(e);
        }

        private void ReleasePress()
        {
            if (press != null) press.To(0, Tok.MotionMs);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            ReleasePress();
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) ReleasePress();
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled)
            {
                hover.Snap(0);
                if (press != null) press.Snap(0);
            }
            base.OnEnabledChanged(e);
        }
    }

    internal class ChoiceControl : MotionControl
    {
        private readonly Tween selection;
        private bool selected;
        protected ChoiceControl() { selection = new Tween(this, 0); }
        protected float SelectionAmount { get { return selection.Value; } }
        public bool Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                selection.To(value ? 1 : 0, Tok.MotionMs);
                Invalidate();
            }
        }
    }

    // 位置保持浮点精度。连续滚动累积目标，反向时丢弃余量，拖动滚动条时立即让出控制。
    internal sealed class WheelMotion
    {
        private readonly ScrollableControl panel;
        private readonly Action<ScrollEventArgs> notify;
        private readonly Tween offset;
        private int last;
        private float goal;
        private bool applying;
        public bool Applying { get { return applying; } }
        private int Position { get { return -panel.AutoScrollPosition.Y; } }
        private int Limit { get { return Math.Max(0, panel.DisplayRectangle.Height - panel.ClientSize.Height); } }

        public WheelMotion(ScrollableControl control, Action<ScrollEventArgs> onScroll)
        {
            panel = control;
            notify = onScroll;
            offset = new Tween(panel, Position, Apply) { EaseOut = true };
            panel.VisibleChanged += delegate { if (!panel.Visible) Cancel(); };
            panel.HandleDestroyed += delegate { Cancel(); };
            panel.Scroll += delegate { if (!applying) Cancel(); };
        }

        public void Cancel() { offset.Stop(); }

        public bool Wheel(MouseEventArgs e)
        {
            if (!panel.AutoScroll || !panel.VerticalScroll.Visible || e.Delta == 0) return false;
            HandledMouseEventArgs handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            int lines = SystemInformation.MouseWheelScrollLines;
            if (lines == 0) return true;
            int page = Math.Max(1, panel.ClientSize.Height);
            double step = lines < 0 ? page : Math.Min(page, (double)Ui.S(26) * lines);
            double delta = -e.Delta * step / SystemInformation.MouseWheelScrollDelta;
            int current = Position;
            bool continuing = offset.Running && current == last && (goal - current) * delta > 0;
            if (!continuing)
            {
                last = current;
                goal = current;
                offset.Snap(current);
            }
            goal = (float)Math.Max(0, Math.Min(Limit, goal + delta));
            // 高频滚轮只更新目标，计时器不会因连续输入而永远停在起点。
            if (continuing && offset.Running) offset.Step();
            offset.To(goal, 160);
            return true;
        }

        private void Apply(float value)
        {
            int before = Position;
            if (before != last || !panel.Visible || !panel.AutoScroll) { Cancel(); return; }
            int y = Math.Min(Limit, Math.Max(0, (int)Math.Round(value)));
            if (before == y) return;
            panel.AutoScrollPosition = new Point(-panel.AutoScrollPosition.X, y);
            last = Position;
            applying = true;
            try
            {
                notify(new ScrollEventArgs(ScrollEventType.ThumbPosition, before, last, ScrollOrientation.VerticalScroll));
            }
            finally { applying = false; }
        }
    }

    internal class SmoothFlowPanel : FlowLayoutPanel
    {
        private readonly WheelMotion wheel;
        public SmoothFlowPanel()
        {
            DoubleBuffered = true;
            wheel = new WheelMotion(this, OnScroll);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (!wheel.Wheel(e)) base.OnMouseWheel(e);
        }
    }
}
