using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using VPM.Services;

namespace VPM
{
    public partial class MainWindow
    {
        /// <summary>
        /// Opens the cache folder in Windows Explorer
        /// Contains PackageMetadata.cache, PackageImages.cache, and HubResources.cache
        /// </summary>
        private void OpenCacheFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var cacheDir = _packageManager.GetCacheDirectory();
                
                if (!Directory.Exists(cacheDir))
                {
                    Directory.CreateDirectory(cacheDir);
                }
                
                Process.Start(new ProcessStartInfo
                {
                    FileName = cacheDir,
                    UseShellExecute = true,
                    Verb = "open"
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"打开缓存目录失败 {ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Clears all metadata cache and reloads packages
        /// </summary>
        private void ClearAllMetadataCache_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "确定清除全部元数据缓存吗？下次加载将重新解析所有包。\n\n重启 VPM 后生效。",
                    "清除元数据缓存",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.OK)
                {
                    _packageManager.ClearMetadataCache();
                    MessageBox.Show(
                        "已清除元数据缓存。请重启 VPM 重新加载资源包。",
                        "缓存已清除",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清除元数据缓存失败 {ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Clears the Hub resources cache (packages.json binary cache)
        /// Forces a fresh download from Hub on next access
        /// </summary>
        private void ClearHubCache_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "Clear Hub resources cache? This will force a fresh download of the Hub packages index on next access.\n\nThis is useful if you're experiencing issues with package updates or Hub browsing.",
                    "清除 Hub 缓存",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.OK)
                {
                    // Create a temporary HubService to access the cache
                    using var hubService = new HubService();
                    var cleared = hubService.ClearResourcesCache();
                    
                    if (cleared)
                    {
                        MessageBox.Show(
                            "Hub resources cache cleared successfully.\n\nThe Hub packages index will be downloaded fresh on next access.",
                            "缓存已清除",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show(
                            "Hub cache was already empty or could not be cleared.",
                            "Cache Status",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error clearing Hub cache: {ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Gets Hub cache statistics for display
        /// </summary>
        private string GetHubCacheStatistics()
        {
            try
            {
                using var hubService = new HubService();
                var stats = hubService.GetCacheStatistics();
                
                if (stats == null)
                    return "Hub cache: Not initialized";
                
                return $"Hub cache: {stats.PackageCount:N0} packages, {stats.CacheSizeFormatted}, " +
                       $"{stats.ConditionalHitRate:F0}% conditional hits";
            }
            catch
            {
                return "Hub cache: Unable to read statistics";
            }
        }
    }
}

