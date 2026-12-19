using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using VPM.Services;

namespace VPM
{
    public partial class MainWindow
    {
        private string RepositoryFolder => VarRepository.Folder(_settingsManager.Settings);

        private void RepositoryMenu_Opened(object sender, RoutedEventArgs e)
        {
            RepositoryPathItem.Header = string.IsNullOrEmpty(_selectedFolder)
                ? "请先选择 VaM 根目录" : RepositoryFolder.Replace("_", "__");
            ResetRepositoryItem.IsEnabled = !string.IsNullOrEmpty(_settingsManager.Settings.VarRepositoryFolder);
        }

        private void SelectRepository_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_selectedFolder))
            {
                MessageBox.Show(this, "请先在「文件操作」中选择 VaM 根目录。", "VAR 仓库");
                return;
            }
            if (_isLoadingPackages)
            {
                MessageBox.Show(this, "请等当前扫描结束后再切换仓库。", "VAR 仓库");
                return;
            }

            var settings = _settingsManager.Settings;
            var previous = settings.VarRepositoryFolder;
            var consolidated = settings.WhitelistLibraryConsolidated;
            try
            {
                string folder = "";
                if (sender != ResetRepositoryItem)
                {
                    var picker = new OpenFolderDialog
                    {
                        Title = "选择全部 VAR 包的仓库（自动扫描子目录）",
                        InitialDirectory = Directory.Exists(RepositoryFolder) ? RepositoryFolder : _selectedFolder
                    };
                    if (picker.ShowDialog(this) != true) return;
                    folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(picker.FolderName));
                    VarRepository.Validate(_selectedFolder, folder);
                    if (folder.Equals(VarRepository.Default(_selectedFolder), StringComparison.OrdinalIgnoreCase))
                        folder = "";
                }
                if (string.Equals(previous, folder, StringComparison.OrdinalIgnoreCase)) return;
                settings.VarRepositoryFolder = folder;
                settings.WhitelistLibraryConsolidated = false;
                _settingsManager.SaveSettingsImmediate();
            }
            catch (Exception ex)
            {
                settings.VarRepositoryFolder = previous;
                settings.WhitelistLibraryConsolidated = consolidated;
                MessageBox.Show(this, ex.Message, "无法更改 VAR 仓库", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            InitializePackageFileManager(repositoryOnly: true);
            RefreshScanStatusChrome();
            RefreshPackages();
        }
    }
}
