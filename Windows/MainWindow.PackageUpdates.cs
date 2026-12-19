using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using VPM.Models;
using VPM.Services;

namespace VPM
{
    /// <summary>
    /// Package update checking functionality for MainWindow
    /// </summary>
    public partial class MainWindow
    {
        #region Fields
        
        private PackageUpdateChecker _updateChecker;
        private HubService _hubService;
        private List<string> _availableUpdatePackages;
        private List<PackageUpdateInfo> _cachedUpdateInfo;  // Cache the full update info
        private int _updateCount = 0;
        private System.Threading.SemaphoreSlim _updateCheckSemaphore = new System.Threading.SemaphoreSlim(1, 1);  // Prevent concurrent update checks
        
        #endregion
        
        #region Initialization
        
        /// <summary>
        /// Initializes the update checker service
        /// Should be called after package downloader is initialized
        /// </summary>
        private void InitializeUpdateChecker()
        {
            try
            {
                // Initialize HubService if not already done
                if (_hubService == null)
                {
                    _hubService = new HubService();
                }
                
                _updateChecker = new PackageUpdateChecker(_hubService);
                _availableUpdatePackages = new List<string>();
            }
            catch (Exception)
            {
            }
        }
        
        #endregion
        
        #region Update Checking
        
        /// <summary>
        /// Checks for package updates in the background
        /// This is called automatically after packages are loaded
        /// </summary>
        public async Task CheckForPackageUpdatesAsync()
        {
            try
            {
                // Prevent concurrent update checks - only one can run at a time
                if (!await _updateCheckSemaphore.WaitAsync(0))
                {
                    return;
                }
                
                try
                {
                    // Ensure update checker is initialized
                    if (_updateChecker == null)
                    {
                        InitializeUpdateChecker();
                    }
                    
                    if (_updateChecker == null)
                    {
                        return;
                    }
                    
                    SetStatus(UiText.Get("CheckingForPackageUpdates"));
                
                // Load package source (local links.txt or Hub resources)
                var sourceLoaded = await _updateChecker.LoadPackageSourceAsync();
                if (!sourceLoaded)
                {
                    SetStatus(UiText.Get("FailedToLoadPackageSourceForUpdateChecking"));
                    return;
                }
                
                // Show which source is being used
                if (_updateChecker.IsUsingLocalLinks)
                {
                    SetStatus(UiText.Get("CheckingForUpdatesUsingLocalLinksTxt"));
                }
                else
                {
                    SetStatus(UiText.Get("CheckingForUpdatesUsingHubResources"));
                }
                
                // CRITICAL FIX: Use the UNFILTERED package metadata, not the filtered UI collection!
                // The Packages collection is filtered by UI filters (status, version, etc.)
                // which can exclude the latest versions and cause false update notifications.
                // We need ALL packages that are on disk (both "Loaded" from AddonPackages and 
                // "Available" from AllPackages) to correctly determine what the user has.
                // 
                // Build a dictionary of base package names to their highest on-disk version
                // using the VarMetadata.Version property directly (parsed from meta.json/filename).
                var onDiskVersions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var kvp in _packageManager.PackageMetadata)
                {
                    var metadata = kvp.Value;
                    
                    // Only consider packages that are on disk (Loaded or Available)
                    if (metadata.Status != "Loaded" && metadata.Status != "Available")
                        continue;
                    
                    // Skip corrupted entries; they often have unreliable creator/package parsing
                    if (metadata.IsCorrupted)
                        continue;
                    
                    // Use PackageBaseName if available, otherwise construct from CreatorName.PackageName
                    var baseName = !string.IsNullOrEmpty(metadata.PackageBaseName) 
                        ? metadata.PackageBaseName 
                        : $"{metadata.CreatorName}.{metadata.PackageName}";
                    
                    // Guard against bogus base names (e.g. "Unknown" creator, empty pieces)
                    if (string.IsNullOrWhiteSpace(baseName) ||
                        baseName.StartsWith("Unknown.", StringComparison.OrdinalIgnoreCase) ||
                        baseName.EndsWith(".Unknown", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    
                    var version = metadata.Version;
                    
                    // Keep track of the highest version for each base name
                    if (!onDiskVersions.TryGetValue(baseName, out var currentVersion) || version > currentVersion)
                    {
                        onDiskVersions[baseName] = version;
                    }
                }
                
                // Convert to PackageItem list for the update checker
                // Use the highest version for each base name
                var onDiskPackages = onDiskVersions
                    .Select(kvp => new PackageItem 
                    { 
                        Name = $"{kvp.Key}.{kvp.Value}",
                        Status = "Loaded" // Status doesn't matter for update checking
                    })
                    .ToList();
                
                
                if (onDiskPackages.Count == 0)
                {
                    SetStatus(UiText.Get("NoPackagesToCheckForUpdates"));
                    return;
                }
                
                // Check for updates (all in-memory, no file I/O)
                var updates = await _updateChecker.CheckForUpdatesAsync(onDiskPackages);
                
                // Cache the results
                _cachedUpdateInfo = updates;
                _updateCount = updates.Count;
                _availableUpdatePackages = updates.Select(u => u.PackageName).ToList();
                
                // Update UI
                await Dispatcher.InvokeAsync(() =>
                {
                    // Mark packages in search window if it's open
                    if (_packageDownloadsWindow != null && _packageDownloadsWindow.IsLoaded)
                    {
                        _packageDownloadsWindow.MarkPackagesWithUpdates(_availableUpdatePackages);
                    }
                    
                    UpdateCheckUpdatesButton();
                });
                
                    // Report when the background update check has completed.
                    if (_updateCount > 0)
                    {
                        var sourceInfo = _updateChecker.IsUsingLocalLinks ? UiText.Get("FromLinksTxt") : UiText.Get("FromHub");
                        SetStatus((UiText.IsChinese ? $"发现 {_updateCount} 个可更新的包{sourceInfo}" : $"Found {_updateCount} package update(s) available{sourceInfo}"));
                    }
                    else if (StatusText?.Text?.StartsWith(UiText.Get("CheckingForUpdatesUsing")) == true)
                        SetStatus(UiText.Get("Ready"));
                }
                finally
                {
                    // Release the semaphore to allow next update check
                    _updateCheckSemaphore.Release();
                }
            }
            catch (Exception)
            {
                SetStatus(UiText.Get("ErrorCheckingForUpdates"));
            }
        }
        
        /// <summary>
        /// Updates the Check Updates button text with the update count
        /// </summary>
        private void UpdateCheckUpdatesButton()
        {
            try
            {
                // Button removed from menu - this method is kept for compatibility
            }
            catch (Exception)
            {
            }
        }
        
        /// <summary>
        /// Recalculates the update count after a package has been downloaded
        /// This removes downloaded packages from the cached update list
        /// </summary>
        private async Task RecalculateUpdateCountAsync()
        {
            try
            {
                if (_cachedUpdateInfo == null || _cachedUpdateInfo.Count == 0)
                {
                    return;
                }
                
                // CRITICAL FIX: Use the UNFILTERED package metadata, not the filtered UI collection!
                // Build a lookup of all on-disk packages with their highest versions
                // Both "Loaded" (AddonPackages) and "Available" (AllPackages) are on disk
                // Use VarMetadata.Version and PackageBaseName directly for consistency.
                var onDiskPackageVersions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var kvp in _packageManager.PackageMetadata)
                {
                    var metadata = kvp.Value;
                    
                    if (metadata.Status != "Loaded" && metadata.Status != "Available")
                        continue;
                    
                    if (metadata.IsCorrupted)
                        continue;
                    
                    // Use PackageBaseName if available, otherwise construct from CreatorName.PackageName
                    var baseName = !string.IsNullOrEmpty(metadata.PackageBaseName) 
                        ? metadata.PackageBaseName 
                        : $"{metadata.CreatorName}.{metadata.PackageName}";
                    
                    if (string.IsNullOrWhiteSpace(baseName) ||
                        baseName.StartsWith("Unknown.", StringComparison.OrdinalIgnoreCase) ||
                        baseName.EndsWith(".Unknown", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    
                    var version = metadata.Version;
                    
                    if (version >= 0)
                    {
                        if (!onDiskPackageVersions.TryGetValue(baseName, out var currentVersion) || version > currentVersion)
                        {
                            onDiskPackageVersions[baseName] = version;
                        }
                    }
                }
                
                // Filter out updates for packages that are now on disk with sufficient version
                var remainingUpdates = _cachedUpdateInfo.Where(update =>
                {
                    // Check if this package is now on disk with a version >= online version
                    if (onDiskPackageVersions.TryGetValue(update.BaseName, out var onDiskVersion))
                    {
                        // If the on-disk version is >= online version, this update is no longer needed
                        if (onDiskVersion >= update.OnlineVersion)
                        {
                            return false;
                        }
                    }
                    
                    return true;
                }).ToList();
                
                // Update cached data
                _cachedUpdateInfo = remainingUpdates;
                _updateCount = remainingUpdates.Count;
                _availableUpdatePackages = remainingUpdates.Select(u => u.PackageName).ToList();
                
                // Update UI
                await Dispatcher.InvokeAsync(() =>
                {
                    UpdateCheckUpdatesButton();
                });
            }
            catch (Exception)
            {
            }
        }
        
        #endregion
        
        #region Event Handlers
        
        /// <summary>
        /// Handles the Check Updates toolbar button click
        /// First click: Checks for updates, changes button text, and opens window if updates found
        /// Subsequent clicks: Opens Package Downloads window if updates available
        /// </summary>
        private async void CheckUpdatesToolbar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Button removed from menu - this method is kept for compatibility
                SetStatus(UiText.Get("CheckingForUpdates2"));
                await CheckForPackageUpdatesAsync();
                
                // If no updates found, return early
                if (_availableUpdatePackages == null || _availableUpdatePackages.Count == 0)
                {
                    return;
                }
                
                // Otherwise, button shows results - open downloads window if updates available
                if (_availableUpdatePackages == null || _availableUpdatePackages.Count == 0)
                {
                    CustomMessageBox.Show(UiText.Get("NoUpdatesAvailable"),
                        UiText.Get("NoUpdates"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                // Check if a folder has been selected
                if (string.IsNullOrEmpty(_selectedFolder))
                {
                    CustomMessageBox.Show(
                        UiText.Get("PleaseSelectAVAMRootFolderFirst"),
                        UiText.Get("NoFolderSelected"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                // Ensure package downloader is initialized
                if (_packageDownloader == null)
                {
                    InitializePackageDownloader();
                }

                // Get the AddonPackages folder path
                string addonPackagesFolder = System.IO.Path.Combine(_selectedFolder, "AddonPackages");
                
                // Create or reuse the Package Downloads window
                if (_packageDownloadsWindow == null || !_packageDownloadsWindow.IsLoaded)
                {
                    _packageDownloadsWindow = new PackageSearchWindow(
                        _packageManager,
                        _packageDownloader,
                        _downloadQueueManager,
                        addonPackagesFolder,
                        LoadPackageDownloadListAsync,
                        OnPackageDownloadedFromSearchWindow)
                    {
                        Owner = this
                    };
                }

                // Show and bring to front
                if (!_packageDownloadsWindow.IsVisible)
                {
                    _packageDownloadsWindow.Show();
                }
                else
                {
                    // Restore from minimized state if needed
                    if (_packageDownloadsWindow.WindowState == WindowState.Minimized)
                    {
                        _packageDownloadsWindow.WindowState = WindowState.Normal;
                    }
                    _packageDownloadsWindow.Activate();
                }
                
                // Simply remove version numbers from package names
                // This forces the search to find .latest (highest available version)
                var packageBaseNames = _availableUpdatePackages
                    .Select(packageName => {
                        // Find last dot followed by a number and remove it
                        for (int i = packageName.Length - 1; i >= 0; i--)
                        {
                            if (packageName[i] == '.')
                            {
                                var afterDot = packageName.Substring(i + 1);
                                if (int.TryParse(afterDot, out _))
                                {
                                    // This is a version number, remove it
                                    return packageName.Substring(0, i);
                                }
                                break; // Not a version number, keep the full name
                            }
                        }
                        return packageName; // No version found, keep as is
                    })
                    .Distinct()
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                
                // Append base names and auto-trigger search
                _packageDownloadsWindow.AppendPackageNames(packageBaseNames, autoSearch: true);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error opening downloads window: {ex.Message}", 
                    UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        #endregion
    }
}

