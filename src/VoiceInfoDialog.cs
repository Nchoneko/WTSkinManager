using System;
using System.Drawing;
using System.Windows.Forms;

namespace WtSkin
{
    internal sealed class VoiceInfoChanges
    {
        public string Name, Description;
        public bool Reset, CoverChanged;
        public Bitmap Cover;
    }

    internal sealed class VoiceInfoDialog : ModalForm
    {
        private readonly VoicePack pack;
        private readonly VoiceLibrary library;
        private readonly TextBox name, description, link;
        private readonly Label counter, error;
        private readonly BufferedPanel preview = new BufferedPanel();
        private readonly LinkLabel restore;
        private Bitmap cover;
        private bool resetting, coverChanged, saved;
        public string Revision { get; private set; }
        public string SavedLink { get; private set; }
        public bool RestoredName { get; private set; }

        public VoiceInfoDialog(VoiceLibrary library, VoicePack pack)
            : base(Lang.T("更改信息", "Edit info"), 520, 568)
        {
            this.library = library;
            this.pack = pack;
            MakeLabel(Lang.T("显示名", "Display name"), 22, 8, 460, 24, Ui.SmallBold, Ui.Text);
            MakeField(22, 34, 474, 38, out name);
            name.MaxLength = 60;
            name.Text = pack.DisplayName;

            MakeLabel(Lang.T("简介", "Description"), 22, 82, 240, 24, Ui.SmallBold, Ui.Text);
            counter = MakeLabel("", 354, 82, 142, 24, Ui.Small, Ui.TextDim);
            counter.TextAlign = ContentAlignment.MiddleRight;
            var area = MakeField(22, 108, 474, 100, out description);
            description.Multiline = true;
            description.MaxLength = 500;
            description.ScrollBars = ScrollBars.Vertical;
            description.AcceptsReturn = true;
            description.SetBounds(Ui.Sp8, Ui.Sp8, area.Width - Ui.Sp16, area.Height - Ui.Sp16);
            description.TextChanged += delegate { counter.Text = description.TextLength + "/500"; };
            description.Text = pack.DisplayDescription;
            counter.Text = description.TextLength + "/500";

            MakeLabel(Lang.T("封面", "Cover"), 22, 218, 200, 24, Ui.SmallBold, Ui.Text);
            preview.BackColor = Ui.Panel;
            preview.SetBounds(Ui.S(22), Ui.S(244), Ui.S(176), Ui.S(110));
            preview.Paint += delegate(object sender, PaintEventArgs e)
            {
                Ui.Smooth(e.Graphics);
                VoiceCard.DrawCover(e.Graphics, preview.ClientRectangle, cover);
            };
            Content.Controls.Add(preview);
            LoadPreview(pack.DisplayCover);
            var choose = MakeButton(Lang.T("选择图片…", "Choose image…"), 218, 248, 150, false);
            var clear = MakeButton(Lang.T("清除封面", "Clear cover"), 218, 296, 150, false);
            choose.Click += delegate
            {
                using (var picker = new OpenFileDialog
                {
                    Filter = Lang.T("图片", "Images") + " (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp",
                    RestoreDirectory = true, CheckFileExists = true
                })
                    if (picker.ShowDialog(this) == DialogResult.OK) Choose(picker.FileName);
            };
            clear.Click += delegate
            {
                ReplacePreview(null);
                coverChanged = (resetting ? pack.Cover : pack.DisplayCover).Length != 0;
            };

            MakeLabel(Lang.T("来源链接", "Source link"), 22, 364, 460, 24, Ui.SmallBold, Ui.Text);
            MakeField(22, 390, 474, 38, out link);
            link.Text = pack.Link;
            error = MakeLabel("", 22, 430, 474, 28, Ui.Small, Ui.Accent);
            link.TextChanged += delegate { error.Text = ""; };
            restore = new LinkLabel
            {
                Text = Lang.T("恢复为自动", "Reset to auto"),
                Font = Ui.SmallBold, LinkColor = Ui.TextDim, ActiveLinkColor = Ui.Accent,
                VisitedLinkColor = Ui.TextDim, LinkBehavior = LinkBehavior.HoverUnderline,
                TextAlign = ContentAlignment.MiddleCenter, Visible = pack.HasManual
            };
            restore.SetBounds(Ui.S(104), Ui.S(462), Ui.S(142), Ui.S(38));
            restore.LinkClicked += delegate { ResetToAuto(); };
            Content.Controls.Add(restore);

            var cancel = MakeButton(Lang.T("取消", "Cancel"), 262, 462, 106, false);
            var save = MakeButton(Lang.T("保存", "Save"), 380, 462, 116, true);
            cancel.Click += delegate { Close(); };
            save.Click += delegate { Commit(); };
            Shown += delegate { name.Focus(); name.SelectAll(); };
        }

        private void LoadPreview(string key)
        {
            Bitmap next = null;
            try { next = VoiceCover.Read(library.CoverPath(key)); }
            catch (Exception) { /* A missing cached cover uses the same placeholder as the card. */ }
            ReplacePreview(next);
        }

        private void ReplacePreview(Bitmap next)
        {
            if (cover != null) cover.Dispose();
            cover = next;
            preview.Invalidate();
        }

        private void Choose(string path)
        {
            try
            {
                var selected = VoiceCover.Select(path);
                ReplacePreview(selected);
                coverChanged = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Lang.T("无法使用图片", "Cannot use image"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ResetToAuto()
        {
            resetting = true;
            name.Text = pack.Name;
            description.Text = pack.Description;
            LoadPreview(pack.Cover);
            coverChanged = false;
            restore.Enabled = false;
        }

        private bool Dirty
        {
            get
            {
                return resetting || coverChanged || name.Text != pack.DisplayName ||
                    description.Text != pack.DisplayDescription || link.Text != pack.Link;
            }
        }

        private void Commit()
        {
            string normalized;
            if (!VoicePreview.TryLink(link.Text, out normalized))
            {
                error.Text = VoicePreview.LinkError;
                link.Focus();
                return;
            }
            string title = name.Text.Trim();
            if (name.Text == (resetting ? pack.Name : pack.DisplayName)) title = name.Text;
            string text = description.Text.Trim();
            if (description.Text == (resetting ? pack.Description : pack.DisplayDescription)) text = description.Text;
            if ((title.Length > 60 && title != pack.Name) || (text.Length > 500 && text != pack.Description))
            {
                error.Text = Lang.T("显示名最多 60 字，简介最多 500 字。", "Use up to 60 characters for the name and 500 for the description.");
                return;
            }
            var changes = new VoiceInfoChanges { Reset = resetting, CoverChanged = coverChanged, Cover = cover };
            if (title != (resetting ? pack.Name : pack.DisplayName)) changes.Name = title;
            if (text != (resetting ? pack.Description : pack.DisplayDescription)) changes.Description = text;
            try
            {
                Revision = library.SaveInfo(pack.Id, normalized, false, changes);
                SavedLink = normalized;
                RestoredName = title.Length == 0;
                saved = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Lang.T("无法保存信息", "Cannot save information"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!saved && Dirty && e.CloseReason == CloseReason.UserClosing)
            {
                using (var confirmation = new VoiceDiscardDialog())
                {
                    if (confirmation.ShowDialog(this) != DialogResult.OK)
                    {
                        e.Cancel = true;
                        DialogResult = DialogResult.None;
                        Activate();
                    }
                }
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && cover != null) { cover.Dispose(); cover = null; }
            base.Dispose(disposing);
        }

        public void ShowOver(Form owner)
        {
            using (var shade = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Bounds = owner.Bounds,
                BackColor = Color.Black,
                Opacity = 0.36,
                KeyPreview = true
            })
            {
                shade.Shown += delegate
                {
                    StartPosition = FormStartPosition.Manual;
                    Location = new Point(shade.Left + (shade.Width - Width) / 2, shade.Top + (shade.Height - Height) / 2);
                    Show(shade);
                };
                shade.MouseDown += delegate { Close(); };
                shade.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
                FormClosed += delegate { shade.Close(); };
                shade.ShowDialog(owner);
            }
        }
    }

    internal sealed class VoiceDiscardDialog : ModalForm
    {
        public VoiceDiscardDialog() : base(Lang.T("未保存的更改", "Unsaved changes"), 450, 208)
        {
            MakeLabel(Lang.T("有未保存的更改，确定放弃吗？", "Discard your unsaved changes?"),
                22, 18, 406, 52, Ui.Body, Ui.Text);
            var discard = MakeButton(Lang.T("放弃更改", "Discard changes"), 124, 88, 144, false);
            var keep = MakeButton(Lang.T("继续编辑", "Keep editing"), 280, 88, 148, true);
            discard.Click += delegate { DialogResult = DialogResult.OK; };
            keep.Click += delegate { DialogResult = DialogResult.Cancel; };
            Shown += delegate { keep.Focus(); };
        }
    }
}
