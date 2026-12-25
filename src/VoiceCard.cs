using System;
using System.Drawing;
using System.Drawing.Drawing2D;

using System.Threading.Tasks;
using System.Windows.Forms;

namespace WtSkin
{
    internal sealed class VoiceCard : MotionControl
    {
        private readonly VoicePack pack;
        private readonly FlatButton toggle = new FlatButton();
        private readonly FlatButton open = new FlatButton();
        private readonly FlatButton edit = new FlatButton();
        private readonly FlatButton info = new FlatButton();
        private readonly FlatButton reload = new FlatButton();
        private readonly FlatButton delete = new FlatButton { Danger = true, TranslucentDanger = true };
        private Bitmap cover;
        private int Pad { get { return Ui.S(11); } }
        private int ImageHeight { get { return (Width - Pad * 2) * 10 / 16; } }
        private int Line { get { return Math.Max(Ui.S(20), Ui.LineHeight(Ui.CardSub)); } }

        public VoiceCard(VoicePack pack, string path, Action openFolder, Action editSource, Action fetch, Action remove, Action switchState, Action editInfo)
        {
            this.pack = pack;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Page;
            AccessibleName = pack.DisplayName + (pack.Unknown ? Lang.T("，来源未知", ", unknown source") : "");
            toggle.Text = pack.Enabled ? Lang.T("禁用", "Disable") : Lang.T("启用", "Enable");
            toggle.Primary = !pack.Enabled;
            toggle.AccessibleName = toggle.Text + " " + pack.DisplayName;
            toggle.Click += delegate { switchState(); };
            open.Text = Lang.T("打开所在文件夹", "Open folder");
            edit.Text = Lang.T("编辑来源链接", "Edit source");
            info.Text = Lang.T("更改信息", "Edit info");
            info.Click += delegate { editInfo(); };
            reload.Text = Lang.T("重新抓取", "Refetch");
            delete.Text = Lang.T("删除", "Delete");
            delete.AccessibleName = delete.Text + " " + pack.DisplayName;
            delete.Click += delegate { remove(); };
            reload.Enabled = pack.Link.Length != 0;
            open.Click += delegate { openFolder(); };
            edit.Click += delegate { editSource(); };
            reload.Click += delegate { fetch(); };
            Controls.AddRange(new Control[] { toggle, open, edit, info, delete, reload });
            foreach (Control button in Controls)
            {
                button.Font = Ui.SmallBold;
                button.BackColor = Ui.CardBg;
            }
            if (path.Length != 0) LoadCover(path);
        }

        private async void LoadCover(string path)
        {
            Bitmap image;
            try { image = await Task.Run(() => VoiceCover.Read(path)); }

            catch { return; }
            if (IsDisposed || Disposing) { image.Dispose(); return; }
            cover = image;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && cover != null) { cover.Dispose(); cover = null; }
            base.Dispose(disposing);
        }

        public void SetWidth(int width)
        {
            Width = width;
            int top = Pad + ImageHeight + Ui.S(10) + Ui.S(26) + Line * 3 + Ui.Sp16;
            int gap = Ui.Sp8;
            int available = width - Pad * 2 - gap * 3;
            int height = Ui.S(36);
            int first = available * 19 / 100, second = available * 31 / 100, third = available * 28 / 100;
            toggle.SetBounds(Pad, top + height + gap, first, height);
            open.SetBounds(toggle.Right + gap, toggle.Top, second, height);
            edit.SetBounds(open.Right + gap, open.Top, third, height);
            reload.SetBounds(edit.Right + gap, open.Top, available - first - second - third, height);

            delete.SetBounds(reload.Left, top, reload.Width, reload.Height);
            info.SetBounds(delete.Left - gap - edit.Width, top, edit.Width, edit.Height);
            Height = open.Bottom + Pad + Ui.S(3);
        }

        internal static void DrawCover(Graphics g, Rectangle box, Bitmap cover)
        {
            Ui.FillRound(g, box, Ui.S(7), Ui.BgSoft);
            if (cover == null)
            {
                int x = box.Left + box.Width / 2, y = box.Top + box.Height / 2;
                int size = Ui.S(28);
                using (var pen = new Pen(Ui.TextFaint, Ui.Hairline))
                {
                    g.DrawRectangle(pen, x - size / 2, y - size, size, size * 3 / 4);
                    g.DrawEllipse(pen, x - Ui.S(9), y - Ui.S(23), Ui.S(5), Ui.S(5));
                    g.DrawLines(pen, new[] { new Point(x - Ui.S(12), y - Ui.S(10)), new Point(x, y - Ui.S(19)),
                        new Point(x + Ui.S(5), y - Ui.S(14)), new Point(x + Ui.S(12), y - Ui.S(18)) });
                }
                Ui.DrawText(g, Lang.T("暂无图片", "No image"), Ui.CardSub, Ui.TextDim,
                    new Rectangle(box.Left, y, box.Width, Ui.S(24)), Ui.Center);
                return;
            }
            float scale = Math.Max((float)box.Width / cover.Width, (float)box.Height / cover.Height);
            float w = box.Width / scale, h = box.Height / scale;
            var state = g.Save();
            using (var path = Ui.Round(box, Ui.S(7))) g.SetClip(path);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(cover, box, (cover.Width - w) / 2, (cover.Height - h) / 2, w, h, GraphicsUnit.Pixel);
            g.Restore(state);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            var shadow = new Rectangle(Ui.S(2), Ui.S(3), Width - Ui.S(5), Height - Ui.S(5));
            var card = new Rectangle(0, 0, Width - Ui.S(3), Height - Ui.S(3));
            Ui.FillRound(g, shadow, Ui.S(10), Color.FromArgb(18, 0, 0, 0));
            Ui.FillRound(g, card, Ui.S(10), SurfaceColor(Ui.CardBg));
            Ui.DrawRound(g, card, Ui.S(10), Ui.Stroke, Ui.BorderWidth);
            var image = new Rectangle(Pad, Pad, Width - Pad * 2, ImageHeight);
            DrawCover(g, image, cover);
            if (!pack.Enabled)
            {
                using (var wash = new SolidBrush(Color.FromArgb(89, Ui.CardBg)))
                using (var outline = Ui.Round(image, Ui.S(7))) g.FillPath(wash, outline);
            }
            var state = new Rectangle(image.Left + Ui.Sp8, image.Top + Ui.Sp8, Ui.S(84), Ui.S(24));
            Ui.FillRound(g, state, Ui.S(8), Ui.PanelActive);
            Ui.DrawText(g, pack.Enabled ? Lang.T("已启用", "Enabled") : Lang.T("已禁用", "Disabled"),
                Ui.SmallBold, pack.Enabled ? Color.FromArgb(68, 190, 133) : Ui.TextDim, state, Ui.Center);
            if (pack.Unknown)
            {
                var badge = new Rectangle(image.Right - Ui.S(116), image.Top + Ui.Sp8, Ui.S(108), Ui.S(24));
                Ui.FillRound(g, badge, Ui.S(8), Ui.PanelActive);
                Ui.DrawText(g, Lang.T("来源未知", "Unknown source"), Ui.SmallBold, Ui.TextDim, badge, Ui.Center);
            }
            int y = image.Bottom + Ui.S(10);
            Color title = pack.Enabled ? Ui.Text : Ui.Mix(Ui.Text, Ui.CardBg, 0.35f);
            Color secondary = pack.Enabled ? Ui.TextDim : Ui.Mix(Ui.TextDim, Ui.CardBg, 0.35f);
            Ui.DrawText(g, pack.DisplayName, Ui.CardTitle, title, new Rectangle(Pad, y, image.Width, Ui.S(26)), Ui.LeftMiddle);
            y += Ui.S(26);
            string details = Util.HumanSize(pack.Size) + "  ·  " + pack.Files.Count + Lang.T(" 个文件", " files");
            Ui.DrawText(g, details, Ui.CardSub, secondary, new Rectangle(Pad, y, image.Width, Line), Ui.LeftMiddle);
            string description = pack.DisplayDescription.Length == 0 ? Lang.T("暂无简介", "No description") : pack.DisplayDescription;
            Ui.DrawText(g, description, Ui.CardSub, secondary, new Rectangle(Pad, y + Line + Ui.Sp4, image.Width, Line * 2),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class VoiceFilter : ChoiceControl
    {
        public VoiceFilter()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Ui.Page;
            AccessibleRole = AccessibleRole.PageTab;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            var bounds = ClientRectangle;
            Ui.FillRound(g, bounds, Ui.RButton, Ui.Mix(SurfaceColor(Ui.Page), Ui.Surface, SelectionAmount));
            Ui.DrawText(g, Text, Selected ? Ui.BodyBold : Ui.Body, Selected ? Ui.Text : Ui.TextDim, bounds, Ui.Center);
            if (Selected)
                Ui.FillRound(g, new Rectangle(Ui.Sp12, Height - Ui.S(3), Width - Ui.Sp24, Ui.S(2)), Ui.S(1), Ui.Accent);
            if (Focused) Ui.DrawFocus(g, bounds, Ui.RButton, Ui.TextDim);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
            else base.OnKeyDown(e);
        }
    }

    internal sealed class VoiceSourceDialog : ModalForm
    {
        public string Link { get; private set; }

        public VoiceSourceDialog(string link) : base(Lang.T("编辑来源链接", "Edit source link"), 580, 242)
        {
            MakeLabel(Lang.T("填写 War Thunder Live 帖子链接，留空可清除来源。",
                "Enter a War Thunder Live post link, or leave it blank to clear the source."), 24, 8, 532, 34, Ui.Small, Ui.TextDim);
            TextBox field;
            MakeField(24, 46, 532, 40, out field);
            field.Text = link;
            var error = MakeLabel("", 24, 92, 532, 28, Ui.Small, Ui.Accent);
            var cancel = MakeButton(Lang.T("取消", "Cancel"), 318, 126, 106, false);
            var save = MakeButton(Lang.T("保存", "Save"), 436, 126, 120, true);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            save.Click += delegate
            {
                string normalized;
                if (!VoicePreview.TryLink(field.Text, out normalized))
                {
                    error.Text = VoicePreview.LinkError;
                    field.Focus();
                    return;
                }
                Link = normalized;
                DialogResult = DialogResult.OK;
            };
            field.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; save.InvokeAction(); }
            };
            Shown += delegate { field.Focus(); field.SelectAll(); };
        }
    }
}
