using System;
using System.IO;
using Microsoft.UI.Xaml;
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows10.0.19041.0")]

namespace WtSkin.WinUI
{
    public partial class App : Application
    {
        private MainWindow window;
        public App()
        {
            string local = AppContext.BaseDirectory;
            Config.InstallDir = File.Exists(Path.Combine(local, "settings.ini")) ? local :
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WTSkinManager", "WinUI");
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
