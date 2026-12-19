using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using VPM.Models;
using VPM.Services;

namespace VPM
{
    /// <summary>
    /// UI management functionality for MainWindow
    /// </summary>
    public partial class MainWindow
    {
        private bool _settingsPropertyChangedHooked;
        private bool _uiScaleHooked;
        private string _selectedFolder = "";
        private string _currentTheme = "System";
        
        // Cache for dependents count calculation to avoid O(n²) recalculation
        private Dictionary<string, int> _cachedDependentsCount = null;
        private int _cachedPackageMetadataVersion = -1;
        
        // Track whether packages are currently loading
        private bool _isLoadingPackages = false;
        
        // MEMORY FIX: Cache PackageItem objects to prevent recreating them on every filter
        // Key is MetadataKey, value is the cached PackageItem
        // Using ConcurrentDictionary for thread-safe parallel access
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, PackageItem> _packageItemCache = new(StringComparer.OrdinalIgnoreCase);
        
        // Cache for playlist tags
        private Dictionary<string, string> _playlistTagsCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private string GetBasePackageKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            int hashIndex = key.IndexOf('#');
            string baseKey = hashIndex >= 0 ? key.Substring(0, hashIndex) : key;

            // Handle keys that are paths - match by filename to support moving files
            try
            {
                if (baseKey.IndexOf(Path.DirectorySeparatorChar) >= 0 || baseKey.IndexOf(Path.AltDirectorySeparatorChar) >= 0)
                {
                    return Path.GetFileName(baseKey);
                }
            }
            catch
            {
                // Ignore invalid path characters
            }

            return baseKey;
        }

        public void UpdatePlaylistTagsCache()
        {
            _playlistTagsCache.Clear();
            var playlists = _settingsManager?.Settings?.Playlists;
            if (playlists == null) return;

            // IMPORTANT: P1/P2/... are positional labels and must follow current SortOrder
            var orderedPlaylists = playlists
                .OrderBy(p => p?.SortOrder ?? int.MaxValue)
                .ToList();

            for (int i = 0; i < orderedPlaylists.Count; i++)
            {
                var playlist = orderedPlaylists[i];
                if (playlist == null)
                    continue;

                string tag = $"P{i + 1}";
                foreach (var packageKey in playlist.PackageKeys)
                {
                    string baseKey = GetBasePackageKey(packageKey);
                    
                    if (_playlistTagsCache.TryGetValue(baseKey, out var existingTags))
                    {
                        // Avoid duplicate tags if multiple keys map to same base key
                        if (!existingTags.Contains(tag))
                        {
                            _playlistTagsCache[baseKey] = existingTags + " " + tag;
                        }
                    }
                    else
                    {
                        _playlistTagsCache[baseKey] = tag;
                    }
                }
            }
            
            // Update existing cached items
            foreach (var item in _packageItemCache.Values)
            {
                string baseKey = GetBasePackageKey(item.MetadataKey);
                item.PlaylistTags = _playlistTagsCache.TryGetValue(baseKey, out var tags) ? tags : "";
            }

            // Provide playlist cache to FilterManager so filtering can work on VarMetadata
            if (_filterManager != null)
            {
                _filterManager.PlaylistTagsCache = _playlistTagsCache;
            }
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e?.PropertyName != nameof(AppSettings.CheckForAppUpdates))
            {
                return;
            }

            var settings = _settingsManager?.Settings;
            if (settings == null)
            {
                return;
            }

            Dispatcher.Invoke(() =>
            {
                if (CheckForAppUpdatesMenuItem != null)
                {
                    CheckForAppUpdatesMenuItem.IsChecked = settings.CheckForAppUpdates;
                }
            });
        }

        private int _packageItemCacheVersion = -1;
        private string _cachedDestinationNamesHash = "";  // Hash of destination names to detect renames
        
        // MEMORY FIX: Cancellation token for filter operations to prevent accumulating tasks
        private System.Threading.CancellationTokenSource _filterCts;

        // Windows API for dark title bar
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, uint attr, ref int attrValue, int attrSize);
        
        private const uint DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const uint DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        #region Selection Preservation
        
        /// <summary>
        /// SELECTION PRESERVATION SYSTEM - READ THIS BEFORE MODIFYING
        /// 
        /// This system ensures user selections persist across all UI operations.
        /// 
        /// ARCHITECTURE:
        /// 1. Capture selections by package name (not object reference)
        /// 2. Perform operations that may modify the DataGrid
        /// 3. Restore selections using Background priority (happens AFTER all other UI updates)
        /// 
        /// WHEN TO USE:
        /// - Use ExecuteWithPreservedSelections() for synchronous operations that call ApplyFilters()
        /// - Use ExecuteWithPreservedSelectionsAsync() for async operations
        /// - For Items.Refresh() calls: capture before refresh, restore with Background priority
        /// - For operations that modify the package list: capture AFTER modifications, restore last
        /// 
        /// CRITICAL RULES:
        /// 1. Always clear selections before restoring (prevents accumulation)
        /// 2. Use Background priority for restoration (ensures it happens LAST)
        /// 3. Capture selections AFTER list modifications (SyncPackageDisplayWithFilters, etc.)
        /// 4. Never capture inside a Dispatcher block that continues after scheduling restoration
        /// 
        /// EXAMPLES:
        /// 
        /// Simple operation with ApplyFilters():
        ///   ExecuteWithPreservedSelections(() => {
        ///       // modify data
        ///       ApplyFilters(); // rebuilds list
        ///   });
        /// 
        /// Items.Refresh() pattern:
        ///   var selectedNames = PreserveDataGridSelections();
        ///   PackageDataGrid.Items.Refresh();
        ///   Dispatcher.BeginInvoke(() => RestoreDataGridSelections(selectedNames), Background);
        /// 
        /// Complex async with list modifications:
        ///   await Dispatcher.InvokeAsync(() => {
        ///       selectedNames = PreserveDataGridSelections();
        ///       Items.Refresh();
        ///       SyncPackageDisplayWithFilters(); // may add/remove items
        ///   }, Normal);
        ///   await Dispatcher.InvokeAsync(() => {
        ///       RestoreDataGridSelections(selectedNames);
        ///   }, Background);
        /// </summary>
        
        /// <summary>
        /// Preserves current selections in the DataGrid and returns a list of selected package names.
        /// Thread-safe with null checks.
        /// </summary>
        private List<string> PreserveDataGridSelections()
        {
            if (PackageDataGrid?.SelectedItems == null)
                return [];
                
            return [.. PackageDataGrid.SelectedItems.Cast<PackageItem>()
                .Select(p => p.Name)];
        }
        
        /// <summary>
        /// Restores selections in the DataGrid based on package names.
        /// Uses HashSet for O(1) lookup performance.
        /// IMPORTANT: Clears existing selections first to prevent accumulation.
        /// Suppresses selection events during restoration to prevent heavy processing.
        /// </summary>
        private void RestoreDataGridSelections(List<string> selectedPackageNames)
        {
            if (PackageDataGrid == null || selectedPackageNames == null || selectedPackageNames.Count == 0)
                return;
            
            var selectedNamesSet = new HashSet<string>(selectedPackageNames, StringComparer.OrdinalIgnoreCase);
            
            try
            {
                // Suppress selection events during restoration to prevent image loading and other heavy operations
                _suppressSelectionEvents = true;
                
                PackageDataGrid.SelectedItems.Clear();
                
                foreach (var item in PackageDataGrid.Items)
                {
                    if (item is PackageItem package && selectedNamesSet.Contains(package.Name))
                    {
                        PackageDataGrid.SelectedItems.Add(package);
                        selectedNamesSet.Remove(package.Name);
                        
                        if (selectedNamesSet.Count == 0)
                            break;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                // Re-enable selection events after restoration
                _suppressSelectionEvents = false;
            }
        }
        
        /// <summary>
        /// Executes a synchronous action while preserving DataGrid selections.
        /// Use this for operations that call ApplyFilters() or modify the package list.
        /// Restoration happens with Background priority to ensure it occurs AFTER all UI updates.
        /// </summary>
        private void ExecuteWithPreservedSelections(Action action)
        {
            var selectedNames = PreserveDataGridSelections();
            var selectedDeps = PreserveDependenciesDataGridSelections();
            _suppressSelectionEvents = true;
            
            try
            {
                action();
            }
            finally
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        RestoreDataGridSelections(selectedNames);
                        
                        // Ensure dependencies display is updated to match restored selection
                        RefreshDependenciesDisplay();
                        
                        // Restore dependencies selection
                        RestoreDependenciesDataGridSelections(selectedDeps);
                    }
                    finally
                    {
                        _suppressSelectionEvents = false;
                    }
                }), System.Windows.Threading.DispatcherPriority.Background);
            }
        }
        
        /// <summary>
        /// Executes an async action while preserving DataGrid selections.
        /// Use this for async operations that need selection preservation.
        /// Restoration happens with Background priority to ensure it occurs AFTER all UI updates.
        /// </summary>
        private async Task ExecuteWithPreservedSelectionsAsync(Func<Task> action)
        {
            var selectedNames = PreserveDataGridSelections();
            var selectedDeps = PreserveDependenciesDataGridSelections();
            _suppressSelectionEvents = true;
            
            try
            {
                await action();
            }
            finally
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        RestoreDataGridSelections(selectedNames);
                        
                        // Ensure dependencies display is updated to match restored selection
                        RefreshDependenciesDisplay();
                        
                        // Restore dependencies selection
                        RestoreDependenciesDataGridSelections(selectedDeps);
                    }
                    finally
                    {
                        _suppressSelectionEvents = false;
                    }
                }, System.Windows.Threading.DispatcherPriority.Background);
            }
        }
        
        /// <summary>
        /// Preserves current selections in the DependenciesDataGrid and returns a list of selected dependency names.
        /// Thread-safe with null checks.
        /// </summary>
        private List<string> PreserveDependenciesDataGridSelections()
        {
            if (DependenciesDataGrid?.SelectedItems == null)
                return [];
                
            return [.. DependenciesDataGrid.SelectedItems.Cast<DependencyItem>()
                .Select(d => d.DisplayName)];
        }
        
        /// <summary>
        /// Restores selections in the DependenciesDataGrid based on dependency names.
        /// Uses HashSet for O(1) lookup performance.
        /// IMPORTANT: Clears existing selections first to prevent accumulation.
        /// </summary>
        private void RestoreDependenciesDataGridSelections(List<string> selectedDependencyNames)
        {
            if (DependenciesDataGrid == null || selectedDependencyNames == null || selectedDependencyNames.Count == 0)
                return;
            
            var selectedNamesSet = new HashSet<string>(selectedDependencyNames, StringComparer.OrdinalIgnoreCase);
            
            try
            {
                DependenciesDataGrid.SelectedItems.Clear();
                
                foreach (var item in DependenciesDataGrid.Items)
                {
                    if (item is DependencyItem dependency && selectedNamesSet.Contains(dependency.DisplayName))
                    {
                        DependenciesDataGrid.SelectedItems.Add(dependency);
                        selectedNamesSet.Remove(dependency.DisplayName);
                        
                        if (selectedNamesSet.Count == 0)
                            break;
                    }
                }
            }
            catch
            {
            }
        }
        
        #endregion

        #region Console Window Management
        
        private void InitializeConsoleWindow()
        {
            string exeDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string consoleFilePath = Path.Combine(exeDirectory, ".console");
            bool shouldShowConsole = File.Exists(consoleFilePath);
            
            var consoleWindow = GetConsoleWindow();
            
            if (consoleWindow == IntPtr.Zero)
            {
                if (shouldShowConsole)
                {
                    if (AllocConsole())
                    {
                        Console.SetOut(new System.IO.StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
                        Console.SetError(new System.IO.StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
                        
                        Console.WriteLine("VPM - Debug Console");
                        Console.WriteLine("Console initialized. Debug messages will appear here.");
                        Console.WriteLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
                    }
                }
            }
            else
            {
                ShowWindow(consoleWindow, shouldShowConsole ? SW_SHOW : SW_HIDE);
            }
        }
        
        #endregion

        #region Theme Management

        private void SwitchTheme(string themeName)
        {
            try
            {
                _currentTheme = themeName;
                
                // Update settings (this will trigger auto-save)
                _settingsManager.Settings.Theme = themeName;
                
                // Clear existing theme resources
                Application.Current.Resources.MergedDictionaries.Clear();
                
                // Load the appropriate theme
                var themeUri = themeName switch
                {
                    "Light" => new Uri("Themes/LightTheme.xaml", UriKind.Relative),
                    "Dark" => new Uri("Themes/DarkTheme.xaml", UriKind.Relative),
                    _ => new Uri("Themes/DarkTheme.xaml", UriKind.Relative) // Default to dark
                };
                
                var themeDict = new ResourceDictionary { Source = themeUri };
                Application.Current.Resources.MergedDictionaries.Add(themeDict);
                
                // Update menu checkmarks
                UpdateThemeMenuItems();
                
                // Apply dark title bar for dark theme
                if (themeName == "Dark")
                {
                    ApplyDarkTitleBar();
                }
                
                SetStatus($"Switched to {themeName} theme");
            }
            catch (Exception)
            {
            }
        }

        private void UpdateThemeMenuItems()
        {
            try
            {
                // Update menu item checkmarks based on current theme
                if (LightThemeMenuItem is not null)
                    LightThemeMenuItem.IsChecked = _currentTheme == "Light";
                
                if (DarkThemeMenuItem is not null)
                    DarkThemeMenuItem.IsChecked = _currentTheme == "Dark";
                
                if (SystemThemeMenuItem is not null)
                    SystemThemeMenuItem.IsChecked = _currentTheme == "System";
            }
            catch (Exception)
            {
            }
        }

        private void HookUiScale()
        {
            if (_uiScaleHooked)
                return;
            UiScaleService.Bind(_settingsManager);
            UiScaleService.ScaleChanged += OnUiScaleChanged;
            _uiScaleHooked = true;
        }

        private void OnUiScaleChanged(double scale)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnUiScaleChanged(scale)));
                return;
            }

            UpdateUiScaleMenuItems();
            SetStatus("UI scale " + UiScaleLevels.FormatPercent(scale));
        }

        private void UpdateUiScaleMenuItems()
        {
            var scale = UiScaleService.Current;
            SetUiScaleMenuChecked(UiScale50MenuItem, 0.5, scale);
            SetUiScaleMenuChecked(UiScale75MenuItem, 0.75, scale);
            SetUiScaleMenuChecked(UiScale100MenuItem, 1.0, scale);
            SetUiScaleMenuChecked(UiScale125MenuItem, 1.25, scale);
            SetUiScaleMenuChecked(UiScale150MenuItem, 1.5, scale);

            if (UiScaleLargerMenuItem is not null)
                UiScaleLargerMenuItem.IsEnabled = UiScaleLevels.CanIncrease(scale);
            if (UiScaleSmallerMenuItem is not null)
                UiScaleSmallerMenuItem.IsEnabled = UiScaleLevels.CanDecrease(scale);

            if (StatusUiScaleText != null)
            {
                bool isDefault = Math.Abs(scale - UiScaleLevels.Default) < 0.0001;
                StatusUiScaleText.Visibility = isDefault ? Visibility.Collapsed : Visibility.Visible;
                StatusUiScaleText.Text = "UI " + UiScaleLevels.FormatPercent(scale);

                if (StatusUiScaleText.ContextMenu != null)
                {
                    foreach (var item in StatusUiScaleText.ContextMenu.Items)
                    {
                        if (item is MenuItem menuItem && TryParseUiScaleTag(menuItem.Tag, out var itemScale))
                            menuItem.IsChecked = Math.Abs(itemScale - scale) < 0.0001;
                    }
                }
            }
        }

        private static void SetUiScaleMenuChecked(MenuItem item, double itemScale, double current)
        {
            if (item is not null)
                item.IsChecked = Math.Abs(itemScale - current) < 0.0001;
        }

        private void ApplyDarkTitleBar()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    int darkMode = 1;
                    // Try Windows 11/10 20H1+ attribute first, then fall back to older Windows 10 attribute
                    if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int)) != 0)
                    {
                        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref darkMode, sizeof(int));
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        #endregion

        #region Settings Management

        /// <summary>
        /// Applies loaded settings to UI elements
        /// </summary>
        private void ApplySettingsToUI()
        {
            UpdatePlaylistTagsCache();
            var settings = _settingsManager.Settings;
            
            // Apply theme
            SwitchTheme(settings.Theme);

            HookUiScale();
            UiScaleService.ApplyToWindow(this);
            UpdateUiScaleMenuItems();
            
            // Apply selected folder
            _selectedFolder = settings.SelectedFolder;
            
            // Apply image columns
            ImageColumns = settings.ImageColumns;
            
            // Apply image match width setting
            ImageMatchWidth = settings.ImageMatchWidth;
            
            // Apply cascade filtering setting
            _cascadeFiltering = settings.CascadeFiltering;
            
            // Apply hide archived packages setting
            if (_filterManager != null)
            {
                _filterManager.HideArchivedPackages = settings.HideArchivedPackages;
            }
            // Update menu items to show current state
            UpdateHideArchivedMenuItems(settings.HideArchivedPackages);

            // Update app update menu item
            if (CheckForAppUpdatesMenuItem != null)
            {
                CheckForAppUpdatesMenuItem.IsChecked = settings.CheckForAppUpdates;
            }
            // Update integrations menu items
            if (BrowserAssistIntegrationMenuItem != null)
            {
                BrowserAssistIntegrationMenuItem.IsChecked = settings.BrowserAssistIntegration;
            }

            if (VpbLookSearchMenuItem != null)
            {
                VpbLookSearchMenuItem.IsChecked = settings.VpbLookSearchEnabled;
            }

            if (VpbLookTagSearchMenuItem != null)
            {
                VpbLookTagSearchMenuItem.IsChecked = settings.VpbLookTagSearchEnabled;
            }

            if (VpbHubTagsMenuItem != null)
            {
                VpbHubTagsMenuItem.IsChecked = settings.VpbHubTagsEnabled;
            }

            if (VpbHubCategoryOverrideMenuItem != null)
            {
                VpbHubCategoryOverrideMenuItem.IsChecked = settings.VpbHubCategoryOverrideEnabled;
            }

            ApplyVpbLookSearchSettings();

            if (!_settingsPropertyChangedHooked && settings != null)
            {
                settings.PropertyChanged += Settings_PropertyChanged;
                _settingsPropertyChangedHooked = true;
            }
            
            // Set DataContext for filter grid to enable height bindings
            if (FilterGrid != null)
            {
                FilterGrid.DataContext = settings;
                
                // Apply filter visibility states
                ApplyFilterVisibilityStates(settings);
                
                // Apply saved filter positions
                ApplyFilterPositions();
                
                
                // Ensure the ScrollViewer can scroll to show content
                var scrollViewer = FilterGrid.Parent as ScrollViewer;
                if (scrollViewer != null)
                {
                    // Small delay to ensure layout is complete
                    Dispatcher.BeginInvoke(new Action(() => 
                    {
                        scrollViewer.ScrollToTop();
                    }), System.Windows.Threading.DispatcherPriority.Loaded);
                }
            }

            RefreshVpbToolbarChrome();
        }

        /// <summary>Custom mode keeps the package filter container so VPB rating/tag lists stay available, but hides every other package section.</summary>
        private void SetPackageFilterSectionsForMode()
        {
            if (PackageFiltersContainer == null) return;
            bool customOnlyVpb = _currentContentMode == "Custom";
            bool hubTagsOff = _settingsManager?.Settings != null && !_settingsManager.Settings.VpbHubTagsEnabled;
            foreach (var child in PackageFiltersContainer.Children.OfType<FrameworkElement>())
            {
                bool isVpb = child.Name == "VpbRatingFilterSection" || child.Name == "VpbTagFilterSection";

                if (hubTagsOff && child.Name == "VpbHubTagFilterSection")
                {
                    child.Visibility = System.Windows.Visibility.Collapsed;
                    continue;
                }

                child.Visibility = customOnlyVpb && !isVpb
                    ? System.Windows.Visibility.Collapsed
                    : System.Windows.Visibility.Visible;
            }
        }

        /// <summary>
        /// Applies filter visibility states from settings
        /// </summary>
        private void ApplyFilterVisibilityStates(AppSettings settings)
        {
            // First, ensure the correct filter container is visible based on mode
            if (PackageFiltersContainer != null)
                PackageFiltersContainer.Visibility = (_currentContentMode == "Packages" || _currentContentMode == "Custom") ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            if (SceneFiltersContainer != null)
                SceneFiltersContainer.Visibility = (_currentContentMode == "Scenes") ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            if (PresetFiltersContainer != null)
                PresetFiltersContainer.Visibility = (_currentContentMode == "Presets" || _currentContentMode == "Custom") ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

            SetPackageFilterSectionsForMode();
            
            // Only apply package filters in Packages mode
            if (_currentContentMode == "Packages")
            {
                // Date Filter
                if (DateFilterList != null && DateFilterToggleButton != null)
                {
                    DateFilterList.Visibility = settings.DateFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    DateFilterToggleButton.Content = "➖";
                }
                
                // Status Filter
                if (StatusFilterList != null && StatusFilterToggleButton != null)
                {
                    StatusFilterList.Visibility = settings.StatusFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    StatusFilterToggleButton.Content = "➕";
                }
                
                // Content Types Filter
                if (ContentTypesList != null && ContentTypesFilterTextBoxGrid != null && ContentTypesFilterCollapsedGrid != null)
                {
                    ContentTypesList.Visibility = settings.ContentTypesFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    ContentTypesFilterTextBoxGrid.Visibility = settings.ContentTypesFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    ContentTypesFilterCollapsedGrid.Visibility = settings.ContentTypesFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Creators Filter
                if (CreatorsList != null && CreatorsFilterTextBoxGrid != null && CreatorsFilterCollapsedGrid != null)
                {
                    CreatorsList.Visibility = settings.CreatorsFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    CreatorsFilterTextBoxGrid.Visibility = settings.CreatorsFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    CreatorsFilterCollapsedGrid.Visibility = settings.CreatorsFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // License Type Filter
                if (LicenseTypeList != null && LicenseTypeFilterTextBoxGrid != null && LicenseTypeFilterCollapsedGrid != null)
                {
                    LicenseTypeList.Visibility = settings.LicenseTypeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    LicenseTypeFilterTextBoxGrid.Visibility = settings.LicenseTypeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    LicenseTypeFilterCollapsedGrid.Visibility = settings.LicenseTypeFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // File Size Filter
                if (FileSizeFilterList != null && FileSizeFilterExpandedGrid != null && FileSizeFilterCollapsedGrid != null)
                {
                    FileSizeFilterList.Visibility = settings.FileSizeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    FileSizeFilterExpandedGrid.Visibility = settings.FileSizeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    FileSizeFilterCollapsedGrid.Visibility = settings.FileSizeFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }

                // Playlists Filter
                if (PlaylistsFilterList != null && PlaylistsFilterExpandedGrid != null && PlaylistsFilterCollapsedGrid != null)
                {
                    PlaylistsFilterList.Visibility = settings.PlaylistsFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PlaylistsFilterExpandedGrid.Visibility = settings.PlaylistsFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PlaylistsFilterCollapsedGrid.Visibility = settings.PlaylistsFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }

                if (VpbRatingFilterList != null && VpbRatingFilterExpandedGrid != null && VpbRatingFilterCollapsedGrid != null)
                {
                    VpbRatingFilterList.Visibility = settings.VpbRatingFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbRatingFilterExpandedGrid.Visibility = settings.VpbRatingFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbRatingFilterCollapsedGrid.Visibility = settings.VpbRatingFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }

                if (VpbTagFilterList != null && VpbTagFilterExpandedGrid != null && VpbTagFilterCollapsedGrid != null)
                {
                    VpbTagFilterList.Visibility = settings.VpbTagFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbTagFilterExpandedGrid.Visibility = settings.VpbTagFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbTagFilterCollapsedGrid.Visibility = settings.VpbTagFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }

                if (VpbLookFilterList != null && VpbLookFilterExpandedGrid != null && VpbLookFilterCollapsedGrid != null)
                {
                    VpbLookFilterList.Visibility = settings.VpbLookFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbLookFilterExpandedGrid.Visibility = settings.VpbLookFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbLookFilterCollapsedGrid.Visibility = settings.VpbLookFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }

                if (VpbHubCategoryFilterList != null && VpbHubCategoryFilterExpandedGrid != null && VpbHubCategoryFilterCollapsedGrid != null)
                {
                    VpbHubCategoryFilterList.Visibility = settings.VpbHubCategoryFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbHubCategoryFilterExpandedGrid.Visibility = settings.VpbHubCategoryFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbHubCategoryFilterCollapsedGrid.Visibility = settings.VpbHubCategoryFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }

                if (VpbHubTagFilterList != null && VpbHubTagFilterExpandedGrid != null && VpbHubTagFilterCollapsedGrid != null)
                {
                    VpbHubTagFilterList.Visibility = settings.VpbHubTagFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbHubTagFilterExpandedGrid.Visibility = settings.VpbHubTagFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbHubTagFilterCollapsedGrid.Visibility = settings.VpbHubTagFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Subfolders Filter
                if (SubfoldersFilterList != null && SubfoldersFilterTextBoxGrid != null && SubfoldersFilterCollapsedGrid != null)
                {
                    SubfoldersFilterList.Visibility = settings.SubfoldersFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SubfoldersFilterTextBoxGrid.Visibility = settings.SubfoldersFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SubfoldersFilterCollapsedGrid.Visibility = settings.SubfoldersFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Damaged Filter
                if (DamagedFilterList != null && DamagedFilterExpandedGrid != null && DamagedFilterCollapsedGrid != null)
                {
                    DamagedFilterList.Visibility = settings.DamagedFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    DamagedFilterExpandedGrid.Visibility = settings.DamagedFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    DamagedFilterCollapsedGrid.Visibility = settings.DamagedFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Destinations Filter
                if (DestinationsFilterList != null && DestinationsFilterTextBoxGrid != null && DestinationsFilterCollapsedGrid != null)
                {
                    DestinationsFilterList.Visibility = settings.DestinationsFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    DestinationsFilterTextBoxGrid.Visibility = settings.DestinationsFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    DestinationsFilterCollapsedGrid.Visibility = settings.DestinationsFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
            }
            
            if (_currentContentMode == "Packages" || _currentContentMode == "Custom")
            {
                if (VpbRatingFilterList != null && VpbRatingFilterExpandedGrid != null && VpbRatingFilterCollapsedGrid != null)
                {
                    VpbRatingFilterList.Visibility = settings.VpbRatingFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbRatingFilterExpandedGrid.Visibility = settings.VpbRatingFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbRatingFilterCollapsedGrid.Visibility = settings.VpbRatingFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }

                if (VpbTagFilterList != null && VpbTagFilterExpandedGrid != null && VpbTagFilterCollapsedGrid != null)
                {
                    VpbTagFilterList.Visibility = settings.VpbTagFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbTagFilterExpandedGrid.Visibility = settings.VpbTagFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    VpbTagFilterCollapsedGrid.Visibility = settings.VpbTagFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
            }
            
            // Only apply scene filters in Scenes mode
            if (_currentContentMode == "Scenes")
            {
                // Scene Type Filter
                if (SceneTypeFilterList != null && SceneTypeFilterTextBoxGrid != null && SceneTypeFilterCollapsedGrid != null)
                {
                    SceneTypeFilterList.Visibility = settings.SceneTypeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneTypeFilterTextBoxGrid.Visibility = settings.SceneTypeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneTypeFilterCollapsedGrid.Visibility = settings.SceneTypeFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Scene Creator Filter
                if (SceneCreatorFilterList != null && SceneCreatorFilterTextBoxGrid != null && SceneCreatorFilterCollapsedGrid != null)
                {
                    SceneCreatorFilterList.Visibility = settings.SceneCreatorFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneCreatorFilterTextBoxGrid.Visibility = settings.SceneCreatorFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneCreatorFilterCollapsedGrid.Visibility = settings.SceneCreatorFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Scene Source Filter
                if (SceneSourceFilterList != null && SceneSourceFilterExpandedGrid != null && SceneSourceFilterCollapsedGrid != null)
                {
                    SceneSourceFilterList.Visibility = settings.SceneSourceFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneSourceFilterExpandedGrid.Visibility = settings.SceneSourceFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneSourceFilterCollapsedGrid.Visibility = settings.SceneSourceFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Scene Date Filter
                if (SceneDateFilterList != null && SceneDateFilterExpandedGrid != null && SceneDateFilterCollapsedGrid != null)
                {
                    SceneDateFilterList.Visibility = settings.SceneDateFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneDateFilterExpandedGrid.Visibility = settings.SceneDateFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneDateFilterCollapsedGrid.Visibility = settings.SceneDateFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Scene File Size Filter
                if (SceneFileSizeFilterList != null && SceneFileSizeFilterExpandedGrid != null && SceneFileSizeFilterCollapsedGrid != null)
                {
                    SceneFileSizeFilterList.Visibility = settings.SceneFileSizeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneFileSizeFilterExpandedGrid.Visibility = settings.SceneFileSizeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneFileSizeFilterCollapsedGrid.Visibility = settings.SceneFileSizeFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Scene Status Filter
                if (SceneStatusFilterList != null && SceneStatusFilterExpandedGrid != null && SceneStatusFilterCollapsedGrid != null)
                {
                    SceneStatusFilterList.Visibility = settings.SceneStatusFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneStatusFilterExpandedGrid.Visibility = settings.SceneStatusFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    SceneStatusFilterCollapsedGrid.Visibility = settings.SceneStatusFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
            }
            
            // Apply preset filters in Presets mode and Custom mode (unified presets + scenes)
            if (_currentContentMode == "Presets" || _currentContentMode == "Custom")
            {
                // Preset Category Filter
                if (PresetCategoryFilterSection != null)
                    PresetCategoryFilterSection.Visibility = System.Windows.Visibility.Visible;
                if (PresetCategoryFilterList != null && PresetCategoryFilterTextBoxGrid != null && PresetCategoryFilterCollapsedGrid != null)
                {
                    PresetCategoryFilterList.Visibility = settings.PresetCategoryFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetCategoryFilterTextBoxGrid.Visibility = settings.PresetCategoryFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetCategoryFilterCollapsedGrid.Visibility = settings.PresetCategoryFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Preset Subfolder Filter
                if (PresetSubfolderFilterSection != null)
                    PresetSubfolderFilterSection.Visibility = System.Windows.Visibility.Visible;
                if (PresetSubfolderFilterList != null && PresetSubfolderFilterTextBoxGrid != null && PresetSubfolderFilterCollapsedGrid != null)
                {
                    PresetSubfolderFilterList.Visibility = settings.PresetSubfolderFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetSubfolderFilterTextBoxGrid.Visibility = settings.PresetSubfolderFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetSubfolderFilterCollapsedGrid.Visibility = settings.PresetSubfolderFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Preset Date Filter
                if (PresetDateFilterSection != null)
                    PresetDateFilterSection.Visibility = System.Windows.Visibility.Visible;
                if (PresetDateFilterList != null && PresetDateFilterExpandedGrid != null && PresetDateFilterCollapsedGrid != null)
                {
                    PresetDateFilterList.Visibility = settings.PresetDateFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetDateFilterExpandedGrid.Visibility = settings.PresetDateFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetDateFilterCollapsedGrid.Visibility = settings.PresetDateFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Preset File Size Filter
                if (PresetFileSizeFilterSection != null)
                    PresetFileSizeFilterSection.Visibility = System.Windows.Visibility.Visible;
                if (PresetFileSizeFilterList != null && PresetFileSizeFilterExpandedGrid != null && PresetFileSizeFilterCollapsedGrid != null)
                {
                    PresetFileSizeFilterList.Visibility = settings.PresetFileSizeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetFileSizeFilterExpandedGrid.Visibility = settings.PresetFileSizeFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetFileSizeFilterCollapsedGrid.Visibility = settings.PresetFileSizeFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
                
                // Preset Status Filter
                if (PresetStatusFilterSection != null)
                    PresetStatusFilterSection.Visibility = System.Windows.Visibility.Visible;
                if (PresetStatusFilterList != null && PresetStatusFilterExpandedGrid != null && PresetStatusFilterCollapsedGrid != null)
                {
                    PresetStatusFilterList.Visibility = settings.PresetStatusFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetStatusFilterExpandedGrid.Visibility = settings.PresetStatusFilterVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    PresetStatusFilterCollapsedGrid.Visibility = settings.PresetStatusFilterVisible ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
                }
            }
        }

        /// <summary>
        /// Handles settings changes and updates UI accordingly
        /// </summary>
        private void OnSettingsChanged(object sender, AppSettings settings)
        {
            UpdatePlaylistTagsCache();
            
            // Apply theme if changed
            if (_currentTheme != settings.Theme)
            {
                SwitchTheme(settings.Theme);
            }

            if (Math.Abs(UiScaleService.Current - settings.UiScale) > 0.0001)
            {
                UiScaleService.SetScale(settings.UiScale);
            }
            
            // Apply folder if changed
            if (_selectedFolder != settings.SelectedFolder)
            {
                _selectedFolder = settings.SelectedFolder;
                InitializePackageFileManager();
                UpdateUI();
            }
            
            // Apply image columns if changed
            if (ImageColumns != settings.ImageColumns)
            {
                ImageColumns = settings.ImageColumns;
                RefreshImageDisplay();
            }
            
            // Apply image match width if changed
            if (ImageMatchWidth != settings.ImageMatchWidth)
            {
                ImageMatchWidth = settings.ImageMatchWidth;
            }
            
        }

        /// <summary>
        /// Applies saved filter positions from settings on startup
        /// </summary>
        public void ApplyFilterPositions()
        {
            try
            {
                // Apply filter positions based on current content mode
                switch (_currentContentMode)
                {
                    case "Packages":
                        ApplyFilterOrder(_settingsManager.Settings.PackageFilterOrder, PackageFiltersContainer);
                        break;
                    case "Scenes":
                        ApplyFilterOrder(_settingsManager.Settings.SceneFilterOrder, SceneFiltersContainer);
                        break;
                    case "Presets":
                        ApplyFilterOrder(_settingsManager.Settings.PresetFilterOrder, PresetFiltersContainer);
                        break;
                    case "Custom":
                        ApplyFilterOrder(_settingsManager.Settings.PresetFilterOrder, PresetFiltersContainer);
                        ApplyFilterOrder(_settingsManager.Settings.PackageFilterOrder, PackageFiltersContainer);
                        SetPackageFilterSectionsForMode();
                        break;
                }
            }
            catch (Exception)
            {
                // Ignore errors applying filter positions
            }
        }

        /// <summary>
        /// Applies a specific filter order to a container
        /// </summary>
        private void ApplyFilterOrder(List<string> filterOrder, StackPanel container)
        {
            if (filterOrder == null || container == null)
                return;

            try
            {
                // Create a dictionary to store filter elements
                var filterElements = new Dictionary<string, StackPanel>();

                // Collect all filter StackPanels
                for (int i = container.Children.Count - 1; i >= 0; i--)
                {
                    if (container.Children[i] is StackPanel stackPanel)
                    {
                        string filterType = GetFilterTypeFromStackPanel(stackPanel);
                        if (!string.IsNullOrEmpty(filterType) && filterOrder.Contains(filterType))
                        {
                            filterElements[filterType] = stackPanel;
                            container.Children.RemoveAt(i);
                        }
                    }
                }

                // Re-add filters in the correct order
                foreach (string filterType in filterOrder)
                {
                    if (filterElements.ContainsKey(filterType))
                    {
                        container.Children.Add(filterElements[filterType]);
                    }
                }
            }
            catch (Exception)
            {
                // Ignore errors applying filter order
            }
        }

        /// <summary>
        /// Gets the filter type from a StackPanel by examining its child elements
        /// </summary>
        private string GetFilterTypeFromStackPanel(StackPanel stackPanel)
        {
            // Look for a Grid with a toggle Button (eye button) that has a Tag
            foreach (var child in stackPanel.Children)
            {
                if (child is Grid grid)
                {
                    foreach (var gridChild in grid.Children)
                    {
                        if (gridChild is Button button && button.Tag is string tag)
                        {
                            // Look for the toggle button specifically (contains eye emoji or is a toggle button)
                            string buttonContent = button.Content?.ToString() ?? "";
                            // Check for eye emoji in various forms, or check if it's a toggle button by looking at the button name
                            if (buttonContent.Contains("➖") || 
                                button.Name?.Contains("Toggle") == true)
                            {
                                return tag;
                            }
                        }
                    }
                }
            }
            return null;
        }
        
        /// <summary>
        /// Helper method to get ScrollViewer from ListBox
        /// </summary>
        private ScrollViewer GetScrollViewerFromListBox(ListBox listBox)
        {
            try
            {
                var border = VisualTreeHelper.GetChild(listBox, 0) as Border;
                if (border != null)
                {
                    return border.Child as ScrollViewer;
                }
            }
            catch { }
            return null;
        }
        
        /// <summary>
        /// Helper method to get ScrollViewer from DataGrid
        /// </summary>
        private ScrollViewer GetScrollViewerFromDataGrid(DataGrid dataGrid)
        {
            try
            {
                var border = VisualTreeHelper.GetChild(dataGrid, 0) as Border;
                if (border != null)
                {
                    return border.Child as ScrollViewer;
                }
            }
            catch { }
            return null;
        }

        #endregion
        #region UI Updates

        private void UpdateUI()
        {
            // Update status with folder and package count info
            if (string.IsNullOrEmpty(_selectedFolder))
            {
                SetStatus(UiText.Get("ReadySelectAVAMFolderToBegin"));
            }
            else
            {
                SetStatus((UiText.IsChinese ? $"{Packages.Count} 个包 - {Path.GetFileName(_selectedFolder)}" : $"{Packages.Count} packages - {Path.GetFileName(_selectedFolder)}"));
                
                // Load scenes in background
                _ = LoadScenesAsync();
            }
        }

        #endregion


        #region Package Management Operations

        private async void RefreshPackages()
        {
            // Ensure _selectedFolder is in sync with settings
            if (string.IsNullOrEmpty(_selectedFolder) && !string.IsNullOrEmpty(_settingsManager?.Settings.SelectedFolder))
            {
                _selectedFolder = _settingsManager.Settings.SelectedFolder;
            }
            
            if (string.IsNullOrEmpty(_selectedFolder))
            {
                MessageBox.Show(UiText.Get("PleaseSelectAVAMRootFolderFirst"), UiText.Get("NoFolderSelected"),
                               MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            
            // Disable Hub buttons while loading packages
            _isLoadingPackages = true;
            DisableHubButtons();
            
            SetStatus(UiText.Get("ScanningVARFiles"));

            try
            {
                // Define VAM folder structure
                string addonPackagesFolder = Path.Combine(_selectedFolder, "AddonPackages");
                if (_packageFileManager == null) InitializePackageFileManager();
                string allPackagesFolder = RepositoryFolder;
                if (!string.IsNullOrEmpty(_settingsManager.Settings.VarRepositoryFolder))
                    VarRepository.Validate(_selectedFolder, allPackagesFolder);
                if (_packageFileManager == null)
                    throw new IOException(UiText.Get("CouldNotInitializeThePackageManagerCheckPermissions"));

                // Get ALL external destinations for scanning (we always scan all, visibility is controlled in UI)
                var allDestinations = _settingsManager?.Settings?.MoveToDestinations ?? new List<MoveToDestination>();

                // Always scan ALL valid destinations - ShowInMainTable only controls UI visibility, not scanning
                var externalDestinations = allDestinations
                    .Where(d => d.IsValid() && d.PathExists() && !VarRepository.Overlaps(d.Path, allPackagesFolder))
                    .ToList();

                // Scan for VAR files from multiple sources including external destinations
                List<string> installedFiles, availableFiles;
                Dictionary<string, List<string>> externalFiles;
                (installedFiles, availableFiles, externalFiles) = await _packageManager.ScanVarFilesWithExternalAsync(
                    addonPackagesFolder, allPackagesFolder, externalDestinations,
                    _settingsManager?.Settings?.BrowserAssistIntegration ?? false);


                var externalCount = externalFiles.Values.Sum(l => l.Count);
                SetStatus((UiText.IsChinese ? $"找到 {installedFiles.Count + availableFiles.Count + externalCount} 个 VAR 文件，正在处理…" : $"Found {installedFiles.Count + availableFiles.Count + externalCount} VAR files. Processing..."));

                // Update package mapping with progress
                var progress = new Progress<(int current, int total)>(p =>
                {
                    SetStatus((UiText.IsChinese ? $"正在处理资源包… {p.current}/{p.total} ({(double)p.current/p.total*100:F1}%)" : $"Processing packages... {p.current}/{p.total} ({(double)p.current/p.total*100:F1}%)"));
                });

                // Use synchronous fast method with proper progress reporting
                await Task.Run(() =>
                {
                    _packageManager.UpdatePackageMappingFast(installedFiles, availableFiles, externalFiles, externalDestinations, progress);
                });

                // Initialize reactive filter manager with all packages for live count updates
                if (_reactiveFilterManager != null && _packageManager.PackageMetadata != null)
                {
                    _reactiveFilterManager.Initialize(_packageManager.PackageMetadata);
                }

                // Refresh BA VAR management cache so button bar checks don't hit disk on every selection
                _baVarManagementEnabled = _settingsManager?.Settings?.BrowserAssistIntegration == true
                    ? Services.BrowserAssistService.IsVarManagementEnabled(_selectedFolder)
                    : false;

                // Copy preview image index from ImageManager
                var totalImages = _imageManager.PreviewImageIndex.Values.Sum(list => list.Count);
                var totalPackagesWithImages = _imageManager.PreviewImageIndex.Count;
                var avgImagesPerPackage = totalPackagesWithImages > 0 ? (double)totalImages / totalPackagesWithImages : 0;

                if (_favoritesManager != null)
                {
                    _favoritesManager.ReloadFavorites();
                }

                // Sync filter manager with current UI selections before updating package list
                // This ensures filters are preserved after hub download or other refresh operations
                UpdateFilterManagerFromUI();
                
                // Update playlist tags cache before rebuilding package items
                UpdatePlaylistTagsCache();

                RefreshVpbData();
                
                // Force cache rebuild since package statuses might have changed even if count is same
                _packageItemCacheVersion = -1;

                // Update UI with real package data
                await UpdatePackageListAsync();

                EnsureScanControl();
                if (IsWhitelistModeActive())
                {
                    var rescan = await EnsureWhitelistLibraryAsync();
                    if (rescan)
                    {
                        RefreshPackages();
                        return;
                    }
                    _scanControl.ApplyStatuses();
                    ApplyWhitelistStatusesToUi();
                }
                RefreshScanStatusChrome();
                
                // Check for package updates after packages are loaded
                _ = CheckForPackageUpdatesAsync();

                // Image previews are indexed on-demand from VAR files when a package is selected.
                // To improve UX for first selection after startup, pre-index a small number of loaded packages.
                try
                {
                    if (_imageManager != null && _packageManager != null)
                    {
                        var preloadPaths = _packageManager.PackageMetadata.Values
                            .Where(m => m != null && string.Equals(m.Status, "Loaded", StringComparison.OrdinalIgnoreCase))
                            .Select(m => m.FilePath)
                            .Where(p => !string.IsNullOrEmpty(p) && File.Exists(p))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .Take(50)
                            .ToList();

                        if (preloadPaths.Count > 0)
                        {
                            await _imageManager.BuildImageIndexFromVarsAsync(preloadPaths, forceRebuild: false, maxImagesPerVar: 50);
                        }
                    }
                }
                catch
                {
                }

                SetStatus(UiText.Get("Ready"));
            }
            catch (Exception ex)
            {
                MessageBox.Show((UiText.IsChinese ? $"刷新资源包失败\n{ex.Message}" : $"Error refreshing packages: {ex.Message}"), UiText.Get("Error"),
                               MessageBoxButton.OK, MessageBoxImage.Error);
                _isLoadingPackages = false;
                SetStatus(UiText.Get("PackageRefreshFailed"));
            }
            finally
            {
                // Re-enable Hub buttons after loading completes
                // NOTE: _isLoadingPackages is now set to false in UpdatePackageListAsync after packages are loaded
                EnableHubButtons();
            }
        }

        /// <summary>
        /// Creates a PackageItem from VarMetadata for display in the UI
        /// </summary>
        private PackageItem CreatePackageItemFromMetadata(VarMetadata metadata)
        {
            if (metadata == null)
                return null;

            return new PackageItem
            {
                Name = $"{metadata.CreatorName}.{metadata.PackageName}",
                Creator = metadata.CreatorName,
                Status = metadata.Status, // StatusColor is computed from Status automatically
                FileSize = metadata.FileSize,
                ModifiedDate = metadata.ModifiedDate ?? metadata.CreatedDate,
                MetadataKey = GetMetadataKeyFromMetadata(metadata),
                MorphCount = metadata.MorphCount,
                HairCount = metadata.HairCount,
                ClothingCount = metadata.ClothingCount,
                SceneCount = metadata.SceneCount,
                IsDamaged = metadata.IsDamaged,
                DamageReason = metadata.DamageReason,
                ExternalDestinationName = metadata.ExternalDestinationName,
                ExternalDestinationColorHex = metadata.ExternalDestinationColorHex
            };
        }

        /// <summary>
        /// Generates a metadata key from VarMetadata
        /// </summary>
        private string GetMetadataKeyFromMetadata(VarMetadata metadata)
        {
            var baseKey = $"{metadata.CreatorName}.{metadata.PackageName}.{metadata.Version}";
            
            if (metadata.Status == "Archived")
                return $"{baseKey}#archived";
            if (metadata.Status == "Available")
                return $"{baseKey}#available";
            
            return baseKey;
        }

        private Task UpdatePackageListAsync(bool refreshFilterLists = true)
        {
            EnsureVpbData();

            // Cancel any previous filter operation
            _filterCts?.Cancel();
            _filterCts?.Dispose();
            _filterCts = new System.Threading.CancellationTokenSource();
            var filterToken = _filterCts.Token;
            
            // Save current state
            var selectedPackageNames = PackageDataGrid?.SelectedItems?.Cast<PackageItem>()
                .Select(p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            
            double scrollOffset = 0;
            if (PackageDataGrid != null)
            {
                var scrollViewer = FindVisualChild<ScrollViewer>(PackageDataGrid);
                scrollOffset = scrollViewer?.VerticalOffset ?? 0;
            }
            
            var savedSortDescriptions = PackagesView?.SortDescriptions?.ToList() 
                ?? new List<System.ComponentModel.SortDescription>();

            // For filter-only operations, use view filtering (memory efficient)
            if (!refreshFilterLists && Packages.Count > 0)
            {
                return ApplyViewFilterAsync(selectedPackageNames, scrollOffset, filterToken);
            }

            // Full refresh - clear and reload
            Packages.Clear();
            Dependencies.Clear();
            SetStatus(UiText.Get("LoadingPackages"));
            
            // Load packages in background
            _ = Task.Run(async () =>
            {
                if (filterToken.IsCancellationRequested) return;
                
                try
                {
                    _versionCacheBuilt = false;
                    var dependentsCount = CalculateDependentsCount();
                    
                    // Rebuild cache if needed
                    var currentMetadataVersion = _packageManager.PackageMetadata.Count;
                    
                    // Also check if destination names have changed (for rename detection)
                    var currentDestinationNames = string.Join("|", 
                        (_settingsManager?.Settings?.MoveToDestinations ?? new List<MoveToDestination>())
                            .Where(d => d?.IsValid() == true)
                            .OrderBy(d => d.Name)
                            .Select(d => d.Name));
                    var currentDestinationHash = currentDestinationNames.GetHashCode().ToString();
                    
                    if (_packageItemCacheVersion != currentMetadataVersion || _cachedDestinationNamesHash != currentDestinationHash)
                    {
                        _packageItemCache.Clear();
                        _packageItemCacheVersion = currentMetadataVersion;
                        _cachedDestinationNamesHash = currentDestinationHash;
                    }

                    if (filterToken.IsCancellationRequested) return;
                    
                    var filterSnapshot = _filterManager.GetSnapshot();
                    
                    // Build external destination visibility lookup
                    var destVisibility = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    foreach (var dest in (_settingsManager?.Settings?.MoveToDestinations ?? new List<MoveToDestination>()))
                    {
                        if (dest?.IsValid() == true && !string.IsNullOrWhiteSpace(dest.Name))
                            destVisibility[dest.Name] = dest.ShowInMainTable;
                    }
                    
                    // Filter and collect keys
                    var filteredKeys = _packageManager.PackageMetadata
                        .AsParallel()
                        .WithCancellation(filterToken)
                        .WithDegreeOfParallelism(Environment.ProcessorCount)
                        .Where(kvp => ShouldIncludePackage(kvp.Value, kvp.Key, filterSnapshot, destVisibility))
                        .Select(kvp => kvp.Key)
                        .ToList();

                    var processedCount = _packageManager.PackageMetadata.Count;
                    
                    // Handle duplicate filtering
                    List<string> allKeys;
                    if (_filterManager.FilterDuplicates)
                    {
                        allKeys = new List<string>();
                        var seenDuplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var key in filteredKeys)
                        {
                            if (_packageManager.PackageMetadata.TryGetValue(key, out var metadata))
                            {
                                if (metadata.DuplicateLocationCount > 1)
                                {
                                    var parts = metadata.PackageName.Split('.');
                                    var basePackageName = parts.Length >= 3 ? $"{parts[0]}.{parts[1]}" : metadata.PackageName;
                                    if (seenDuplicates.Contains(basePackageName)) continue;
                                    seenDuplicates.Add(basePackageName);
                                }
                                allKeys.Add(key);
                            }
                        }
                    }
                    else
                    {
                        allKeys = filteredKeys;
                    }

                    if (filterToken.IsCancellationRequested) return;
                    
                    // If no CollectionView sorting is active (typical for VirtualPackageList),
                    // sort keys using the persisted SortingManager state.
                    // This ensures startup respects the last session sort.
                    if (savedSortDescriptions.Count == 0)
                    {
                        SortPackageKeys(allKeys, dependentsCount);
                    }
                    
                    // Update UI
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        if (filterToken.IsCancellationRequested) return;
                        
                        _suppressSelectionEvents = true;
                        try
                        {
                            // Update dependents count cache
                            _currentDependentsCounts = dependentsCount;

                            if (PackagesView != null)
                            {
                                using (PackagesView.DeferRefresh())
                                {
                                    Packages.SetKeys(allKeys);
                                    PackagesView.Filter = null;
                                }
                            }
                            else
                            {
                                Packages.SetKeys(allKeys);
                            }
                            
                            // Reapply sorting immediately
                            var packageState = _sortingManager?.GetSortingState("Packages");
                            if (packageState?.CurrentSortOption is PackageSortOption)
                            {
                                ReapplySorting();
                            }
                            else if (savedSortDescriptions.Count > 0 && PackagesView != null)
                            {
                                using (PackagesView.DeferRefresh())
                                {
                                    PackagesView.SortDescriptions.Clear();
                                    foreach (var sortDesc in savedSortDescriptions)
                                        PackagesView.SortDescriptions.Add(sortDesc);
                                }
                            }
                            
                            // Restore selection immediately (no visible flash)
                            if (selectedPackageNames.Count > 0 && PackageDataGrid != null)
                            {
                                foreach (var item in Packages)
                                {
                                    if (selectedPackageNames.Contains(item.Name))
                                        PackageDataGrid.SelectedItems.Add(item);
                                }
                            }
                        }
                        finally
                        {
                            _suppressSelectionEvents = false;
                        }

                        // Defer scroll position restoration only
                        _ = Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _suppressSelectionEvents = true;
                            try
                            {
                                
                            }
                            finally
                            {
                                _suppressSelectionEvents = false;
                            }

                            // Restore scroll position
                            _ = Dispatcher.BeginInvoke(new Action(async () =>
                            {
                                await Task.Delay(50);
                                var scrollViewer = PackageDataGrid != null ? FindVisualChild<ScrollViewer>(PackageDataGrid) : null;
                                scrollViewer?.ScrollToVerticalOffset(scrollOffset);
                                if (PackageDataGrid?.SelectedItems?.Count > 0)
                                    _ = RefreshSelectionDisplaysImmediate();
                            }), DispatcherPriority.ContextIdle);
                        }), DispatcherPriority.ContextIdle);

                        // Update status
                        var uniquePackageCount = allKeys
                            .Select(k => k.EndsWith("#archived", StringComparison.OrdinalIgnoreCase) 
                                ? k.Substring(0, k.Length - 9) : k)
                            .Distinct(StringComparer.OrdinalIgnoreCase).Count();
                        
                        var uniqueTotalCount = _packageManager.PackageMetadata.Keys
                            .Select(k => k.EndsWith("#archived", StringComparison.OrdinalIgnoreCase) 
                                ? k.Substring(0, k.Length - 9) : k)
                            .Distinct(StringComparer.OrdinalIgnoreCase).Count();

                        SetStatus(allKeys.Count == processedCount
                            ? (UiText.IsChinese ? $"显示全部 {allKeys.Count:N0} 项（去重后 {uniquePackageCount:N0} 个包）" : $"Showing all {allKeys.Count:N0} entries ({uniquePackageCount:N0} unique packages)")
                            : (UiText.IsChinese ? $"显示 {allKeys.Count:N0}/{processedCount:N0} 项（去重后 {uniquePackageCount:N0}/{uniqueTotalCount:N0} 个包）" : $"Showing {allKeys.Count:N0} of {processedCount:N0} entries ({uniquePackageCount:N0} of {uniqueTotalCount:N0} unique packages)"));
                        
                        // Refresh filter lists AFTER packages are loaded
                        // NOTE: _isLoadingPackages will be set to false at the END of RefreshFilterLists
                        // after all UI updates complete, not here
                        if (refreshFilterLists)
                        {
                            _ = Task.Run(() => RefreshFilterLists());
                        }
                        else
                        {
                            _isLoadingPackages = false;
                        }
                    }, DispatcherPriority.Normal);
                }
                catch (Exception)
                {
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        SetStatus(UiText.Get("ErrorLoadingPackages"));
                        _isLoadingPackages = false;
                    });
                }
            });

            UpdateUI();
            return Task.CompletedTask;
        }
        
        /// <summary>
        /// Determines if a package should be included in the filtered results.
        /// External packages have special filtering rules but still respect search text.
        /// </summary>
        private bool ShouldIncludePackage(VarMetadata metadata, string key, FilterState filterSnapshot, Dictionary<string, bool> destVisibility)
        {
            // External packages have special filtering rules
            if (metadata.IsExternal)
            {
                // Only hide if explicitly configured as hidden (ShowInMainTable=false)
                // If destination not found in config, INCLUDE the package (fail-open)
                if (destVisibility.TryGetValue(metadata.ExternalDestinationName, out var showInTable) && !showInTable)
                    return false;
                
                // Apply search text filter to external packages
                if (!string.IsNullOrEmpty(filterSnapshot.SearchText))
                {
                    string packageName = key.EndsWith("#archived", StringComparison.OrdinalIgnoreCase) 
                        ? key : Path.GetFileNameWithoutExtension(metadata.Filename);
                    if (!FilterManager.MatchesSearchText(packageName, metadata, filterSnapshot))
                        return false;
                }
                
                // If a destination filter is active, only include if this package matches the selected destination
                if (filterSnapshot.SelectedDestinations.Count > 0)
                {
                    // Build the full destination key including subfolder if present
                    string packageDestKey = metadata.ExternalDestinationName;
                    if (!string.IsNullOrEmpty(metadata.ExternalDestinationSubfolder))
                    {
                        packageDestKey = $"{metadata.ExternalDestinationName}/{metadata.ExternalDestinationSubfolder}";
                    }
                    
                    return filterSnapshot.SelectedDestinations.Contains(packageDestKey);
                }

                bool externalExplicitlySelected = filterSnapshot.SelectedStatuses.Contains("External");
                bool localExplicitlySelected = filterSnapshot.SelectedStatuses.Contains("Local");
                
                if (localExplicitlySelected && !externalExplicitlySelected)
                {
                    return false;
                }
                
                bool hasAnyNonExternalFilterActive =
                    (filterSnapshot.SelectedStatuses.Count > 0 && !externalExplicitlySelected && !localExplicitlySelected) ||
                    filterSnapshot.SelectedFavoriteStatuses.Count > 0 ||
                    filterSnapshot.SelectedVersionStatuses.Count > 0 ||
                    filterSnapshot.FilterDuplicates ||
                    filterSnapshot.FilterNoDependents ||
                    filterSnapshot.FilterNoDependencies ||
                    filterSnapshot.SelectedCategories.Count > 0 ||
                    filterSnapshot.SelectedCreators.Count > 0 ||
                    filterSnapshot.SelectedLicenseTypes.Count > 0 ||
                    filterSnapshot.SelectedFileSizeRanges.Count > 0 ||
                    filterSnapshot.SelectedSubfolders.Count > 0 ||
                    !string.IsNullOrEmpty(filterSnapshot.SelectedDamagedFilter) ||
                    (filterSnapshot.DateFilter != null && filterSnapshot.DateFilter.FilterType != DateFilterType.AllTime);

                if (hasAnyNonExternalFilterActive && !externalExplicitlySelected)
                {
                    return false;
                }

                // External packages are shown (unless hidden via ShowInMainTable above or search filter)
                return true;
            }
            
            return _filterManager.MatchesFilters(metadata, filterSnapshot, key);
        }
        
        private string GetPackageDisplayKey(string metadataKey, VarMetadata metadata)
        {
            return metadataKey != null && metadataKey.EndsWith("#archived", StringComparison.OrdinalIgnoreCase)
                ? metadataKey
                : Path.GetFileNameWithoutExtension(metadata?.Filename ?? "");
        }

        private PackageItem GetOrCreatePackageItem(string metadataKey, VarMetadata metadata, Dictionary<string, int> dependentsCount)
        {
            string baseKey = GetBasePackageKey(metadataKey);
            
            if (_packageItemCache.TryGetValue(metadataKey, out var cachedItem))
            {
                cachedItem.IsFavorite = _favoritesManager?.IsFavorite(cachedItem.Name) ?? false;
                
                cachedItem.PlaylistTags = _playlistTagsCache.TryGetValue(baseKey, out var cachedTags) ? cachedTags : "";
                
                ApplyVpbToItem(cachedItem, metadata);

                return cachedItem;
            }
            
            string packageName = GetPackageDisplayKey(metadataKey, metadata);

            var newItem = new PackageItem
            {
                MetadataKey = metadataKey,
                PlaylistTags = _playlistTagsCache.TryGetValue(baseKey, out var tags) ? tags : "",
                Name = packageName,
                Status = metadata.Status,
                Creator = metadata.CreatorName,
                DependencyCount = metadata.Dependencies?.Length ?? 0,
                DependentsCount = dependentsCount.TryGetValue(packageName, out var count) ? count : 0,
                FileSize = metadata.FileSize,
                ModifiedDate = metadata.ModifiedDate,
                IsLatestVersion = true,
                IsDuplicate = metadata.IsDuplicate,
                DuplicateLocationCount = metadata.DuplicateLocationCount,
                IsOldVersion = metadata.IsOldVersion,
                LatestVersionNumber = metadata.LatestVersionNumber,
                IsFavorite = _favoritesManager?.IsFavorite(packageName) ?? false,
                MorphCount = metadata.MorphCount,
                HairCount = metadata.HairCount,
                ClothingCount = metadata.ClothingCount,
                SceneCount = metadata.SceneCount,
                LooksCount = metadata.LooksCount,
                PosesCount = metadata.PosesCount,
                AssetsCount = metadata.AssetsCount,
                ScriptsCount = metadata.ScriptsCount,
                PluginsCount = metadata.PluginsCount,
                SubScenesCount = metadata.SubScenesCount,
                SkinsCount = metadata.SkinsCount,
                MissingDependencyCount = metadata.MissingDependencyCount,
                ExternalDestinationName = metadata.ExternalDestinationName,
                ExternalDestinationColorHex = metadata.ExternalDestinationColorHex,
                OriginalExternalDestinationColorHex = metadata.OriginalExternalDestinationColorHex
            };
            
            ApplyVpbToItem(newItem, metadata);
            _packageItemCache[metadataKey] = newItem;
            return newItem;
        }
        
        /// <summary>
        /// Apply filtering using CollectionView.Filter (memory efficient - O(1) vs O(n) for ReplaceAll).
        /// </summary>
        private Task ApplyViewFilterAsync(HashSet<string> selectedPackageNames, double scrollOffset, System.Threading.CancellationToken filterToken)
        {
            var filterSnapshot = _filterManager.GetSnapshot();
            
            // Build external destination visibility lookup
            var destVisibility = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var dest in (_settingsManager?.Settings?.MoveToDestinations ?? new List<MoveToDestination>()))
            {
                if (dest?.IsValid() == true && !string.IsNullOrWhiteSpace(dest.Name))
                    destVisibility[dest.Name] = dest.ShowInMainTable;
            }
            
            // Build matching keys using the same logic as UpdatePackageListAsync
            var matchingKeys = new List<string>();
            foreach (var kvp in _packageManager.PackageMetadata)
            {
                if (filterToken.IsCancellationRequested) break;
                if (ShouldIncludePackage(kvp.Value, kvp.Key, filterSnapshot, destVisibility))
                    matchingKeys.Add(kvp.Key);
            }
            
            // Handle duplicate filtering
            List<string> finalKeys;
            if (_filterManager.FilterDuplicates)
            {
                finalKeys = new List<string>();
                var seenDuplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var key in matchingKeys)
                {
                    if (_packageManager.PackageMetadata.TryGetValue(key, out var metadata))
                    {
                        if (metadata.DuplicateLocationCount > 1)
                        {
                            var parts = metadata.PackageName.Split('.');
                            var basePackageName = parts.Length >= 3 ? $"{parts[0]}.{parts[1]}" : metadata.PackageName;
                            if (seenDuplicates.Contains(basePackageName)) continue;
                            seenDuplicates.Add(basePackageName);
                        }
                        finalKeys.Add(key);
                    }
                }
            }
            else
            {
                finalKeys = matchingKeys;
            }
            
            // Sort keys
            SortPackageKeys(finalKeys);
            
            if (filterToken.IsCancellationRequested) return Task.CompletedTask;
            
            // Apply filter to view
            _suppressSelectionEvents = true;
            try
            {
                if (PackagesView != null)
                {
                    using (PackagesView.DeferRefresh())
                    {
                        Packages.SetKeys(finalKeys);
                        PackagesView.Filter = null;
                    }
                }
                else
                {
                    Packages.SetKeys(finalKeys);
                }
                
                ReapplySorting();
                
                // Restore selection
                if (selectedPackageNames.Count > 0 && PackageDataGrid != null)
                {
                    foreach (var item in Packages)
                    {
                        if (selectedPackageNames.Contains(item.Name))
                            PackageDataGrid.SelectedItems.Add(item);
                    }
                }
                
                // Update status
                var visibleCount = Packages.Count;
                var totalCount = _packageManager.PackageMetadata.Count;
                SetStatus(totalCount == visibleCount 
                    ? (UiText.IsChinese ? $"显示全部 {totalCount:N0} 个包" : $"Showing all {totalCount:N0} packages")
                    : (UiText.IsChinese ? $"显示 {visibleCount:N0}/{totalCount:N0} 个包" : $"Showing {visibleCount:N0} of {totalCount:N0} packages"));
                
                // Restore scroll position
                var scrollViewer = PackageDataGrid != null ? FindVisualChild<ScrollViewer>(PackageDataGrid) : null;
                scrollViewer?.ScrollToVerticalOffset(scrollOffset);
            }
            finally
            {
                _suppressSelectionEvents = false;
            }

            if (PackageDataGrid?.SelectedItems?.Count > 0)
                _ = RefreshSelectionDisplaysImmediate();
            
            return Task.CompletedTask;
        }

        private void SortPackageKeys(List<string> keys, Dictionary<string, int> dependentsCount = null)
        {
            dependentsCount ??= _currentDependentsCounts;

            var sortState = _sortingManager?.GetSortingState("Packages");
            PackageSortOption sortOption;
            bool isAscending;

            if (sortState?.CurrentSortOption is PackageSortOption opt)
            {
                sortOption = opt;
                isAscending = sortState.IsAscending;
            }
            else if (TryGetPersistedPackageSortState(out sortOption, out isAscending))
            {
                _sortingManager?.UpdateSortingState("Packages", sortOption, isAscending);
            }
            else
            {
                keys.Sort(StringComparer.OrdinalIgnoreCase);
                return;
            }
                
                keys.Sort((keyA, keyB) => 
                {
                    if (!_packageManager.PackageMetadata.TryGetValue(keyA, out var metaA) ||
                        !_packageManager.PackageMetadata.TryGetValue(keyB, out var metaB))
                    {
                        return 0;
                    }
                    
                    int result = 0;
                    switch (sortOption)
                    {
                        case PackageSortOption.Name:
                            result = StringComparer.OrdinalIgnoreCase.Compare(
                                GetPackageDisplayKey(keyA, metaA), GetPackageDisplayKey(keyB, metaB));
                            break;
                        case PackageSortOption.Date:
                            result = Nullable.Compare(metaA.ModifiedDate, metaB.ModifiedDate);
                            break;
                        case PackageSortOption.Size:
                            result = metaA.FileSize.CompareTo(metaB.FileSize);
                            break;
                        case PackageSortOption.Dependencies:
                            result = (metaA.Dependencies?.Length ?? 0).CompareTo(metaB.Dependencies?.Length ?? 0);
                            break;
                        case PackageSortOption.Dependents:
                            int depA = dependentsCount.TryGetValue(GetPackageDisplayKey(keyA, metaA), out var cA) ? cA : 0;
                            int depB = dependentsCount.TryGetValue(GetPackageDisplayKey(keyB, metaB), out var cB) ? cB : 0;
                            result = depA.CompareTo(depB);
                            break;
                        case PackageSortOption.Status:
                            result = StringComparer.OrdinalIgnoreCase.Compare(metaA.Status, metaB.Status);
                            break;
                        case PackageSortOption.Morphs:
                            result = metaA.MorphCount.CompareTo(metaB.MorphCount);
                            break;
                        case PackageSortOption.Hair:
                            result = metaA.HairCount.CompareTo(metaB.HairCount);
                            break;
                        case PackageSortOption.Clothing:
                            result = metaA.ClothingCount.CompareTo(metaB.ClothingCount);
                            break;
                        case PackageSortOption.Scenes:
                            result = metaA.SceneCount.CompareTo(metaB.SceneCount);
                            break;
                        case PackageSortOption.Looks:
                            result = metaA.LooksCount.CompareTo(metaB.LooksCount);
                            break;
                        case PackageSortOption.Poses:
                            result = metaA.PosesCount.CompareTo(metaB.PosesCount);
                            break;
                        case PackageSortOption.Assets:
                            result = metaA.AssetsCount.CompareTo(metaB.AssetsCount);
                            break;
                        case PackageSortOption.Scripts:
                            result = metaA.ScriptsCount.CompareTo(metaB.ScriptsCount);
                            break;
                        case PackageSortOption.Plugins:
                            result = metaA.PluginsCount.CompareTo(metaB.PluginsCount);
                            break;
                        case PackageSortOption.SubScenes:
                            result = metaA.SubScenesCount.CompareTo(metaB.SubScenesCount);
                            break;
                        case PackageSortOption.Skins:
                            result = metaA.SkinsCount.CompareTo(metaB.SkinsCount);
                            break;
                        default:
                            result = StringComparer.OrdinalIgnoreCase.Compare(metaA.PackageName, metaB.PackageName);
                            break;
                    }
                    
                    return isAscending ? result : -result;
                });
        }

        private bool TryGetPersistedPackageSortState(out PackageSortOption sortOption, out bool isAscending)
        {
            sortOption = default;
            isAscending = true;

            try
            {
                var persisted = _settingsManager?.Settings?.SortingStates;
                if (persisted == null)
                    return false;

                if (!persisted.TryGetValue("Packages", out var state) || state == null)
                    return false;

                if (!string.Equals(state.SortOptionType, nameof(PackageSortOption), StringComparison.Ordinal))
                    return false;

                if (!Enum.TryParse(state.SortOptionValue, out sortOption))
                    return false;

                isAscending = state.IsAscending;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void RefreshFilterLists()
        {
            if (_packageManager?.PackageMetadata == null) 
            {
                return;
            }
            
            // CRITICAL FIX: This method now runs on background thread
            // Build all filter data on background thread first, then update UI on UI thread
            
            // CRITICAL: Suppress selection events while updating filter lists to prevent ApplyFilters from being called
            bool savedSuppressSelectionEvents = _suppressSelectionEvents;
            _suppressSelectionEvents = true;
            
            try
            {
                // In unlinked mode, we need to show counts based on filtered packages
                // to avoid showing creators/categories that have no matching packages
                var packagesToCount = _packageManager.PackageMetadata;
                var allPackagesForDestinationCounts = _packageManager.PackageMetadata; // Always use all packages for destination counts
                
                if (!_cascadeFiltering)
                {
                    // MEMORY FIX: Create filter snapshot ONCE before PLINQ query
                    var filterSnapshot = _filterManager.GetSnapshot();
                    
                    // Build filtered package set for counting (background thread safe)
                    // Use PLINQ for parallel filtering
                    var filteredPackages = _packageManager.PackageMetadata
                        .AsParallel()
                        .Where(kvp => _filterManager.MatchesFilters(kvp.Value, filterSnapshot, kvp.Key))
                        .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
                    
                    packagesToCount = filteredPackages;
                }
                
                // Build all filter data on background thread
                var creatorCounts = _filterManager.GetCreatorCounts(packagesToCount);
                var categoryCounts = _filterManager.GetCategoryCounts(packagesToCount);
                var statusCounts = _filterManager.GetStatusCounts(packagesToCount);
                var versionCounts = _filterManager.GetVersionStatusCounts(packagesToCount);
                var depCounts = _filterManager.GetDependencyStatusCounts(packagesToCount);
                var licenseCounts = _filterManager.GetLicenseCounts(packagesToCount);
                var fileSizeCounts = _filterManager.GetFileSizeCounts(packagesToCount);
                var subfolderCounts = _filterManager.GetSubfolderCounts(packagesToCount);
                var dateCounts = GetDateFilterCounts(packagesToCount);
                var destinationCountsFiltered = _filterManager.GetDestinationCounts(packagesToCount);
                var destinationCountsAll = _filterManager.GetDestinationCounts(_packageManager.PackageMetadata);

                var customDependentCount = 0;
                foreach (var pkg in packagesToCount.Values)
                {
                    if (HasCustomDependents(pkg))
                        customDependentCount++;
                }

                // Build set of nested destination names to exclude from filter list
                var nestedDestinationNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var configuredDestinations = _settingsManager?.Settings?.MoveToDestinations;
                if (configuredDestinations != null)
                {
                    foreach (var dest in configuredDestinations)
                    {
                        if (dest == null || !dest.IsValid())
                            continue;
                        
                        var destPath = System.IO.Path.GetFullPath(dest.Path).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                        
                        // Check if this destination is nested inside another configured destination
                        foreach (var other in configuredDestinations)
                        {
                            if (other == null || !other.IsValid() || other.Name.Equals(dest.Name, StringComparison.OrdinalIgnoreCase))
                                continue;
                            
                            var otherPath = System.IO.Path.GetFullPath(other.Path).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                            
                            // If destPath is inside otherPath, mark it as nested
                            if (destPath.StartsWith(otherPath + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            {
                                nestedDestinationNames.Add(dest.Name);
                                break;
                            }
                        }
                    }
                }

                var destinationNamesAll = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var name in destinationCountsAll.Keys)
                {
                    if (!string.IsNullOrWhiteSpace(name) && !nestedDestinationNames.Contains(name))
                        destinationNamesAll.Add(name);
                }

                if (configuredDestinations != null)
                {
                    foreach (var dest in configuredDestinations)
                    {
                        if (dest == null || !dest.IsEnabled || !dest.IsValid())
                            continue;

                        // Skip nested destinations - they shouldn't appear as separate filter options
                        if (nestedDestinationNames.Contains(dest.Name))
                            continue;

                        if (!string.IsNullOrWhiteSpace(dest.Name))
                            destinationNamesAll.Add(dest.Name);
                    }
                }
                
                int favoriteCount = 0;

                if (_favoritesManager != null)
                {
                    var favorites = _favoritesManager.GetAllFavorites();
                    // Use parallel processing for counting
                    favoriteCount = _packageManager.PackageMetadata.AsParallel().Count(kvp => 
                    {
                        var pkgName = !string.IsNullOrEmpty(kvp.Value.PackageName) 
                            ? kvp.Value.PackageName 
                            : System.IO.Path.GetFileNameWithoutExtension(kvp.Value.Filename);
                        return favorites.Contains(pkgName);
                    });
                }
                
                // Now update UI on UI thread with all pre-built data
                Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    _suppressSelectionEvents = true;
                    try
                    {
                        // Update creators list
                        var selectedCreators = new List<string>();
                        foreach (var item in CreatorsList.SelectedItems)
                        {
                            string itemText = item?.ToString() ?? "";
                            if (!string.IsNullOrEmpty(itemText))
                            {
                                var creatorName = itemText.Split('(')[0].Trim();
                                selectedCreators.Add(creatorName);
                            }
                        }
                        
                        var creatorFilterText = GetSearchText(CreatorsFilterBox);
                        CreatorsList.Items.Clear();
                        
                        var topCreators = creatorCounts
                            .OrderByDescending(c => c.Value)
                            .Take(500)
                            .OrderBy(c => c.Key)
                            .ToList();

                        foreach (var creator in topCreators)
                        {
                            if (!string.IsNullOrWhiteSpace(creatorFilterText) && 
                                creator.Key.IndexOf(creatorFilterText, StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                continue;
                            }
                            
                            var displayText = $"{creator.Key} ({creator.Value})";
                            CreatorsList.Items.Add(displayText);
                            
                            if (selectedCreators.Contains(creator.Key))
                            {
                                CreatorsList.SelectedItems.Add(displayText);
                            }
                        }

                        // Update content types list
                        var selectedContentTypes = new List<string>();
                        foreach (var item in ContentTypesList.SelectedItems)
                        {
                            string itemText = item?.ToString() ?? "";
                            if (!string.IsNullOrEmpty(itemText))
                            {
                                var contentTypeName = itemText.Split('(')[0].Trim();
                                selectedContentTypes.Add(contentTypeName);
                            }
                        }
                        
                        ContentTypesList.Items.Clear();
                        foreach (var category in categoryCounts.OrderBy(c => c.Key))
                        {
                            var displayText = $"{category.Key} ({category.Value:N0})";
                            ContentTypesList.Items.Add(displayText);
                            
                            if (selectedContentTypes.Contains(category.Key))
                            {
                                ContentTypesList.SelectedItems.Add(displayText);
                            }
                        }

                        // Update status filter
                        var selectedStatuses = new List<string>();
                        foreach (var item in StatusFilterList.SelectedItems)
                        {
                            string itemText = item?.ToString() ?? "";
                            if (!string.IsNullOrEmpty(itemText))
                            {
                                var statusName = ExtractFilterValue(itemText);
                                if (statusName.Equals("Duplicates", StringComparison.OrdinalIgnoreCase))
                                {
                                    statusName = "Duplicate";
                                }
                                selectedStatuses.Add(statusName);
                            }
                        }
                        
                        StatusFilterList.Items.Clear();
                        foreach (var status in statusCounts.OrderBy(s => s.Key))
                        {
                            var displayName = status.Key.Equals("Duplicate", StringComparison.OrdinalIgnoreCase) ? "Duplicates" : status.Key;
                            var displayText = $"{displayName} ({status.Value:N0})";
                            StatusFilterList.Items.Add(displayText);
                            
                            if (selectedStatuses.Contains(status.Key))
                            {
                                StatusFilterList.SelectedItems.Add(displayText);
                            }
                        }
                        
                        foreach (var ver in versionCounts.OrderBy(s => s.Key))
                        {
                            var displayText = $"{ver.Key} ({ver.Value:N0})";
                            StatusFilterList.Items.Add(displayText);
                            
                            if (selectedStatuses.Contains(ver.Key))
                            {
                                StatusFilterList.SelectedItems.Add(displayText);
                            }
                        }

                        // Add dependency status counts (No Dependents / No Dependencies)
                        foreach (var dep in depCounts.OrderBy(s => s.Key))
                        {
                            var displayText = $"{dep.Key} ({dep.Value:N0})";
                            StatusFilterList.Items.Add(displayText);
                            
                            if (selectedStatuses.Contains(dep.Key))
                            {
                                StatusFilterList.SelectedItems.Add(displayText);
                            }
                        }

                        // Add custom dependents count
                        var customDisplayText = $"Dependents (Custom) ({customDependentCount:N0})";
                        StatusFilterList.Items.Add(customDisplayText);
                        if (selectedStatuses.Contains("Dependents (Custom)"))
                        {
                            StatusFilterList.SelectedItems.Add(customDisplayText);
                        }

                        // Add External/Local package type filters
                        var externalCount = packagesToCount.Values.Count(p => p.IsExternal);
                        var localCount = packagesToCount.Values.Count(p => !p.IsExternal);
                        
                        if (externalCount > 0)
                        {
                            var displayText = $"External ({externalCount:N0})";
                            StatusFilterList.Items.Add(displayText);
                            if (selectedStatuses.Contains("External"))
                            {
                                StatusFilterList.SelectedItems.Add(displayText);
                            }
                        }
                        
                        if (localCount > 0)
                        {
                            var displayText = $"Local ({localCount:N0})";
                            StatusFilterList.Items.Add(displayText);
                            if (selectedStatuses.Contains("Local"))
                            {
                                StatusFilterList.SelectedItems.Add(displayText);
                            }
                        }

                        if (_favoritesManager != null)
                        {
                            var favText = $"Favorites ({favoriteCount:N0})";
                            StatusFilterList.Items.Add(favText);
                            
                            if (selectedStatuses.Contains("Favorites"))
                            {
                                StatusFilterList.SelectedItems.Add(favText);
                            }
                        }

                        // Update license types list
                        if (LicenseTypeList != null)
                        {
                            var selectedLicenseTypes = new List<string>();
                            foreach (var item in LicenseTypeList.SelectedItems)
                            {
                                string itemText = item?.ToString() ?? "";
                                if (!string.IsNullOrEmpty(itemText))
                                {
                                    var licenseTypeName = itemText.Split('(')[0].Trim();
                                    selectedLicenseTypes.Add(licenseTypeName);
                                }
                            }
                            
                            LicenseTypeList.Items.Clear();
                            foreach (var license in licenseCounts.OrderBy(l => l.Key))
                            {
                                var displayText = $"{license.Key} ({license.Value:N0})";
                                LicenseTypeList.Items.Add(displayText);
                                
                                if (selectedLicenseTypes.Contains(license.Key))
                                {
                                    LicenseTypeList.SelectedItems.Add(displayText);
                                }
                            }
                        }

                        // Update date filter list
                        if (DateFilterList != null)
                        {
                            var selectedTag = "";
                            if (DateFilterList.SelectedItem is ListBoxItem selectedItem)
                            {
                                selectedTag = selectedItem.Tag?.ToString() ?? "";
                            }

                            DateFilterList.Items.Clear();
                            var dateOptions = new[]
                            {
                                new { Text = "All Time", Tag = "AllTime", Count = dateCounts["AllTime"] },
                                new { Text = "Today", Tag = "Today", Count = dateCounts["Today"] },
                                new { Text = "Past Week", Tag = "PastWeek", Count = dateCounts["PastWeek"] },
                                new { Text = "Past Month", Tag = "PastMonth", Count = dateCounts["PastMonth"] },
                                new { Text = "Past 3 Months", Tag = "Past3Months", Count = dateCounts["Past3Months"] },
                                new { Text = "Past Year", Tag = "PastYear", Count = dateCounts["PastYear"] },
                                new { Text = "Custom Range...", Tag = "CustomRange", Count = 0 }
                            };

                            foreach (var option in dateOptions)
                            {
                                var displayText = option.Tag == "CustomRange" ? option.Text : $"{option.Text} ({option.Count})";
                                DateFilterList.Items.Add(displayText);

                                if (option.Tag == selectedTag || (string.IsNullOrEmpty(selectedTag) && option.Tag == "AllTime"))
                                {
                                    DateFilterList.SelectedItem = displayText;
                                }
                            }
                        }

                        // Update file size filter list
                        if (FileSizeFilterList != null && _filterManager != null)
                        {
                            var selectedFileSizeRanges = new List<string>();
                            foreach (var item in FileSizeFilterList.SelectedItems)
                            {
                                string itemText = item?.ToString() ?? "";
                                if (!string.IsNullOrEmpty(itemText))
                                {
                                    var rangeName = itemText.Split('(')[0].Trim();
                                    selectedFileSizeRanges.Add(rangeName);
                                }
                            }
                            
                            FileSizeFilterList.Items.Clear();
                            
                            var orderedRanges = new[] { "Tiny", "Small", "Medium", "Large" };
                            foreach (var range in orderedRanges)
                            {
                                if (fileSizeCounts.ContainsKey(range) && fileSizeCounts[range] > 0)
                                {
                                    var displayText = $"{range} ({fileSizeCounts[range]:N0})";
                                    FileSizeFilterList.Items.Add(displayText);
                                    
                                    if (selectedFileSizeRanges.Contains(range))
                                    {
                                        FileSizeFilterList.SelectedItems.Add(displayText);
                                    }
                                }
                            }
                        }

                        // Update subfolders filter list
                        if (SubfoldersFilterList != null && _filterManager != null)
                        {
                            var selectedSubfolders = new List<string>();
                            foreach (var item in SubfoldersFilterList.SelectedItems)
                            {
                                string itemText = item?.ToString() ?? "";
                                if (!string.IsNullOrEmpty(itemText))
                                {
                                    var subfolderName = itemText.Split('(')[0].Trim();
                                    selectedSubfolders.Add(subfolderName);
                                }
                            }
                            
                            SubfoldersFilterList.Items.Clear();
                            
                            var sortedSubfolders = subfolderCounts.Keys.OrderBy(k => k).ToList();
                            foreach (var subfolder in sortedSubfolders)
                            {
                                if (subfolderCounts[subfolder] > 0)
                                {
                                    var displayText = $"{subfolder} ({subfolderCounts[subfolder]:N0})";
                                    SubfoldersFilterList.Items.Add(displayText);
                                    
                                    if (selectedSubfolders.Contains(subfolder))
                                    {
                                        SubfoldersFilterList.SelectedItems.Add(displayText);
                                    }
                                }
                            }
                        }

                        // Update destinations filter list
                        if (DestinationsFilterList != null)
                        {
                            
                            var selectedDestinations = new List<string>();
                            foreach (var item in DestinationsFilterList.SelectedItems)
                            {
                                string itemText = item?.ToString() ?? "";
                                if (!string.IsNullOrEmpty(itemText))
                                {
                                    var destName = itemText.Split('(')[0].Trim().Replace(" [Hidden]", "").Trim();
                                    selectedDestinations.Add(destName);
                                }
                            }
                            
                            // Build visibility lookup
                            var destVisibility = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                            foreach (var dest in (_settingsManager?.Settings?.MoveToDestinations ?? new List<MoveToDestination>()))
                            {
                                if (dest?.IsValid() == true && !string.IsNullOrWhiteSpace(dest.Name))
                                    destVisibility[dest.Name] = dest.ShowInMainTable;
                            }
                            
                            DestinationsFilterList.Items.Clear();
                            
                            foreach (var destName in destinationNamesAll.OrderBy(d => d))
                            {
                                // Count ALL packages in THIS specific destination (not just filtered)
                                // This shows users how many packages are available in each destination
                                var packagesInDest = allPackagesForDestinationCounts.Values
                                    .Where(p => p.IsExternal && 
                                               !string.IsNullOrEmpty(p.ExternalDestinationName) && 
                                               p.ExternalDestinationName.Equals(destName, StringComparison.OrdinalIgnoreCase))
                                    .ToList();
                                
                                var totalCount = packagesInDest.Count;
                                
                                // Append "Hidden" tag if ShowInMainTable is false
                                bool isHidden = destVisibility.TryGetValue(destName, out var showInTable) && !showInTable;
                                var displayText = isHidden
                                    ? $"{destName} ({totalCount:N0}) Hidden"
                                    : $"{destName} ({totalCount:N0})";
                                
                                DestinationsFilterList.Items.Add(displayText);
                                
                                if (selectedDestinations.Contains(destName))
                                {
                                    DestinationsFilterList.SelectedItems.Add(displayText);
                                }
                            }
                            
                        }

                        // Update playlists filter list
                        if (PlaylistsFilterList != null)
                        {
                            var selectedPlaylistFilters = new List<string>();
                            foreach (var item in PlaylistsFilterList.SelectedItems)
                            {
                                string itemText = item?.ToString() ?? "";
                                if (!string.IsNullOrEmpty(itemText))
                                {
                                    var value = itemText.Split('(')[0].Trim();
                                    selectedPlaylistFilters.Add(value);
                                }
                            }

                            // Build tag -> playlist display name map (P1/P2/... based on playlist order)
                            var playlistTagToName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                            var enabledPlaylists = _settingsManager?.Settings?.Playlists?
                                .Where(p => p != null && p.IsEnabled && p.IsValid())
                                .OrderBy(p => p.SortOrder)
                                .ToList();
                            if (enabledPlaylists != null)
                            {
                                for (int i = 0; i < enabledPlaylists.Count; i++)
                                {
                                    playlistTagToName[$"P{i + 1}"] = enabledPlaylists[i].Name;
                                }
                            }

                            int inPlaylistsCount = 0;
                            int notInPlaylistsCount = 0;
                            var tagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                            foreach (var kvp in packagesToCount)
                            {
                                var keyBase = GetBasePackageKey(kvp.Key);
                                if (_playlistTagsCache.TryGetValue(keyBase, out var tags) && !string.IsNullOrEmpty(tags))
                                {
                                    inPlaylistsCount++;
                                    foreach (var t in tags.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                                    {
                                        if (!tagCounts.TryGetValue(t, out var c))
                                            tagCounts[t] = 1;
                                        else
                                            tagCounts[t] = c + 1;
                                    }
                                }
                                else
                                {
                                    notInPlaylistsCount++;
                                }
                            }

                            PlaylistsFilterList.Items.Clear();
                            var inText = $"In Playlists ({inPlaylistsCount:N0})";
                            var notInText = $"Not in Playlists ({notInPlaylistsCount:N0})";
                            PlaylistsFilterList.Items.Add(inText);
                            PlaylistsFilterList.Items.Add(notInText);

                            foreach (var tag in tagCounts.OrderBy(k => k.Key))
                            {
                                var nameSuffix = playlistTagToName.TryGetValue(tag.Key, out var playlistName) && !string.IsNullOrWhiteSpace(playlistName)
                                    ? $" - {playlistName}"
                                    : "";
                                PlaylistsFilterList.Items.Add($"{tag.Key}{nameSuffix} ({tag.Value:N0})");
                            }

                            // Restore selection
                            foreach (var desiredValue in selectedPlaylistFilters)
                            {
                                foreach (var listItem in PlaylistsFilterList.Items)
                                {
                                    var text = listItem?.ToString() ?? "";
                                    var itemValue = text.Split('(')[0].Trim();
                                    // Match exact for non-tag items; match by tag prefix for P# items
                                    var desiredTag = desiredValue.StartsWith("P", StringComparison.OrdinalIgnoreCase)
                                        ? desiredValue.Split(new[] { ' ', '-' }, 2, StringSplitOptions.TrimEntries)[0]
                                        : null;
                                    var itemTag = itemValue.StartsWith("P", StringComparison.OrdinalIgnoreCase)
                                        ? itemValue.Split(new[] { ' ', '-' }, 2, StringSplitOptions.TrimEntries)[0]
                                        : null;

                                    if (desiredTag != null && itemTag != null)
                                    {
                                        if (!string.Equals(itemTag, desiredTag, StringComparison.OrdinalIgnoreCase))
                                            continue;
                                    }
                                    else
                                    {
                                        if (!string.Equals(itemValue, desiredValue, StringComparison.OrdinalIgnoreCase))
                                            continue;
                                    }

                                    PlaylistsFilterList.SelectedItems.Add(listItem);
                                    break;
                                }
                            }
                        }
                        
                        PopulateVpbFilterLists(packagesToCount);

                        // Restore filter list sorting after lists are populated
                        RestoreFilterListsSorting();
                        
                        // Force refresh of the UI to ensure selections are properly displayed
                        StatusFilterList?.Items.Refresh();
                        
                        // CRITICAL: Set _isLoadingPackages=false AFTER all UI updates complete
                        // This prevents ApplyFilters from being called during the refresh
                        _isLoadingPackages = false;
                    }
                    finally
                    {
                        _suppressSelectionEvents = savedSuppressSelectionEvents;
                    }
                });
            }
            catch (Exception)
            {
                _suppressSelectionEvents = savedSuppressSelectionEvents;
            }
        }

        private void PopulateDateFilterList(Dictionary<string, VarMetadata> packagesToCount = null)
        {
            if (DateFilterList == null || _packageManager?.PackageMetadata == null) return;

            try
            {
                // Store current selection
                var selectedTag = "";
                if (DateFilterList.SelectedItem is ListBoxItem selectedItem)
                {
                    selectedTag = selectedItem.Tag?.ToString() ?? "";
                }

                // Clear and repopulate with counts
                DateFilterList.Items.Clear();
                var dateCounts = GetDateFilterCounts(packagesToCount ?? _packageManager.PackageMetadata);

                // Add all date filter options with counts
                var dateOptions = new[]
                {
                    new { Text = "All Time", Tag = "AllTime", Count = dateCounts["AllTime"] },
                    new { Text = "Today", Tag = "Today", Count = dateCounts["Today"] },
                    new { Text = "Past Week", Tag = "PastWeek", Count = dateCounts["PastWeek"] },
                    new { Text = "Past Month", Tag = "PastMonth", Count = dateCounts["PastMonth"] },
                    new { Text = "Past 3 Months", Tag = "Past3Months", Count = dateCounts["Past3Months"] },
                    new { Text = "Past Year", Tag = "PastYear", Count = dateCounts["PastYear"] },
                    new { Text = "Custom Range...", Tag = "CustomRange", Count = 0 }
                };

                foreach (var option in dateOptions)
                {
                    var displayText = option.Tag == "CustomRange" ? option.Text : $"{option.Text} ({option.Count})";
                    DateFilterList.Items.Add(displayText);

                    // Restore selection
                    if (option.Tag == selectedTag || (string.IsNullOrEmpty(selectedTag) && option.Tag == "AllTime"))
                    {
                        DateFilterList.SelectedItem = displayText;
                    }
                }

            }
            catch (Exception)
            {
            }
        }

        private Dictionary<string, int> GetDateFilterCounts(Dictionary<string, VarMetadata> packages)
        {
            if (packages == null)
            {
                return new Dictionary<string, int>
                {
                    ["AllTime"] = 0,
                    ["Today"] = 0,
                    ["PastWeek"] = 0,
                    ["PastMonth"] = 0,
                    ["Past3Months"] = 0,
                    ["PastYear"] = 0
                };
            }

            var counts = new Dictionary<string, int>
            {
                ["AllTime"] = packages.Count,
                ["Today"] = 0,
                ["PastWeek"] = 0,
                ["PastMonth"] = 0,
                ["Past3Months"] = 0,
                ["PastYear"] = 0
            };

            var now = DateTime.Now;
            var today = now.Date;

            foreach (var package in packages.Values)
            {
                var dateToCheck = package.ModifiedDate ?? package.CreatedDate;
                if (!dateToCheck.HasValue) continue;

                var date = dateToCheck.Value.Date;
                
                // Calculate days difference (positive = past, negative = future)
                var daysDiff = (today - date).TotalDays;
                
                // Count packages from the past (daysDiff >= 0)
                if (daysDiff >= 0 && daysDiff < 1)
                    counts["Today"]++;
                if (daysDiff >= 0 && daysDiff <= 7)
                    counts["PastWeek"]++;
                if (daysDiff >= 0 && daysDiff <= 30)
                    counts["PastMonth"]++;
                if (daysDiff >= 0 && daysDiff <= 90)
                    counts["Past3Months"]++;
                if (daysDiff >= 0 && daysDiff <= 365)
                    counts["PastYear"]++;
            }

            return counts;
        }

        // Cache for version lookups to avoid O(nÂ²) complexity
        private static readonly Dictionary<string, int> _versionCache = new Dictionary<string, int>();
        private static bool _versionCacheBuilt = false;
        
        private bool DetermineIfLatestVersion(VarMetadata metadata)
        {
            // Build version cache once for all packages
            if (!_versionCacheBuilt)
            {
                BuildVersionCache();
                _versionCacheBuilt = true;
            }
            
            // Extract base package name (creator.packagename) without version
            var parts = Path.GetFileNameWithoutExtension(metadata.Filename).Split('.');
            if (parts.Length < 3) return true; // If no version info, assume latest
            
            var basePackageName = string.Join(".", parts.Take(parts.Length - 1));
            var currentVersion = parts.LastOrDefault();
            
            if (!int.TryParse(currentVersion, out var currentVersionNumber)) return true;
            
            // O(1) lookup instead of O(n) search
            if (_versionCache.TryGetValue(basePackageName, out var maxVersion))
            {
                return currentVersionNumber >= maxVersion;
            }
            
            return true; // If not in cache, assume latest
        }
        
        private void BuildVersionCache()
        {
            var startTime = DateTime.Now;

            _versionCache.Clear();

            foreach (var kvp in _packageManager.PackageMetadata)
            {
                var metadata = kvp.Value;
                var parts = Path.GetFileNameWithoutExtension(metadata.Filename).Split('.');

                if (parts.Length >= 3 && int.TryParse(parts.LastOrDefault(), out var version))
                {
                    var basePackageName = string.Join(".", parts.Take(parts.Length - 1));

                    if (!_versionCache.ContainsKey(basePackageName) || _versionCache[basePackageName] < version)
                    {
                        _versionCache[basePackageName] = version;
                    }
                }
            }
        }


        #endregion

        #region Initialization Helpers

        /// <summary>
        /// Set up event handlers for keyboard navigation manager
        /// </summary>
        private void SetupKeyboardNavigationEvents()
        {
            if (_keyboardNavigationManager == null) return;

            // Connect keyboard navigation events
            _keyboardNavigationManager.RefreshRequested += () => RefreshPackages();
            _keyboardNavigationManager.ImageColumnsChanged += (delta) =>
            {
                if (delta > 0)
                {
                    IncreaseImageColumns_Click(this, new RoutedEventArgs());
                }
                else if (delta < 0)
                {
                    DecreaseImageColumns_Click(this, new RoutedEventArgs());
                }
            };
        }

        /// <summary>
        /// Initializes the PackageFileManager with the current selected folder
        /// </summary>
        private void InitializePackageFileManager(bool repositoryOnly = false)
        {
            _scanControl = null;
            _packageFileManager?.Dispose();
            if (_filterManager != null) _filterManager.RepositoryFolder = RepositoryFolder;
            try
            {
                if (!string.IsNullOrEmpty(_selectedFolder))
                {
                    if (!string.IsNullOrEmpty(_settingsManager.Settings.VarRepositoryFolder))
                        VarRepository.Validate(_selectedFolder, RepositoryFolder);
                    _packageFileManager = new PackageFileManager(_selectedFolder, _imageManager, RepositoryFolder)
                    {
                        BrowserAssistIntegration = _settingsManager?.Settings?.BrowserAssistIntegration ?? false
                    };

                    // Initialize package downloader
                    if (!repositoryOnly || _packageDownloader == null) InitializePackageDownloader();
                }
                else
                {
                    _packageFileManager = null;
                    
                    // Dispose package downloader
                    DisposePackageDownloader();
                }
            }
            catch (Exception)
            {
                _packageFileManager = null;
                DisposePackageDownloader();
            }
            finally
            {
                if (_packageManager != null) _packageManager.FileManager = _packageFileManager;
            }
        }

        /// <summary>
        /// Calculate the number of dependents for each package using the dependency graph
        /// This is now O(n) instead of O(n²) thanks to the pre-built graph
        /// </summary>
        private Dictionary<string, int> CalculateDependentsCount()
        {
            // Use cached result if PackageMetadata hasn't changed
            if (_cachedDependentsCount != null && _packageManager?.PackageMetadata?.Count == _cachedPackageMetadataVersion)
            {
                return _cachedDependentsCount;
            }
            
            var dependentsCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            
            if (_packageManager?.PackageMetadata == null)
                return dependentsCount;
            
            // Use the dependency graph for O(1) lookups per package
            foreach (var kvp in _packageManager.PackageMetadata)
            {
                var metadata = kvp.Value;
                var packageFullName = $"{metadata.CreatorName}.{metadata.PackageName}.{metadata.Version}";
                var displayName = GetPackageDisplayKey(kvp.Key, metadata);

                // Get dependents count from the graph (var-to-var)
                var count = _packageManager.GetPackageDependentsCount(packageFullName);

                // Also count custom dependents (local scene/look files)
                var baseName = $"{metadata.CreatorName}.{metadata.PackageName}";
                List<CustomDependencyLink> customLinks = null;
                lock (_customDependencyIndexLock)
                {
                    if (_customDependencyIndex.TryGetValue(baseName, out var indexLinks) && indexLinks?.Count > 0)
                        customLinks = new List<CustomDependencyLink>(indexLinks);
                }
                if (customLinks != null)
                {
                    var customCount = customLinks
                        .Where(l => l?.Item != null && l.DependencyInfo != null && l.DependencyInfo.IsSatisfiedBy(metadata.Version))
                        .GroupBy(l => l.Item.FilePath ?? l.Item.Name, StringComparer.OrdinalIgnoreCase)
                        .Count();
                    count += customCount;
                }

                if (count > 0)
                {
                    dependentsCount[displayName] = count;
                }
            }
            
            // Cache the result
            _cachedDependentsCount = dependentsCount;
            _cachedPackageMetadataVersion = _packageManager.PackageMetadata.Count;
            
            return dependentsCount;
        }

        #endregion

        #region Status Management

        /// <summary>
        /// Updates the status text in the title bar
        /// </summary>
        private void SetStatus(string message)
        {
            if (StatusText != null)
            {
                StatusText.Text = message;
            }
            this.Title = $"VPM - {message}";
            UpdateStatusBarMeta();
        }

        private void UpdateStatusBarMeta()
        {
            if (StatusModeText != null)
                StatusModeText.Text = LocalizedLabelConverter.Label(_currentContentMode ?? "Packages");

            if (StatusSelectionText == null)
                return;

            int n;
            if (_currentContentMode == "Custom" || _currentContentMode == "Presets")
                n = CustomAtomDataGrid?.SelectedItems?.Count ?? 0;
            else if (_currentContentMode == "Scenes")
                n = ScenesDataGrid?.SelectedItems?.Count ?? 0;
            else
                n = PackageDataGrid?.SelectedItems?.Count ?? 0;

            StatusSelectionText.Text = n == 0 ? "" : (UiText.IsChinese ? $"选中 {n} 项" : $"{n} selected");
        }

        /// <summary>
        /// Ensures VAM folder is selected, shows error if not
        /// </summary>
        private bool EnsureVamFolderSelected()
        {
            if (_packageFileManager == null)
            {
                CustomMessageBox.Show("Please select a VAM folder first.", "No VAM Folder",
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        /// <summary>
        /// Greys out the VaM Hub and Updates buttons during package loading
        /// </summary>
        private void DisableHubButtons()
        {
            // Use BeginInvoke to prevent UI blocking when called from background threads
            Dispatcher.BeginInvoke(() =>
            {
                if (VamHubImageButton != null)
                {
                    VamHubImageButton.IsEnabled = false;
                    VamHubImageButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(60, 60, 60));
                    VamHubImageButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 100, 100));
                }
                if (CheckUpdatesImageButton != null)
                {
                    CheckUpdatesImageButton.IsEnabled = false;
                    CheckUpdatesImageButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(60, 60, 60));
                    CheckUpdatesImageButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 100, 100));
                }
            });
        }

        /// <summary>
        /// Restores the VaM Hub and Updates buttons after package loading completes
        /// </summary>
        private void EnableHubButtons()
        {
            // Use BeginInvoke to prevent UI blocking when called from background threads
            Dispatcher.BeginInvoke(() =>
            {
                if (VamHubImageButton != null)
                {
                    VamHubImageButton.IsEnabled = true;
                    VamHubImageButton.ClearValue(System.Windows.Controls.Button.BackgroundProperty);
                    VamHubImageButton.ClearValue(System.Windows.Controls.Button.ForegroundProperty);
                }
                if (CheckUpdatesImageButton != null)
                {
                    CheckUpdatesImageButton.IsEnabled = true;
                    CheckUpdatesImageButton.ClearValue(System.Windows.Controls.Button.BackgroundProperty);
                    CheckUpdatesImageButton.ClearValue(System.Windows.Controls.Button.ForegroundProperty);
                }
            });
        }

        #endregion
    }
}

