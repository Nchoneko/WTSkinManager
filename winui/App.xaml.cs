using System;
using System.IO;
using Microsoft.UI.Xaml;
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows10.0.19041.0")]

namespace WtSkin.WinUI
{
    public partial class App : Application
    {
        private MainWindow window;
        internal static string ProgramFolder { get; private set; }
        internal static bool Installed { get; private set; }

        public App()
        {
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
            window = new MainWindow();
            window.Activate();
        }
    }
}
