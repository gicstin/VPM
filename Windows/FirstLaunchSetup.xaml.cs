using System;
using System.IO;
using System.Windows;
using VPM.Models;

namespace VPM
{
    public partial class FirstLaunchSetup : Window
    {
        private string _selectedPath = null;

        public string SelectedGamePath => _selectedPath;

        public FirstLaunchSetup()
        {
            InitializeComponent();
            
            // Try to auto-detect game folder
            TryAutoDetectGameFolder();
        }

        /// <summary>
        /// Attempts to auto-detect if the application is inside a VaM game folder
        /// </summary>
        private void TryAutoDetectGameFolder()
        {
            try
            {
                // Get the directory where the application is running
                string appDirectory = AppDomain.CurrentDomain.BaseDirectory;
                
                // Check if we're in the game folder by looking for VaM.exe and AddonPackages folder
                string vamExePath = Path.Combine(appDirectory, "VaM.exe");
                string addonPackagesPath = Path.Combine(appDirectory, "AddonPackages");
                
                if (File.Exists(vamExePath) && Directory.Exists(addonPackagesPath))
                {
                    // We're inside the game folder!
                    _selectedPath = appDirectory;
                    
                    // Show the auto-detected panel
                    AutoDetectedPanel.Visibility = Visibility.Visible;
                    DetectedPathText.Text = $"📝 {_selectedPath}";
                    
                    // Update manual selection title
                    ManualSelectionTitle.Text = "或选择其他目录";
                    
                    // Enable continue button
                    ContinueButton.IsEnabled = true;
                    StatusText.Text = "✓ 可使用检测到的目录继续";
                }
                else
                {
                    // Not in game folder, check parent directory as well
                    DirectoryInfo parentDir = Directory.GetParent(appDirectory);
                    if (parentDir != null)
                    {
                        string parentVamExe = Path.Combine(parentDir.FullName, "VaM.exe");
                        string parentAddonPackages = Path.Combine(parentDir.FullName, "AddonPackages");
                        
                        if (File.Exists(parentVamExe) && Directory.Exists(parentAddonPackages))
                        {
                            // Parent directory is the game folder
                            _selectedPath = parentDir.FullName;
                            
                            AutoDetectedPanel.Visibility = Visibility.Visible;
                            DetectedPathText.Text = $"📝 {_selectedPath}";
                            ManualSelectionTitle.Text = "或选择其他目录";
                            
                            ContinueButton.IsEnabled = true;
                            StatusText.Text = "✓ 可使用检测到的目录继续";
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Auto-detection failed, user will need to select manually
            }
        }

        /// <summary>
        /// Validates if the selected path is a valid VaM game folder
        /// </summary>
        private bool ValidateGameFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return false;

            string vamExePath = Path.Combine(path, "VaM.exe");
            string addonPackagesPath = Path.Combine(path, "AddonPackages");

            return File.Exists(vamExePath) && Directory.Exists(addonPackagesPath);
        }

        private void UseDetectedPath_Click(object sender, RoutedEventArgs e)
        {
            // User confirmed the auto-detected path
            DialogResult = true;
            Close();
        }

        private void BrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            // Use FolderBrowserDialog (Windows Forms) for better folder selection
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "选择包含 VaM.exe 和 AddonPackages 的 VaM 游戏目录";
                dialog.ShowNewFolderButton = false;

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    string selectedPath = dialog.SelectedPath;

                    if (ValidateGameFolder(selectedPath))
                    {
                        _selectedPath = selectedPath;

                        // Show selected path
                        SelectedPathBorder.Visibility = Visibility.Visible;
                        SelectedPathText.Text = selectedPath;

                        // Enable continue button
                        ContinueButton.IsEnabled = true;
                        StatusText.Text = "✓ 已选择有效的游戏目录";
                    }
                    else
                    {
                        MessageBox.Show(
                            "所选目录不是有效的 VaM 游戏目录。\n\n" +
                            "请选择包含以下内容的目录\n" +
                            "• VaM.exe\n" +
                            "• AddonPackages 文件夹",
                            "游戏目录无效",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);

                        StatusText.Text = "目录无效，请重新选择。";
                    }
                }
            }
        }

        private void Continue_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_selectedPath) && ValidateGameFolder(_selectedPath))
            {
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show(
                    "请先选择有效的 VaM 游戏目录。",
                    "未选择目录",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
    }
}

