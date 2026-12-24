using System;
using System.Drawing;
using System.Windows.Forms;

namespace WtSkin
{
    /// <summary>
    /// 6px 圆角下载进度条：轨道用 PanelActive，填充 Accent，完成后变 Good。
    /// 只用现有的 Ui 颜色/字体与 Ui.S() 做 DPI 缩放。
    /// </summary>
    internal class UpdateProgressBar : Control
    {
        private double _value;
        private readonly Tween _fill;
        private bool _complete;

        public UpdateProgressBar()
        {
            _fill = new Tween(this, 0) { EaseOut = true };
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            TabStop = false;
            Height = Ui.S(6);
        }

        public void SetValue(double value, bool complete)
        {
            double clamped = value;
            if (clamped < 0)
            {
                clamped = 0;
            }
            if (clamped > 1)
            {
                clamped = 1;
            }
            if (Math.Abs(clamped - _value) < 0.0005 && complete == _complete)
            {
                return;
            }
            if (complete || clamped < _value) _fill.Snap((float)clamped);
            else
            {
                _fill.Step();
                _fill.To((float)clamped, 130);
            }
            _value = clamped;
            _complete = complete;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            int height = Math.Max(4, Ui.S(6));
            int radius = Math.Max(2, height / 2);
            Rectangle track = new Rectangle(0, 0, Width, height);
            Ui.FillRound(g, track, radius, Ui.PanelActive);

            int filled = (int)Math.Round(Width * _fill.Value);
            if (filled > 0)
            {
                Rectangle fill = new Rectangle(0, 0, Math.Max(filled, radius * 2), height);
                Ui.FillRound(g, fill, radius, _complete ? Ui.Good : Ui.Accent);
            }
        }
    }

    internal enum UpdateSource
    {
        Mirror,
        GitHub
    }

    /// <summary>
    /// 发现新版本后先选更新源：国内镜像（推荐）或 GitHub 直连。
    /// 直接点其中一行即开始，取消 = 不更新。Esc 等同取消。
    /// </summary>
    internal class UpdateSourceDialog : ModalForm
    {
        public const string MirrorPrefix = "https://gh-proxy.com/";
        public UpdateSource Source = UpdateSource.Mirror;

        public UpdateSourceDialog(string versionText)
            : base(Lang.T("选择更新源", "Choose update source"), 560, 300)
        {
            MakeLabel(Lang.T("发现新版本 v", "New version v") + (versionText ?? ""), 24, 16, 512, 26, Ui.H1, Ui.Text);
            MakeLabel(Lang.T("请选择下载方式：镜像更快，GitHub 官方源可能需要代理。", "Choose a download source: the mirror is faster; GitHub may require a proxy."),
                      24, 48, 512, 22, Ui.Small, Ui.TextDim);

            FlatButton mirror = MakeButton(Lang.T("使用国内镜像源更新（推荐）", "Use China mirror (recommended)"), 24, 84, 512, true);
            mirror.Height = Ui.S(44);
            mirror.Click += delegate
            {
                Source = UpdateSource.Mirror;
                DialogResult = DialogResult.OK;
                Close();
            };
            FlatButton github = MakeButton(Lang.T("使用 GitHub 源（可能需要代理）", "Use GitHub (proxy may be required)"), 24, 140, 512, false);
            github.Height = Ui.S(44);
            github.Click += delegate
            {
                Source = UpdateSource.GitHub;
                DialogResult = DialogResult.OK;
                Close();
            };
            MakeLabel(Lang.T("镜像地址：gh-proxy.com（仅代理下载，不改变安装位置与校验方式）。", "Mirror: gh-proxy.com (download only; install location and verification are unchanged)."),
                      24, 194, 512, 20, Ui.Small, Ui.TextFaint);

            FlatButton cancel = MakeButton(Lang.T("取消", "Cancel"), 440, 232, 96, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Shown += delegate
            {
                int y = Content.Height - Ui.S(18) - Ui.S(38);
                cancel.SetBounds(Content.Width - Ui.S(24) - Ui.S(96), y, Ui.S(96), Ui.S(38));
                cancel.Focus();
            };
        }

        /// <summary>把 GitHub 资产地址转成镜像地址；已经是镜像地址时原样返回。</summary>
        public static string MirrorUrl(string url)
        {
            string value = (url ?? "").Trim();
            if (value.Length == 0)
            {
                return value;
            }
            if (value.StartsWith(MirrorPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
            return MirrorPrefix + value;
        }

        public static string FormatSource(UpdateSource source)
        {
            return source == UpdateSource.Mirror ? Lang.T("国内镜像", "China mirror") : "GitHub";
        }
    }

    /// <summary>
    /// 「更新已就绪」模态弹窗：深色现有样式，显示新旧版本、包大小与 SHA-256 校验结果；
    /// 「立即更新」为主按钮，「稍后」关闭；Esc = 稍后（由 ModalForm 统一处理）。
    /// </summary>
    internal class UpdateReadyDialog : ModalForm
    {
        public UpdateReadyDialog(string currentVersion, string newVersion, long packageSize)
            : base(Lang.T("更新已就绪", "Update ready"), 520, 300)
        {
            string current = string.IsNullOrEmpty(currentVersion) ? Lang.T("未知", "unknown") : "v" + TrimV(currentVersion);
            string latest = string.IsNullOrEmpty(newVersion) ? Lang.T("未知", "unknown") : "v" + TrimV(newVersion);

            Row(24, 12, Lang.T("新版本", "New version"), latest, Ui.BodyBold, Ui.Accent);
            Row(24, 40, Lang.T("当前版本", "Current version"), current, Ui.Body, Ui.TextDim);
            Row(24, 68, Lang.T("安装包大小", "Package size"), DownloadFormat.Size(packageSize), Ui.Body, Ui.TextDim);
            Row(24, 96, Lang.T("文件校验", "Verification"), Lang.T("SHA-256 校验通过", "SHA-256 verified"), Ui.Body, Ui.Good);

            Panel divider = new Panel();
            divider.BackColor = Ui.LineSoft;
            divider.Left = Ui.S(24);
            divider.Top = Ui.S(126);
            divider.Width = Ui.S(472);
            divider.Height = 1;
            Content.Controls.Add(divider);

            Label hint = MakeLabel(Lang.T("更新会关闭当前程序，替换完成后自动重新启动。\n", "The update closes the current app and restarts it when finished.\n") +
                                   Lang.T("旧版本会备份到安装目录外的 backups 文件夹；替换失败会自动回滚并继续用旧版本。", "The old version is backed up; on failure the update rolls back and keeps using the old version."),
                                   24, 138, 472, 46, Ui.Small, Ui.TextFaint);
            hint.Height = Ui.S(46);

            FlatButton later = MakeButton(Lang.T("稍后", "Later"), 296, 190, 96, false);
            later.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            FlatButton install = MakeButton(Lang.T("立即更新", "Update now"), 400, 190, 96, true);
            install.Click += delegate
            {
                DialogResult = DialogResult.OK;
                Close();
            };
        }

        private void Row(int x, int y, string title, string value, Font valueFont, Color valueColor)
        {
            MakeLabel(title, x, y + 3, 96, 22, Ui.Small, Ui.TextFaint);
            MakeLabel(value, x + 102, y, 370, 24, valueFont, valueColor);
        }

        private static string TrimV(string text)
        {
            string value = (text ?? "").Trim();
            if (value.Length > 0 && (value[0] == 'v' || value[0] == 'V'))
            {
                return value.Substring(1);
            }
            return value;
        }
    }
}
