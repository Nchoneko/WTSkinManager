using System;
using System.IO;
using System.Windows.Forms;

namespace WtSkin
{
    internal sealed class VoicePrompt : ModalForm
    {
        public VoicePrompt(string game, VoiceConfig config)
            : base(Lang.T("自定义语音包尚未开启", "Custom voice packs are disabled"), 640, 360)
        {
            string text = config.HasSound
                ? Lang.T("游戏需要在 config.blk 的 sound 段中开启以下设置，才能加载 sound\\mod 下的语音包。",
                    "The game needs these settings in the sound block of config.blk to load voice packs from sound\\mod.")
                : Lang.T("未找到 sound 段。将追加完整的 sound 块，开启以下设置，让游戏加载 sound\\mod 下的语音包。",
                    "The sound block is missing. A new sound block with these settings will enable voice packs from sound\\mod.");
            MakeLabel(text, 24, 10, 592, 58, Ui.Body, Ui.Text);
            MakeLabel("· " + string.Join("\n· ", config.Missing), 24, 74, 592, 54, Ui.Mono, Ui.Accent);
            MakeLabel(Lang.T("将修改的文件", "File to update"), 24, 136, 592, 24, Ui.SmallBold, Ui.TextDim);
            MakeLabel(Path.Combine(game, "config.blk"), 24, 164, 592, 60, Ui.Small, Ui.Text);
            FlatButton later = MakeButton(Lang.T("暂不修改", "Not now"), 328, 240, 136, false);
            FlatButton apply = MakeButton(Lang.T("帮我修改", "Update config"), 476, 240, 140, true);
            later.Click += delegate { DialogResult = DialogResult.Cancel; };
            apply.Click += delegate { DialogResult = DialogResult.OK; };
            Shown += delegate { later.Focus(); };
        }
    }

    internal sealed class VoiceConflictDialog : ModalForm
    {
        public VoiceConflict Choice = VoiceConflict.Cancel;

        public VoiceConflictDialog(int count)
            : base(Lang.T("语音包文件同名", "Voice pack conflicts"), 560, 246)
        {
            MakeLabel(Lang.T("有 " + count + " 个同名文件。覆盖前会备份原文件，跳过则只导入其他文件。",
                count + " matching files. Overwrite backs up originals. Skip imports only the other files."),
                24, 14, 512, 78, Ui.Body, Ui.Text);
            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 180, 122, 104, false);
            FlatButton overwrite = MakeButton(Lang.T("覆盖", "Overwrite"), 296, 122, 110, false);
            FlatButton skip = MakeButton(Lang.T("跳过", "Skip"), 418, 122, 118, true);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            overwrite.Click += delegate { Choice = VoiceConflict.Overwrite; DialogResult = DialogResult.OK; };
            skip.Click += delegate { Choice = VoiceConflict.Skip; DialogResult = DialogResult.OK; };
            Shown += delegate { skip.Focus(); };
        }
    }

    internal sealed class VoiceDisableDialog : ModalForm
    {
        public VoiceDisableDialog(VoicePack pack)
            : base(Lang.T("禁用语音包", "Disable voice pack"), 540, 258)
        {
            MakeLabel(pack.DisplayName, 24, 10, 492, 30, Ui.BodyBold, Ui.Text).AutoEllipsis = true;
            MakeLabel(Lang.T("将把这张卡片的 " + pack.Files.Count + " 个文件移到禁用区。游戏下次启动后不再加载此包，你可以随时重新启用。",
                "Move " + pack.Files.Count + " files to disabled storage. The game will stop loading this pack on its next launch. You can enable it again at any time."),
                24, 50, 492, 78, Ui.Body, Ui.Text);
            var cancel = MakeButton(Lang.T("取消", "Cancel"), 276, 142, 112, false);
            var disable = MakeButton(Lang.T("禁用", "Disable"), 400, 142, 116, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            disable.Click += delegate { DialogResult = DialogResult.OK; };
            Shown += delegate { cancel.Focus(); };
        }
    }

    internal sealed class VoiceDeleteDialog : ModalForm
    {
        public VoiceDeleteDialog(VoicePack pack, string folder)
            : base(Lang.T("删除语音包", "Delete voice pack"), 560, 290)
        {
            MakeLabel(pack.DisplayName, 24, 10, 512, 30, Ui.BodyBold, Ui.Text).AutoEllipsis = true;
            MakeLabel(Lang.T("将先备份这张卡片的 " + pack.Files.Count + " 个文件，再从以下目录删除。",
                "Back up the " + pack.Files.Count + " files on this card, then delete them from the folder below."),
                24, 48, 512, 48, Ui.Body, Ui.Text);
            MakeLabel(folder, 24, 100, 512, 56, Ui.Small, Ui.TextDim);
            var cancel = MakeButton(Lang.T("取消", "Cancel"), 300, 174, 110, false);
            var delete = MakeButton(Lang.T("确认删除", "Delete"), 422, 174, 114, false);
            delete.Danger = true;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            delete.Click += delegate { DialogResult = DialogResult.OK; };
            Shown += delegate { cancel.Focus(); };
        }
    }

    internal sealed class VoiceProgress : ModalForm
    {
        public Exception Error;
        private bool running;

        public VoiceProgress(VoiceImport plan, VoiceConflict choice)
            : base(Lang.T("正在导入语音包", "Importing voice packs"), 450, 152)
        {
            MakeLabel(Lang.T("正在写入 .bank 文件，请稍候。", "Writing .bank files. Please wait."),
                24, 18, 402, 46, Ui.Body, Ui.Text);
            Shown += async delegate
            {
                running = true;
                try { await System.Threading.Tasks.Task.Run(() => plan.Install(choice)); }
                catch (Exception ex) { Error = ex; }
                finally { running = false; Close(); }
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e) { e.Cancel = running; };
        }
    }
}
