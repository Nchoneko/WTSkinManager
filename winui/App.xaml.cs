using System;
using System.IO;
using System.Threading;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows10.0.19041.0")]

namespace WtSkin.WinUI
{
    public partial class App : Application
    {
        // Session-wide across installation paths. Use the legacy manager's lock,
        // but leave setup and the separate update helper outside this lifetime.
        private const string InstanceName = "WTSkinManager.SingleInstance";
        private readonly EventWaitHandle activate = new(false, EventResetMode.AutoReset, InstanceName + ".Activate");
        private readonly Mutex instance;
        private readonly bool primary;
        private RegisteredWaitHandle activationWait;
        private MainWindow window;
        internal static string ProgramFolder { get; private set; }
        internal static bool Installed { get; private set; }

        public App()
        {
            instance = new Mutex(false, InstanceName, out primary);
            if (!primary)
            {
                instance.Dispose();
                activate.Set();
                activate.Dispose();
                return;
            }

            string local = AppContext.BaseDirectory;
            string root = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(local));
            Installed = root != null && File.Exists(Path.Combine(local, "installed-release.ini")) &&
                File.Exists(Path.Combine(root, "WTSkinManager.exe"));
            ProgramFolder = Installed ? root : local;
            if (Installed)
            {
                Config.InstallDir = File.Exists(Path.Combine(root, "settings.ini")) ? root : Path.Combine(root, "data");
            }
            else
            {
                Config.InstallDir = File.Exists(Path.Combine(local, "settings.ini")) ? local :
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WTSkinManager", "WinUI");
            }
            Config.Load();
            RequestedTheme = Palettes.All[Config.ThemeIndex].Dark ? ApplicationTheme.Dark : ApplicationTheme.Light;
            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            if (!primary)
            {
                Exit();
                return;
            }

            window = new MainWindow();
            var queue = window.DispatcherQueue;
            activationWait = ThreadPool.RegisterWaitForSingleObject(activate,
                (_, _) => queue.TryEnqueue(ActivateExisting), null, Timeout.Infinite, false);
            window.Closed += (_, _) =>
            {
                window = null;
                activationWait.Unregister(null);
                activate.Dispose();
                instance.Dispose();
            };
            window.Activate();
        }

        private void ActivateExisting()
        {
            if (window == null) return;
            if (window.AppWindow.Presenter is OverlappedPresenter presenter &&
                presenter.State == OverlappedPresenterState.Minimized)
                presenter.Restore();
            window.Activate();
        }
    }
}
