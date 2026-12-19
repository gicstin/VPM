using System;
using System.Diagnostics;
using System.Windows;
using VPM.Services;

namespace VPM.Windows
{
    public partial class UpdateOverviewWindow : Window
    {
        public string VpmReleaseUrl { get; set; }
        public string VpbDownloadUrl { get; set; }

        public UpdateOverviewWindow()
        {
            InitializeComponent();
            DarkTitleBarHelper.Apply(this);
        }

        public void SetVpmStatus(AppUpdateChecker.AppUpdateInfo info)
        {
            if (info.IsUpdateAvailable)
            {
                VpmStatusText.Text = UiText.Get("UpdateAvailable3");
                VpmStatusText.Foreground = System.Windows.Media.Brushes.Green;
                VpmVersionText.Text = $"{info.CurrentVersion} ➜ {info.LatestVersion}";
                VpmVersionText.Visibility = Visibility.Visible;
                VpmUpdateButton.Visibility = Visibility.Visible;
                VpmReleaseUrl = info.ReleaseUrl;
            }
            else
            {
                VpmStatusText.Text = UiText.Get("UpToDate2");
                VpmStatusText.Foreground = System.Windows.Media.Brushes.Gray;
                VpmVersionText.Text = (UiText.IsChinese ? $"版本 {info.CurrentVersion}" : $"Version: {info.CurrentVersion}");
                VpmVersionText.Visibility = Visibility.Visible;
                VpmUpdateButton.Visibility = Visibility.Collapsed;
            }
        }

        public void SetVpbStatus(VpbPluginCheckResult info)
        {
            VpbDetailsText.Text = ""; // Reset details
            
            if (info.IsUpdateAvailable)
            {
                VpbStatusText.Text = UiText.Get("VersionMismatch");
                VpbStatusText.Foreground = System.Windows.Media.Brushes.Orange;
                
                string details = "";
                if (!string.IsNullOrEmpty(info.LocalVersion))
                    details += (UiText.IsChinese ? $"本地 v{info.LocalVersion}  " : $"Local: v{info.LocalVersion}  ");
                
                if (info.RemoteLastModified.HasValue)
                    details += $"GitHub: {info.RemoteLastModified.Value.ToLocalTime():yyyy-MM-dd}";
                
                VpbDetailsText.Text = details.Trim();
                VpbDetailsText.Visibility = Visibility.Visible;
                
                VpbUpdateButton.Visibility = Visibility.Visible;
                VpbUpdateButton.Content = UiText.Get("Sync"); // "Sync" implies matching remote state, up or down
                VpbDownloadUrl = info.DownloadUrl;
            }
            else if (!info.IsInstalled)
            {
                VpbStatusText.Text = UiText.Get("NotInstalled");
                VpbStatusText.Foreground = System.Windows.Media.Brushes.Orange;
                VpbUpdateButton.Content = UiText.Get("Install");
                VpbUpdateButton.Visibility = Visibility.Visible;
                VpbDownloadUrl = info.DownloadUrl;
                VpbDetailsText.Visibility = Visibility.Collapsed;
            }
            else
            {
                VpbStatusText.Text = UiText.Get("UpToDate2");
                VpbStatusText.Foreground = System.Windows.Media.Brushes.Gray;
                VpbUpdateButton.Visibility = Visibility.Collapsed;
                
                string details = "";
                if (!string.IsNullOrEmpty(info.LocalVersion))
                    details += (UiText.IsChinese ? $"本地 v{info.LocalVersion}" : $"Local: v{info.LocalVersion}");
                VpbDetailsText.Text = details;
                VpbDetailsText.Visibility = string.IsNullOrEmpty(details) ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private void VpmUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(VpmReleaseUrl))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = VpmReleaseUrl,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    CustomMessageBox.Show((UiText.IsChinese ? $"打开浏览器失败 {ex.Message}" : $"Failed to open browser: {ex.Message}"), UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void VpbUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            if (Owner is MainWindow mainWindow)
            {
                // Close the overview window first so we don't have stacked update windows
                Close();
                mainWindow.OpenVpbPatcher();
            }
            else if (!string.IsNullOrEmpty(VpbDownloadUrl))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = VpbDownloadUrl, 
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    CustomMessageBox.Show((UiText.IsChinese ? $"打开浏览器失败 {ex.Message}" : $"Failed to open browser: {ex.Message}"), UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
