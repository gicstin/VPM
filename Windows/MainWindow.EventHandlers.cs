using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using VPM.Models;
using VPM.Services;
using VPM.Services.Vpb;

namespace VPM
{
    /// <summary>
    /// Event handlers functionality for MainWindow
    /// </summary>
    public partial class MainWindow
    {
        private const double PaneGrabHandleWidth = 12;
        private const double PaneSplitterVisibleWidth = 8;

        private void ApplyPaneVisibility(AppSettings settings)
        {
            if (settings == null)
                return;

            // Filters (left)
            bool showFilters = settings.ShowFiltersPane;
            if (LeftPanelColumn != null)
            {
                LeftPanelColumn.MinWidth = showFilters ? 150 : 0;
                LeftPanelColumn.Width = showFilters
                    ? new GridLength(Math.Max(0.1, settings.LeftPanelWidth), GridUnitType.Star)
                    : new GridLength(PaneGrabHandleWidth);
            }
            if (LeftSplitterColumn != null)
                LeftSplitterColumn.Width = showFilters ? new GridLength(PaneSplitterVisibleWidth) : new GridLength(PaneGrabHandleWidth);
            if (LeftPaneSplitter != null)
                LeftPaneSplitter.Visibility = Visibility.Visible;
            if (ShowFiltersPaneMenuItem != null)
            {
                ShowFiltersPaneMenuItem.SetResourceReference(MenuItem.HeaderProperty, showFilters ? "Ui.HideFilters" : "Ui.ShowFilters");
            }

            // Dependencies (right)
            bool showDeps = settings.ShowDependenciesPane;
            if (RightPanelColumn != null)
            {
                RightPanelColumn.MinWidth = showDeps ? 200 : 0;
                RightPanelColumn.Width = showDeps
                    ? new GridLength(Math.Max(0.1, settings.RightPanelWidth), GridUnitType.Star)
                    : new GridLength(PaneGrabHandleWidth);
            }
            if (CenterRightSplitterColumn != null)
                CenterRightSplitterColumn.Width = showDeps ? new GridLength(PaneSplitterVisibleWidth) : new GridLength(PaneGrabHandleWidth);
            if (DepsPaneSplitter != null)
                DepsPaneSplitter.Visibility = Visibility.Visible;
            if (ShowDependenciesPaneMenuItem != null)
            {
                ShowDependenciesPaneMenuItem.SetResourceReference(MenuItem.HeaderProperty, showDeps ? "Ui.HideDependencies" : "Ui.ShowDependencies");
            }

            // Images (far right)
            bool showImages = settings.ShowImagesPane;
            if (ImagesPanelColumn != null)
            {
                ImagesPanelColumn.MinWidth = showImages ? 150 : 0;
                ImagesPanelColumn.Width = showImages
                    ? new GridLength(Math.Max(0.1, settings.ImagesPanelWidth), GridUnitType.Star)
                    : new GridLength(PaneGrabHandleWidth);
            }
            if (RightImagesSplitterColumn != null)
                RightImagesSplitterColumn.Width = showImages ? new GridLength(PaneSplitterVisibleWidth) : new GridLength(PaneGrabHandleWidth);
            if (ImagesPaneSplitter != null)
                ImagesPaneSplitter.Visibility = Visibility.Visible;

            if (ShowImagesPaneMenuItem != null)
            {
                ShowImagesPaneMenuItem.SetResourceReference(MenuItem.HeaderProperty, showImages ? "Ui.HideImages" : "Ui.ShowImages");
            }
        }

        private void ToggleFiltersPaneMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var settings = _settingsManager?.Settings;
            if (settings == null)
                return;

            // capture current width before hiding
            if (settings.ShowFiltersPane && LeftPanelColumn?.Width.IsStar == true)
            {
                settings.LeftPanelWidth = LeftPanelColumn.Width.Value;
            }

            settings.ShowFiltersPane = !settings.ShowFiltersPane;
            ApplyPaneVisibility(settings);
        }

        private void ToggleDependenciesPaneMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var settings = _settingsManager?.Settings;
            if (settings == null)
                return;

            if (settings.ShowDependenciesPane && RightPanelColumn?.Width.IsStar == true)
            {
                settings.RightPanelWidth = RightPanelColumn.Width.Value;
            }

            settings.ShowDependenciesPane = !settings.ShowDependenciesPane;
            ApplyPaneVisibility(settings);
        }

        private void ToggleImagesPaneMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var settings = _settingsManager?.Settings;
            if (settings == null)
                return;

            if (settings.ShowImagesPane && ImagesPanelColumn?.Width.IsStar == true)
            {
                settings.ImagesPanelWidth = ImagesPanelColumn.Width.Value;
            }

            settings.ShowImagesPane = !settings.ShowImagesPane;
            ApplyPaneVisibility(settings);
        }

        private void LeftPaneSplitter_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ToggleFiltersPaneMenuItem_Click(sender, e);
        }

        private void LeftPaneSplitter_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2)
                return;

            e.Handled = true;
            ToggleFiltersPaneMenuItem_Click(sender, e);
        }

        private void DepsPaneSplitter_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ToggleDependenciesPaneMenuItem_Click(sender, e);
        }

        private void DepsPaneSplitter_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2)
                return;

            e.Handled = true;
            ToggleDependenciesPaneMenuItem_Click(sender, e);
        }

        private void ImagesPaneSplitter_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ToggleImagesPaneMenuItem_Click(sender, e);
        }

        private void ImagesPaneSplitter_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2)
                return;

            e.Handled = true;
            ToggleImagesPaneMenuItem_Click(sender, e);
        }

        #region Console P/Invoke
        
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AllocConsole();
        
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeConsole();
        
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();
        
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);
        
        private const int SW_HIDE = 0;
        private const int SW_SHOW = 5;
        private const int SM_CXFRAME = 32;
        private const int SM_CXPADDEDBORDER = 92;
        
        #endregion
        #region Selection Event Handlers
        
        // Drag selection variables
        private bool _isDragging = false;
        private Point _dragStartPoint;
        private object _dragStartItem = null; // Can be DataGridRow or ListViewItem
        private MouseButton? _dragButton = null;
        private DispatcherTimer _dragWatchTimer;

        // Track currently displayed selection to prevent duplicate image loading
        private List<string> _currentlyDisplayedPackages = new List<string>();
        private List<string> _currentlyDisplayedDependencies = new List<string>();
        
        // Cached package lookup for ConvertDependenciesToPackages (avoids rebuilding on every call)
        private Dictionary<string, List<(string key, int version)>> _packageLookupCache;
        private int _packageLookupCacheVersion = -1;
        
        // Debounce timer for dependency selection changes
        private DispatcherTimer _dependencySelectionDebounceTimer;
        
        // Debounce timers for search boxes
        private DispatcherTimer _packageSearchDebounceTimer;
        private DispatcherTimer _depsSearchDebounceTimer;
        private DispatcherTimer _creatorsSearchDebounceTimer;
        
        // Flag to prevent concurrent image display operations


        private void PackageDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Auto-select duplicate counterparts
            if (e?.AddedItems != null && e.AddedItems.Count > 0 && !_suppressSelectionEvents)
            {
                _suppressSelectionEvents = true;
                try
                {
                    foreach (var addedItem in e.AddedItems)
                    {
                        if (addedItem is PackageItem pkg && pkg.IsDuplicate)
                        {
                            // Find and select the duplicate counterpart
                            if (PackageDataGrid.ItemsSource != null)
                            {
                                foreach (var item in PackageDataGrid.ItemsSource)
                                {
                                    if (item is PackageItem otherPkg && 
                                        otherPkg.IsDuplicate && 
                                        otherPkg.DisplayName == pkg.DisplayName &&
                                        otherPkg.Name != pkg.Name && // Different entry (one is #loaded)
                                        !PackageDataGrid.SelectedItems.Contains(otherPkg))
                                    {
                                        PackageDataGrid.SelectedItems.Add(otherPkg);
                                        break; // Only one counterpart per package
                                    }
                                }
                            }
                        }
                    }
                }
                finally
                {
                    _suppressSelectionEvents = false;
                }
            }
            
            // Update toolbar buttons
            UpdateToolbarButtons();
            UpdateStatusBarMeta();
            UpdateHubOverviewTabVisibility();
            RefreshVpbTagsTab();

            if (_suppressSelectionEvents) return;

            // If user is currently viewing Hub Overview, show an immediate loading state
            // while the new selection's Hub page lookup/navigation is running.
            ShowHubOverviewLoadingForSelectionChangeIfNeeded();

            if (PackageDataGrid?.SelectedItems?.Count == 0)
            {
                Dependencies.Clear();
                DependenciesCountText.Text = "(0)";
                DependentsCountText.Text = "(0)";
                ClearCategoryTabs();
                ClearImageGrid();
                SetStatus(UiText.Get("NoPackagesSelected"));
                return;
            }

            // If drag selection is in progress, skip image loading and wait for mouse release
            if (_isDragging)
            {
                // Start or restart the drag watch timer to detect when drag ends
                if (_dragWatchTimer == null)
                {
                    _dragWatchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                    _dragWatchTimer.Tick += DragWatchTimer_Tick;
                }
                _dragWatchTimer.Start();
                return; // Skip image loading during drag
            }

            // Cancel any pending package selection update
            _packageSelectionCts?.Cancel();
            _packageSelectionCts?.Dispose();
            _packageSelectionCts = new System.Threading.CancellationTokenSource();
            var packageToken = _packageSelectionCts.Token;

            // Trigger debounced package selection handler
            _packageSelectionDebouncer?.Trigger();

            // Schedule the actual content update after debounce delay
            _ = Task.Delay(SELECTION_DEBOUNCE_DELAY_MS, packageToken).ContinueWith(_ =>
            {
                // Check if this operation was cancelled
                if (packageToken.IsCancellationRequested)
                    return;

                Dispatcher.Invoke(async () =>
                {
                    // Safeguard: if selection is too large, avoid heavy work
                    if (PackageDataGrid?.SelectedItems?.Count > _settingsManager.Settings.MaxSafeSelection)
                    {
                        PackageInfoTextBlock.Text = (UiText.IsChinese ? $"{PackageDataGrid.SelectedItems.Count} 个包已选中，超出预览上限\n\n" : $"{PackageDataGrid.SelectedItems.Count} packages selected – selection too large to preview\n\n") +
                            (UiText.IsChinese ? $"预览上限为 {_settingsManager.Settings.MaxSafeSelection} 个包。" : $"Preview limit: {_settingsManager.Settings.MaxSafeSelection} packages (configurable via Config ' Preview Selection Limit)");
                        PreviewImages.Clear();
                        Dependencies.Clear();
                        ClearCategoryTabs();
                        UpdatePackageButtonBar();
                        UpdatePackageSearchClearButton();
                        return;
                    }

                    await RefreshSelectionDisplaysImmediate();
                    
                    // Update only package search clear button visibility after main table selection changes
                    UpdatePackageSearchClearButton();
                });
            });
        }

        private void StatusFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents)
            {
                return;
            }
            
            // Apply filters immediately when selection changes
            ApplyFilters();
            // Status filter doesn't have its own clear button, so update all
            UpdateClearButtonVisibility();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void CreatorsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            // Apply filters immediately when selection changes
            ApplyFilters();
            // Update only creators clear button
            UpdateCreatorsClearButton();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void ContentTypesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            // Apply filters immediately when selection changes
            ApplyFilters();
            // Update only content types clear button
            UpdateContentTypesClearButton();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void LicenseTypeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            // Apply filters immediately when selection changes
            ApplyFilters();
            // Update only license type clear button
            UpdateLicenseTypeClearButton();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void FileSizeFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            // Apply filters immediately when selection changes
            ApplyFilters();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void SubfoldersFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            // Apply filters immediately when selection changes
            ApplyFilters();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void DamagedFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            // Apply filters immediately when selection changes
            ApplyFilters();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void DestinationsFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            // Apply filters immediately when selection changes
            ApplyFilters();
            UpdateClearAllFiltersButtonVisibility();
        }

        private void PlaylistsFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Prevent recursion during programmatic updates
            if (_suppressSelectionEvents) return;

            ApplyFilters();
            UpdateClearAllFiltersButtonVisibility();
        }


        private void DependenciesDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Skip if selection events are suppressed
            if (_suppressDependenciesSelectionEvents)
                return;
                
            // Update dependencies button bar based on selection
            UpdateDependenciesButtonBar();

            // Update only deps search clear button visibility after deps selection changes
            UpdateDepsSearchClearButton();
            
            // Update download button visibility based on missing dependencies
            UpdateDownloadMissingButtonVisibility();

            // Debounce the image display to prevent excessive reloading during rapid selection changes
            DebounceDependencyImageDisplay();
        }

        private void DebounceDependencyImageDisplay()
        {
            // Cancel any pending dependency image display
            _dependencySelectionDebounceTimer?.Stop();
            
            // Create new timer for debounced dependency image display
            _dependencySelectionDebounceTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(75) // Fast debounce for responsive UI
            };
            
            _dependencySelectionDebounceTimer.Tick += (s, args) =>
            {
                _dependencySelectionDebounceTimer.Stop();
                DisplaySelectedDependenciesImages();
            };
            
            _dependencySelectionDebounceTimer.Start();
        }

        #endregion

        #region Text Change Handlers

        private void PackageSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && PackageDataGrid != null && this.IsLoaded)
            {
                // Update package search clear button visibility immediately for responsiveness
                UpdatePackageSearchClearButton();

                // Debounce the search
                _packageSearchDebounceTimer?.Stop();
                if (_packageSearchDebounceTimer == null)
                {
                    _packageSearchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                    _packageSearchDebounceTimer.Tick += (s, args) =>
                    {
                        _packageSearchDebounceTimer.Stop();
                        try
                        {
                            if (string.IsNullOrWhiteSpace(textBox.Text))
                            {
                                FilterPackages(""); // Empty string to show all
                            }
                            else
                            {
                                FilterPackages(textBox.Text);
                            }
                        }
                        catch
                        {
                            // Ignore errors
                        }
                    };
                }
                _packageSearchDebounceTimer.Start();
            }
        }

        private void FilterByCreator_Click(object sender, RoutedEventArgs e)
        {
            FilterByCreatorFromSelectedPackage();
        }

        private void FilterByCreatorFromSelectedPackage()
        {
            if (PackageDataGrid?.SelectedItems?.Count != 1)
                return;

            var selectedPackage = PackageDataGrid.SelectedItems.Cast<PackageItem>().FirstOrDefault();
            if (selectedPackage == null)
                return;

            var creator = selectedPackage.Creator ?? "";
            if (string.IsNullOrWhiteSpace(creator))
                return;

            if (CreatorsList == null)
                return;

            try
            {
                _suppressSelectionEvents = true;
                CreatorsList.SelectedItems.Clear();

                // Items are stored as "Creator (count)" strings
                foreach (var item in CreatorsList.Items)
                {
                    if (item is string s)
                    {
                        var value = ExtractFilterValue(s);
                        if (value.Equals(creator, StringComparison.OrdinalIgnoreCase))
                        {
                            CreatorsList.SelectedItems.Add(item);
                            break;
                        }
                    }
                }
            }
            finally
            {
                _suppressSelectionEvents = false;
            }

            ApplyFilters();
            UpdateCreatorsClearButton();
        }
        
        private void DepsSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && DependenciesDataGrid != null && this.IsLoaded)
            {
                // Update deps search clear button visibility immediately
                UpdateDepsSearchClearButton();

                // Debounce the search
                _depsSearchDebounceTimer?.Stop();
                if (_depsSearchDebounceTimer == null)
                {
                    _depsSearchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                    _depsSearchDebounceTimer.Tick += (s, args) =>
                    {
                        _depsSearchDebounceTimer.Stop();
                        try
                        {
                            if (string.IsNullOrWhiteSpace(textBox.Text))
                            {
                                FilterDependencies(""); // Empty string to show all
                            }
                            else
                            {
                                FilterDependencies(textBox.Text);
                            }
                        }
                        catch
                        {
                            // Ignore errors
                        }
                    };
                }
                _depsSearchDebounceTimer.Start();
            }
        }

        private void CreatorsSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && this.IsLoaded)
            {
                // Update creators clear button visibility immediately
                UpdateCreatorsClearButton();

                // Debounce the search
                _creatorsSearchDebounceTimer?.Stop();
                if (_creatorsSearchDebounceTimer == null)
                {
                    _creatorsSearchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                    _creatorsSearchDebounceTimer.Tick += (s, args) =>
                    {
                        _creatorsSearchDebounceTimer.Stop();
                        try
                        {
                            if (string.IsNullOrWhiteSpace(textBox.Text))
                            {
                                FilterCreators(""); // Empty string to show all
                            }
                            else
                            {
                                FilterCreators(textBox.Text);
                            }
                        }
                        catch
                        {
                            // Ignore errors
                        }
                    };
                }
                _creatorsSearchDebounceTimer.Start();
            }
        }

        #endregion

        #region Focus Handlers

        private void PackageSearchBox_GotFocus(object sender, RoutedEventArgs e)
        {
            // No-op: watermark UI is handled in XAML, not by mutating TextBox.Text.
        }

        private void PackageSearchBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // No-op: watermark UI is handled in XAML, not by mutating TextBox.Text.
        }

        private void DepsSearchBox_GotFocus(object sender, RoutedEventArgs e)
        {
            // No-op: watermark UI is handled in XAML, not by mutating TextBox.Text.
        }

        private void DepsSearchBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // No-op: watermark UI is handled in XAML, not by mutating TextBox.Text.
        }

        private void CreatorsSearchBox_GotFocus(object sender, RoutedEventArgs e)
        {
            // No-op: watermark UI is handled in XAML, not by mutating TextBox.Text.
        }

        private void CreatorsSearchBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // No-op: watermark UI is handled in XAML, not by mutating TextBox.Text.
        }

        private void DependenciesDataGrid_GotFocus(object sender, RoutedEventArgs e)
        {
            _dependenciesDataGridHasFocus = true;
            UpdateDependenciesButtonBar();
        }

        private void DependenciesDataGrid_LostFocus(object sender, RoutedEventArgs e)
        {
            _dependenciesDataGridHasFocus = false;
            UpdateDependenciesButtonBar();
        }

        #endregion

        #region Mouse Handlers

        private void PackageDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            try
            {
                // Check if we actually clicked on a row (not on empty space)
                var dataGrid = sender as DataGrid;
                var hitTest = VisualTreeHelper.HitTest(dataGrid, e.GetPosition(dataGrid));
                var row = FindParent<DataGridRow>(hitTest?.VisualHit as DependencyObject);
                
                if (row == null)
                {
                    // Clicked on empty space, not a row
                    return;
                }

                // Only handle if exactly 1 item is selected (ignore group selections)
                if (PackageDataGrid.SelectedItems.Count != 1)
                {
                    return;
                }

                var selectedPackage = PackageDataGrid.SelectedItems[0] as PackageItem;
                if (selectedPackage == null)
                {
                    return;
                }

                // Handle based on status
                if (selectedPackage.Status == "Loaded" || selectedPackage.Status == "Available" || selectedPackage.Status == "Archived" || selectedPackage.IsExternal)
                {
                    // Open folder path for loaded/available/archived/external packages
                    OpenPackageFolderPath(selectedPackage);
                }
                else if (selectedPackage.Status == "Missing")
                {
                    // Copy to clipboard for missing packages
                    CopyPackageToClipboard(selectedPackage);
                }
                
                // Mark event as handled to prevent further processing
                e.Handled = true;
            }
            catch (Exception ex)
            {
                SetStatus($"Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Resolves the on-disk path for a package, falling back to PackageFileManager when metadata is stale.
        /// </summary>
        private string ResolvePackageFilePath(PackageItem packageItem, VarMetadata metadata)
        {
            if (metadata != null && !string.IsNullOrEmpty(metadata.FilePath) && File.Exists(metadata.FilePath))
                return metadata.FilePath;

            if (_packageFileManager == null)
                return null;

            PackageFileInfo fileInfo = !string.IsNullOrEmpty(packageItem.MetadataKey)
                ? _packageFileManager.GetPackageFileInfoByMetadataKey(packageItem.MetadataKey)
                : _packageFileManager.GetPackageFileInfo(packageItem.Name);

            if (!string.IsNullOrEmpty(fileInfo?.CurrentPath) && File.Exists(fileInfo.CurrentPath))
                return fileInfo.CurrentPath;

            var resolvedPath = _packageFileManager.ResolveDependencyToFilePath(packageItem.Name);
            return !string.IsNullOrEmpty(resolvedPath) && File.Exists(resolvedPath) ? resolvedPath : null;
        }

        private void OpenPackageFolderPath(PackageItem package)
        {
            try
            {
                if (_packageFileManager == null)
                {
                    SetStatus(UiText.Get("PackageFileManagerNotInitialized"));
                    return;
                }

                VarMetadata metadata = null;
                _packageManager?.PackageMetadata?.TryGetValue(package.MetadataKey, out metadata);
                var filePath = ResolvePackageFilePath(package, metadata);

                if (!string.IsNullOrEmpty(filePath))
                {
                    OpenFolderAndSelectFile(filePath);
                    SetStatus((UiText.IsChinese ? $"已打开所在目录 {package.Name}" : $"Opened folder for: {package.Name}"));
                }
                else
                {
                    SetStatus($"File not found: {package.Name}");
                }
            }
            catch (Exception ex)
            {
                SetStatus((UiText.IsChinese ? $"无法打开目录 {ex.Message}" : $"Failed to open folder: {ex.Message}"));
            }
        }

        private void CopyPackageToClipboard(PackageItem package)
        {
            try
            {
                System.Windows.Clipboard.SetText(package.Name);
                SetStatus((UiText.IsChinese ? $"已复制到剪贴板 {package.Name}" : $"Copied to clipboard: {package.Name}"));
            }
            catch (Exception ex)
            {
                SetStatus((UiText.IsChinese ? $"复制到剪贴板失败 {ex.Message}" : $"Failed to copy to clipboard: {ex.Message}"));
            }
        }


        private void DragWatchTimer_Tick(object sender, EventArgs e)
        {
            if (!Mouse.LeftButton.HasFlag(MouseButtonState.Pressed) && !Mouse.RightButton.HasFlag(MouseButtonState.Pressed))
            {
                _dragWatchTimer?.Stop();
                _isDragging = false;
                _dragButton = null;
                _dragStartItem = null;
                _suppressSelectionEvents = false;
                
                // Trigger image loading now that drag has ended
                // This ensures images are only loaded after the user finishes selecting rows
                if (PackageDataGrid?.SelectedItems?.Count > 0)
                {
                    // Re-trigger the selection changed handler to load images
                    PackageDataGrid_SelectionChanged(PackageDataGrid, null);
                }
            }
        }

        private void PackageSortButton_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            try
            {
                // Context-aware: use appropriate grid based on current content mode
                DataGrid targetGrid = _currentContentMode switch
                {
                    "Scenes" => ScenesDataGrid,
                    "Presets" => CustomAtomDataGrid,
                    "Custom" => CustomAtomDataGrid,
                    _ => PackageDataGrid
                };
                
                if (targetGrid == null || targetGrid.Items.Count == 0)
                    return;

                // Get current selected index
                int currentIndex = targetGrid.SelectedIndex;
                
                // Determine new index based on scroll direction
                int newIndex;
                if (e.Delta > 0)
                {
                    // Scroll up - move selection up (previous item)
                    newIndex = Math.Max(0, currentIndex - 1);
                }
                else
                {
                    // Scroll down - move selection down (next item)
                    newIndex = Math.Min(targetGrid.Items.Count - 1, currentIndex + 1);
                }

                // Only update if index changed
                if (newIndex != currentIndex)
                {
                    targetGrid.SelectedIndex = newIndex;
                    targetGrid.ScrollIntoView(targetGrid.SelectedItem);
                }

                // Mark event as handled to prevent scrolling the DataGrid itself
                e.Handled = true;
            }
            catch { }
        }

        private void DependenciesSortButton_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            try
            {
                if (DependenciesDataGrid == null || DependenciesDataGrid.Items.Count == 0)
                    return;

                // Treat sort button scrolling as if the DataGrid has focus for keyboard shortcut display
                _dependenciesDataGridHasFocus = true;

                // Get current selected index
                int currentIndex = DependenciesDataGrid.SelectedIndex;
                
                // Determine new index based on scroll direction
                int newIndex;
                if (e.Delta > 0)
                {
                    // Scroll up - move selection up (previous item)
                    newIndex = Math.Max(0, currentIndex - 1);
                }
                else
                {
                    // Scroll down - move selection down (next item)
                    newIndex = Math.Min(DependenciesDataGrid.Items.Count - 1, currentIndex + 1);
                }

                // Only update if index changed
                if (newIndex != currentIndex)
                {
                    DependenciesDataGrid.SelectedIndex = newIndex;
                    DependenciesDataGrid.ScrollIntoView(DependenciesDataGrid.SelectedItem);
                    // Update button bar to show keyboard shortcuts
                    UpdateDependenciesButtonBar();
                }

                // Mark event as handled to prevent scrolling the DataGrid itself
                e.Handled = true;
            }
            catch { }
        }

        private void FilterArea_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Forward mouse wheel events from the button area to the filter ScrollViewer
            if (FilterScrollViewer != null)
            {
                // Calculate scroll amount (standard is 120 units per notch)
                double scrollAmount = -e.Delta / 3.0; // Adjust sensitivity as needed
                FilterScrollViewer.ScrollToVerticalOffset(FilterScrollViewer.VerticalOffset + scrollAmount);
                e.Handled = true; // Prevent event from bubbling up
            }
        }

        #endregion

        #region Menu Event Handlers

        private void SelectRootFolder_Click(object sender, RoutedEventArgs e)
        {
            // Use Windows Forms FolderBrowserDialog as fallback
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = UiText.Get("SelectVAMRootFolder");
                dialog.ShowNewFolderButton = false;
                
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    // Do not reuse a different installation's custom repository.
                    if (!string.Equals(Path.TrimEndingDirectorySeparator(_selectedFolder), dialog.SelectedPath, StringComparison.OrdinalIgnoreCase))
                    {
                        _settingsManager.Settings.VarRepositoryFolder = "";
                        _settingsManager.Settings.WhitelistLibraryConsolidated = false;
                    }
                    _settingsManager.Settings.SelectedFolder = dialog.SelectedPath;
                    _selectedFolder = dialog.SelectedPath;
                    
                    // OnSettingsChanged initializes the manager for the new folder.
                    
                    UpdateUI();
                    SetStatus((UiText.IsChinese ? $"已选择目录 {System.IO.Path.GetFileName(_selectedFolder)}" : $"Selected folder: {System.IO.Path.GetFileName(_selectedFolder)}"));
                    RefreshVpbToolbarChrome();
                    
                    RefreshPackages();
                }
            }
        }
        
        private void RefreshPackages_Click(object sender, RoutedEventArgs e)
        {
            // Hold Shift for full refresh, otherwise use incremental
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                SetStatus(UiText.Get("FullRefreshRequested"));
                RefreshPackages();
            }
            else
            {
                RefreshPackages();
            }
        }

        private async void ArchiveOldVersions_Click(object sender, RoutedEventArgs e)
        {
            await ArchiveOldVersionsFromMenu();
        }

        private async void ArchiveOldButton_Click(object sender, RoutedEventArgs e)
        {
            await ArchiveSelectedOldVersions();
        }

        private async void FixSelectedDuplicates_Click(object sender, RoutedEventArgs e)
        {
            await FixSelectedDuplicates();
        }

        private async Task ArchiveOldVersionsFromMenu()
        {
            try
            {
                var oldVersions = _packageManager.GetOldVersionPackages();
                
                if (oldVersions.Count == 0)
                {
                    DarkMessageBox.Show(UiText.Get("AllPackagesAreAtTheirLatestVersions"), UiText.Get("NoOldVersionsFound"),
                                      MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                // Check if any old versions have dependents
                var packagesWithDependents = _packageManager.CheckPackagesForDependents(oldVersions);
                var warningMessage = _packageManager.GetDependentsWarningMessage(packagesWithDependents);

                int unused = 0;
                try
                {
                    using var db = new VPM.Services.Vpb.VpbLocalDbReader(_selectedFolder);
                    var usage = db.LoadUsage();
                    var ratings = VPM.Services.Vpb.VpbRatingsStore.LoadPackageRatings(_selectedFolder);
                    unused = oldVersions.Count(m =>
                    {
                        var uid = VPM.Services.Vpb.VpbLibraryData.UidFor(m);
                        return !usage.TryGetValue(uid, out var row) || row.UseCount == 0;
                    });
                    oldVersions = oldVersions
                        .OrderBy(m =>
                        {
                            var uid = VPM.Services.Vpb.VpbLibraryData.UidFor(m);
                            return usage.TryGetValue(uid, out var row) ? row.UseCount : 0;
                        })
                        .ThenBy(m => ratings.TryGetValue(VPM.Services.Vpb.VpbLibraryData.UidFor(m), out var r) ? r : 0)
                        .ThenByDescending(m => m.FileSize)
                        .ToList();
                }
                catch { }
                
                var message = (UiText.IsChinese ? $"发现 {oldVersions.Count} 个旧版本包。\n\n" : $"Found {oldVersions.Count} old version package(s).\n\n") +
                             (UiText.IsChinese ? $"这些包将移到以下目录\n" : $"These packages will be moved to:\n") +
                             $"{Path.Combine(_selectedFolder, "ArchivedPackages", "OldPackages")}\n\n";

                if (unused > 0)
                    message += (UiText.IsChinese ? $"其中 {unused} 个没有 VPB 游戏内使用记录。\n\n" : $"{unused} have no VPB in-game usage (never opened or no history).\n\n");
                
                if (!string.IsNullOrEmpty(warningMessage))
                {
                    message += warningMessage + "\n";
                }
                
                message += UiText.Get("DoYouWantToContinue");
                
                var result = DarkMessageBox.Show(message, UiText.Get("ArchiveOldVersions"),
                                                MessageBoxButton.YesNo, MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes)
                {
                    await ArchiveOldVersionsAsync(oldVersions);
                }
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show((UiText.IsChinese ? $"归档旧版本失败 {ex.Message}" : $"Failed to archive old versions: {ex.Message}"), UiText.Get("Error"),
                                  MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task ArchiveSelectedOldVersions()
        {
            try
            {
                var selectedPackages = PackageDataGrid.SelectedItems.Cast<PackageItem>().ToList();
                var oldVersionPackages = new List<VarMetadata>();
                
                foreach (var package in selectedPackages)
                {
                    if (package.IsOldVersion && _packageManager.PackageMetadata.TryGetValue(package.MetadataKey, out var metadata))
                    {
                        oldVersionPackages.Add(metadata);
                    }
                }
                
                if (oldVersionPackages.Count == 0)
                {
                    DarkMessageBox.Show(UiText.Get("NoOldVersionPackagesSelected"), UiText.Get("ArchiveOldVersions"),
                                      MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                // Create custom dialog with Archive All button
                var dialog = new ConfirmArchiveWindow(
                    oldVersionPackages.Count,
                    Path.Combine(_selectedFolder, "ArchivedPackages", "OldPackages"),
                    _packageManager.GetOldVersionPackages().Count
                );
                
                dialog.Owner = this;
                var dialogResult = dialog.ShowDialog();
                
                if (dialogResult == true)
                {
                    if (dialog.ArchiveAll)
                    {
                        // Show list of all old packages
                        var allOldPackages = _packageManager.GetOldVersionPackages();
                        var listDialog = new ArchiveAllOldWindow(
                            allOldPackages,
                            Path.Combine(_selectedFolder, "ArchivedPackages", "OldPackages")
                        );
                        listDialog.Owner = this;
                        
                        if (listDialog.ShowDialog() == true)
                        {
                            await ArchiveOldVersionsAsync(allOldPackages);
                        }
                    }
                    else
                    {
                        // Archive only selected
                        await ArchiveOldVersionsAsync(oldVersionPackages);
                    }
                }
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show((UiText.IsChinese ? $"归档旧版本失败 {ex.Message}" : $"Failed to archive old versions: {ex.Message}"), UiText.Get("Error"),
                                  MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SetMaxSafeSelection_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && int.TryParse(menuItem.Tag?.ToString(), out int value))
            {
                _settingsManager.Settings.MaxSafeSelection = value;
                SetStatus($"Preview selection limit set to {value} packages");
                
                // Refresh current selection display if needed
                if (PackageDataGrid?.SelectedItems?.Count > 0)
                {
                    PackageDataGrid_SelectionChanged(PackageDataGrid, null);
                }
            }
        }


        private void ShowKeyboardShortcuts_Click(object sender, RoutedEventArgs e)
        {
            KeyboardShortcuts_Click(sender, e);
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        #endregion

        #region Window Control Handlers

        private void MinimizeWindow_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        private void MaximizeRestoreWindow_Click(object sender, RoutedEventArgs e)
        {
            if (this.WindowState == WindowState.Maximized)
            {
                this.WindowState = WindowState.Normal;
                MaximizeRestoreButton.Content = "□"; // Maximize symbol
            }
            else
            {
                this.WindowState = WindowState.Maximized;
                MaximizeRestoreButton.Content = "❒"; // Restore symbol
            }
        }

        private void CloseWindow_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Allow dragging the window from the title bar
            if (e.ClickCount == 2)
            {
                // Double-click to maximize/restore
                MaximizeRestoreWindow_Click(null, null);
            }
            else
            {
                // Single click drag to move window
                this.DragMove();
            }
        }

        #endregion

        #region Theme and Settings Handlers

        private void SetTheme_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem)
            {
                var themeName = menuItem.Tag?.ToString();
                if (!string.IsNullOrEmpty(themeName))
                {
                    SwitchTheme(themeName);
                }
            }
        }

        private void SetUiScale_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && TryParseUiScaleTag(menuItem.Tag, out var scale))
                UiScaleService.SetScale(scale);
        }

        private void UiScaleLarger_Click(object sender, RoutedEventArgs e)
        {
            UiScaleService.Step(1);
        }

        private void UiScaleSmaller_Click(object sender, RoutedEventArgs e)
        {
            UiScaleService.Step(-1);
        }

        private void StatusUiScaleText_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (StatusUiScaleText?.ContextMenu == null)
                return;

            StatusUiScaleText.ContextMenu.PlacementTarget = StatusUiScaleText;
            StatusUiScaleText.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
            StatusUiScaleText.ContextMenu.IsOpen = true;
            e.Handled = true;
        }

        private static bool TryParseUiScaleTag(object tag, out double scale)
        {
            scale = UiScaleLevels.Default;
            if (tag == null)
                return false;
            return double.TryParse(Convert.ToString(tag, CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out scale);
        }

        private void SetHideArchivedPackages_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is string tagValue)
            {
                bool hideArchived = bool.Parse(tagValue);
                
                // If disabling hide archived, clear any "Archived" status filter FIRST
                if (!hideArchived && StatusFilterList != null)
                {
                    ClearArchivedStatusFilter();
                }
                
                // Update settings (this will auto-save via PropertyChanged event)
                _settingsManager.Settings.HideArchivedPackages = hideArchived;
                
                // Update filter manager
                _filterManager.HideArchivedPackages = hideArchived;
                
                // Update menu item visual state
                UpdateHideArchivedMenuItems(hideArchived);
                
                // If disabling hide archived, perform a manual refresh to reload packages
                if (!hideArchived)
                {
                    RefreshPackages();
                }
                else
                {
                    // Just reapply filters when enabling
                    ApplyFilters();
                }
            }
        }

        private void UpdateHideArchivedMenuItems(bool hideArchived)
        {
            if (HideArchivedEnabledMenuItem != null && HideArchivedDisabledMenuItem != null)
            {
                if (hideArchived)
                {
                    HideArchivedEnabledMenuItem.FontWeight = FontWeights.Bold;
                    HideArchivedDisabledMenuItem.FontWeight = FontWeights.Normal;
                }
                else
                {
                    HideArchivedEnabledMenuItem.FontWeight = FontWeights.Normal;
                    HideArchivedDisabledMenuItem.FontWeight = FontWeights.Bold;
                }
            }
        }

        private void ClearArchivedStatusFilter()
        {
            if (StatusFilterList == null) return;
            
            // Suppress selection events to prevent triggering ApplyFilters during clearing
            _suppressSelectionEvents = true;
            try
            {
                // Convert to list to avoid modification during iteration
                var selectedItems = StatusFilterList.SelectedItems.Cast<object>().ToList();
                
                // Find and remove any "Archived" status filter selections
                foreach (var item in selectedItems)
                {
                    string itemText = "";
                    if (item is ListBoxItem listBoxItem)
                    {
                        itemText = listBoxItem.Content?.ToString() ?? "";
                    }
                    else if (item is string stringItem)
                    {
                        itemText = stringItem;
                    }
                    else
                    {
                        itemText = item?.ToString() ?? "";
                    }
                    
                    // Check if this is an "Archived" status filter
                    if (!string.IsNullOrEmpty(itemText))
                    {
                        var status = itemText.Split('(')[0].Trim();
                        if (status.Equals("Archived", StringComparison.OrdinalIgnoreCase))
                        {
                            StatusFilterList.SelectedItems.Remove(item);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Ignore errors
            }
            finally
            {
                _suppressSelectionEvents = false;
            }
        }

        private void ClearDuplicatesFilterAndSelection()
        {
            if (_filterManager?.FilterDuplicates != true)
                return;

            _suppressSelectionEvents = true;
            try
            {
                if (StatusFilterList != null)
                {
                    foreach (var item in StatusFilterList.SelectedItems.Cast<object>().ToList())
                    {
                        var itemText = item is ListBoxItem listBoxItem
                            ? listBoxItem.Content?.ToString() ?? string.Empty
                            : item?.ToString() ?? string.Empty;

                        if (string.IsNullOrEmpty(itemText))
                            continue;

                        var status = itemText.Split('(')[0].Trim();
                        if (status.Equals("Duplicate", StringComparison.OrdinalIgnoreCase) ||
                            status.Equals("Duplicates", StringComparison.OrdinalIgnoreCase))
                        {
                            StatusFilterList.SelectedItems.Remove(item);
                        }
                    }
                }

                _filterManager.FilterDuplicates = false;
                PackageDataGrid?.SelectedItems?.Clear();
            }
            catch (Exception)
            {
            }
            finally
            {
                _suppressSelectionEvents = false;
            }

            ApplyFilters();
            UpdatePackageButtonBar();
        }

        private async Task HandleDuplicatesFixedAsync()
        {
            SetStatus("Refreshing package list after fixing duplicates...");
            RefreshPackages();
            ClearDuplicatesFilterAndSelection();
            await RefreshCurrentlyDisplayedImagesAsync();
        }

        private void ConfigureFileSizeRanges_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Window
            {
                Title = UiText.Get("ConfigureFileSizeFilterRanges"),
                Width = 450,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = this.Background
            };

            var grid = new Grid { Margin = new Thickness(20) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Tiny range
            var tinyPanel = new StackPanel { Orientation = Orientation.Horizontal };
            tinyPanel.Children.Add(new TextBlock { Text = UiText.Get("Tiny0"), VerticalAlignment = VerticalAlignment.Center, Width = 80 });
            var tinyBox = new TextBox { Width = 80, Text = _filterManager.FileSizeTinyMax.ToString("F1") };
            tinyPanel.Children.Add(tinyBox);
            tinyPanel.Children.Add(new TextBlock { Text = " MB)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) });
            Grid.SetRow(tinyPanel, 0);
            grid.Children.Add(tinyPanel);

            // Small range
            var smallPanel = new StackPanel { Orientation = Orientation.Horizontal };
            smallPanel.Children.Add(new TextBlock { Text = UiText.Get("Small"), VerticalAlignment = VerticalAlignment.Center, Width = 80 });
            var smallMinLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            smallPanel.Children.Add(smallMinLabel);
            smallPanel.Children.Add(new TextBlock { Text = " - ", VerticalAlignment = VerticalAlignment.Center });
            var smallBox = new TextBox { Width = 80, Text = _filterManager.FileSizeSmallMax.ToString("F1") };
            smallPanel.Children.Add(smallBox);
            smallPanel.Children.Add(new TextBlock { Text = " MB)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) });
            Grid.SetRow(smallPanel, 2);
            grid.Children.Add(smallPanel);

            // Medium range
            var mediumPanel = new StackPanel { Orientation = Orientation.Horizontal };
            mediumPanel.Children.Add(new TextBlock { Text = UiText.Get("Medium"), VerticalAlignment = VerticalAlignment.Center, Width = 80 });
            var mediumMinLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            mediumPanel.Children.Add(mediumMinLabel);
            mediumPanel.Children.Add(new TextBlock { Text = " - ", VerticalAlignment = VerticalAlignment.Center });
            var mediumBox = new TextBox { Width = 80, Text = _filterManager.FileSizeMediumMax.ToString("F1") };
            mediumPanel.Children.Add(mediumBox);
            mediumPanel.Children.Add(new TextBlock { Text = " MB)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) });
            Grid.SetRow(mediumPanel, 4);
            grid.Children.Add(mediumPanel);

            // Large range
            var largePanel = new StackPanel { Orientation = Orientation.Horizontal };
            largePanel.Children.Add(new TextBlock { Text = UiText.Get("Large"), VerticalAlignment = VerticalAlignment.Center, Width = 80 });
            var largeMinLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            largePanel.Children.Add(largeMinLabel);
            largePanel.Children.Add(new TextBlock { Text = " MB+)", VerticalAlignment = VerticalAlignment.Center });
            Grid.SetRow(largePanel, 6);
            grid.Children.Add(largePanel);

            // Update labels when values change
            Action updateLabels = () =>
            {
                if (double.TryParse(tinyBox.Text, out double tiny))
                {
                    smallMinLabel.Text = tiny.ToString("F1");
                }
                if (double.TryParse(smallBox.Text, out double small))
                {
                    mediumMinLabel.Text = small.ToString("F1");
                }
                if (double.TryParse(mediumBox.Text, out double medium))
                {
                    largeMinLabel.Text = medium.ToString("F1");
                }
            };

            tinyBox.TextChanged += (s, args) => updateLabels();
            smallBox.TextChanged += (s, args) => updateLabels();
            mediumBox.TextChanged += (s, args) => updateLabels();
            updateLabels();

            // Buttons
            var buttonPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var okButton = new Button { Content = UiText.Get("OK"), Width = 80, Height = 30, Margin = new Thickness(0, 0, 10, 0), IsDefault = true };
            var cancelButton = new Button { Content = UiText.Get("Cancel"), Width = 80, Height = 30, IsCancel = true };
            
            okButton.Click += (s, args) =>
            {
                if (double.TryParse(tinyBox.Text, out double tiny) &&
                    double.TryParse(smallBox.Text, out double small) &&
                    double.TryParse(mediumBox.Text, out double medium) &&
                    tiny > 0 && small > tiny && medium > small)
                {
                    _settingsManager.Settings.FileSizeTinyMax = tiny;
                    _settingsManager.Settings.FileSizeSmallMax = small;
                    _settingsManager.Settings.FileSizeMediumMax = medium;
                    
                    // Update FilterManager
                    _filterManager.FileSizeTinyMax = tiny;
                    _filterManager.FileSizeSmallMax = small;
                    _filterManager.FileSizeMediumMax = medium;
                    
                    // Refresh filters
                    RefreshFilterLists();
                    ApplyFilters();
                    
                    dialog.DialogResult = true;
                    dialog.Close();
                    SetStatus($"File size ranges updated: Tiny<{tiny}MB, Small<{small}MB, Medium<{medium}MB");
                }
                else
                {
                    CustomMessageBox.Show(UiText.Get("PleaseEnterValidNumbersWhereEachRangeIs"), UiText.Get("InvalidInput"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            
            cancelButton.Click += (s, args) => dialog.Close();
            
            buttonPanel.Children.Add(okButton);
            buttonPanel.Children.Add(cancelButton);
            Grid.SetRow(buttonPanel, 8);
            grid.Children.Add(buttonPanel);

            dialog.Content = grid;
            dialog.ShowDialog();
        }

        private void KeyboardShortcuts_Click(object sender, RoutedEventArgs e)
        {
            CustomMessageBox.Show(
                _keyboardNavigationManager?.GetKeyboardShortcutsHelp()
                    ?? "F5 — Refresh\nCtrl+F — Search\nF1 — Shortcuts",
                UiText.Get("KeyboardShortcuts2"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private async void UpdatePackageDatabase_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Check if package downloader is initialized
                if (_packageDownloader == null)
                {
                    CustomMessageBox.Show("Package downloader is not initialized. Please select a VAM folder first.",
                        "Update Database", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Show progress message
                SetStatus(UiText.Get("UpdatingPackageDatabase"));
                
                // Get count before loading
                int countBefore = _packageDownloader.GetPackageCount();
                
                // Load package list (this will trigger network permission check if needed)
                bool success = await LoadPackageDownloadListAsync();
                
                if (!success)
                {
                    // Database load failed
                    SetStatus(UiText.Get("DatabaseUpdateFailed"));
                    CustomMessageBox.Show("Failed to load package database.\n\nPlease check:\n• Network connection\n• Firewall settings",
                        "Update Failed", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                // Get count after loading
                int countAfter = _packageDownloader.GetPackageCount();
                bool fromGitHub = _packageDownloader.WasLastLoadFromGitHub();
                
                // Only show success if packages were actually loaded
                if (countAfter > 0)
                {
                    string source = fromGitHub ? "GitHub" : "local cache";
                    
                    SetStatus($"Database updated: {countAfter:N0} packages from {source}");
                    
                    // Database status is now shown in PackageSearchWindow, no need to update button
                }
                else
                {
                    SetStatus(UiText.Get("DatabaseUpdateFailedNoPackagesLoaded"));
                    CustomMessageBox.Show("No packages were loaded. The database may be empty or corrupted.",
                        "Update Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Failed to update package database:\n\n{ex.Message}",
                    "Update Error", MessageBoxButton.OK, MessageBoxImage.Error);
                SetStatus(UiText.Get("DatabaseUpdateFailed"));
            }
        }

        private void ToggleCheckForUpdates_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem)
            {
                _settingsManager.Settings.CheckForAppUpdates = menuItem.IsChecked;
            }
        }

        private void ToggleBrowserAssistIntegration_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menuItem)
                return;

            bool enabled = menuItem.IsChecked;

            // Disabling never needs confirmation
            if (!enabled)
            {
                _settingsManager.Settings.BrowserAssistIntegration = false;
                if (_packageFileManager != null)
                    _packageFileManager.BrowserAssistIntegration = false;
                RefreshPackages();
                return;
            }

            // Check if VAR management is enabled first
            if (!Services.BrowserAssistService.IsVarManagementEnabled(_settingsManager.Settings.SelectedFolder))
            {
                CustomMessageBox.Show(
                    "VAR Management is not enabled in BrowserAssist.\n\nThis integration is only useful if BrowserAssist is actively configured to manage your offloaded VARs.",
                    "Integration Unavailable", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Information);
                
                menuItem.IsChecked = false;
                return;
            }

            // First-time enable: show the setup dialog
            if (!(_settingsManager.Settings.HasSeenBrowserAssistIntro))
            {
                var dialog = new BrowserAssistSetupDialog { Owner = this };
                dialog.ShowDialog();

                if (!dialog.Confirmed)
                {
                    menuItem.IsChecked = false;
                    return;
                }

                _settingsManager.Settings.HasSeenBrowserAssistIntro = true;
            }

            _settingsManager.Settings.BrowserAssistIntegration = true;
            if (_packageFileManager != null)
                _packageFileManager.BrowserAssistIntegration = true;
            RefreshPackages();
        }

        private void About_Click(object sender, RoutedEventArgs e)
        {
            var aboutWindow = new AboutWindow
            {
                Owner = this
            };

            aboutWindow.ShowDialog();
        }

        private void FilterList_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBox listBox && e.OriginalSource is FrameworkElement element)
            {
                // Find the clicked item
                var clickedItem = FindParent<ListBoxItem>(element);
                if (clickedItem != null)
                {
                    // Handle toggle behavior for filter lists
                    HandleFilterToggle(listBox, clickedItem);
                    e.Handled = true; // Prevent default selection behavior
                }
            }
        }

        private void HandleFilterToggle(ListBox listBox, ListBoxItem clickedItem)
        {
            try
            {
                // Suppress selection events during manual toggle
                _suppressSelectionEvents = true;

                // Get the content string to work with
                var contentString = clickedItem.Content?.ToString();
                if (string.IsNullOrEmpty(contentString))
                {
                    return;
                }

                // Check if this content string is currently selected
                // Since items are stored as strings in the ListBox, we need to check against strings
                bool isCurrentlySelected = false;
                foreach (var selectedItem in listBox.SelectedItems)
                {
                    if (selectedItem is string str && str == contentString)
                    {
                        isCurrentlySelected = true;
                        break;
                    }
                }

                if (isCurrentlySelected)
                {
                    // Deselect the item (toggle off)
                    // Find and remove the matching string from SelectedItems
                    object itemToRemove = null;
                    foreach (var selectedItem in listBox.SelectedItems)
                    {
                        if (selectedItem is string str && str == contentString)
                        {
                            itemToRemove = selectedItem;
                            break;
                        }
                    }
                    
                    if (itemToRemove != null)
                    {
                        listBox.SelectedItems.Remove(itemToRemove);
                    }
                }
                else
                {
                    // Select the item (toggle on)
                    // Find the matching string in Items and add it to SelectedItems
                    object itemToAdd = null;
                    foreach (var item in listBox.Items)
                    {
                        if (item is string str && str == contentString)
                        {
                            itemToAdd = item;
                            break;
                        }
                    }
                    
                    if (itemToAdd != null)
                    {
                        if (listBox.SelectionMode == SelectionMode.Multiple || listBox.SelectionMode == SelectionMode.Extended)
                        {
                            listBox.SelectedItems.Add(itemToAdd);
                        }
                        else
                        {
                            listBox.SelectedItem = itemToAdd;
                        }
                    }
                }
            }
            finally
            {
                _suppressSelectionEvents = false;
            }

            // Apply filters after toggle
            ApplyFilters();
            
            // Update clear button visibility
            UpdateClearButtonVisibility();
        }

        private void FilterTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                // No-op: watermark UI is handled in XAML, not by mutating TextBox.Text.
            }
        }

        private void FilterTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                if (string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Restore full filter lists when filter is cleared
                    if (textBox.Name == "ContentTypesFilterBox")
                    {
                        FilterContentTypesList("");
                        UpdateContentTypesClearButton();
                    }
                    else if (textBox.Name == "CreatorsFilterBox")
                    {
                        FilterCreatorsList("");
                        UpdateCreatorsClearButton();
                    }
                    else if (textBox.Name == "LicenseTypeFilterBox")
                    {
                        FilterLicenseTypesList("");
                        UpdateLicenseTypeClearButton();
                    }
                    else if (textBox.Name == "SubfoldersFilterBox")
                    {
                        FilterSubfoldersList("");
                        UpdateSubfoldersClearButton();
                    }
                    else if (textBox.Name == "VpbTagFilterBox")
                    {
                        FilterVpbTagsList("");
                        UpdateVpbTagsClearButton();
                    }
                    else if (textBox.Name == "VpbLookFilterBox")
                    {
                        FilterVpbLookList("");
                        UpdateVpbLookClearButton();
                    }
                    else if (textBox.Name == "VpbHubCategoryFilterBox")
                    {
                        FilterVpbHubCategoryList("");
                        UpdateVpbHubCategoryClearButton();
                    }
                    else if (textBox.Name == "VpbHubTagFilterBox")
                    {
                        FilterVpbHubTagList("");
                        UpdateVpbHubTagClearButton();
                    }
                    else if (textBox.Name == "SceneSearchBox")
                    {
                        UpdateSceneSearchClearButton();
                    }
                }
            }
        }

        private void ContentTypesFilterBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && this.IsLoaded)
            {
                if (!string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Filter the content types list
                    FilterContentTypesList(textBox.Text);
                }
                else if (string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Show all content types when no filter
                    FilterContentTypesList("");
                }
                // Update clear button visibility
                UpdateContentTypesClearButton();
            }
        }

        private void CreatorsFilterBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && this.IsLoaded)
            {
                if (!string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Apply creators filter
                    FilterCreators(textBox.Text);
                }
                else if (string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Show all creators when no filter
                    FilterCreatorsList("");
                }
                // Update clear button visibility
                UpdateCreatorsClearButton();
            }
        }

        private void LicenseTypeFilterBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && this.IsLoaded)
            {
                if (!string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Filter the license types list
                    FilterLicenseTypesList(textBox.Text);
                }
                else if (string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Show all license types when no filter
                    FilterLicenseTypesList("");
                }
                // Update clear button visibility
                UpdateLicenseTypeClearButton();
            }
        }

        private void SubfoldersFilterBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox && this.IsLoaded)
            {
                if (!string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Filter the subfolders list
                    FilterSubfoldersList(textBox.Text);
                }
                else if (string.IsNullOrWhiteSpace(textBox.Text))
                {
                    // Show all subfolders when no filter
                    FilterSubfoldersList("");
                }
                // Update clear button visibility
                UpdateSubfoldersClearButton();
                UpdateClearAllFiltersButtonVisibility();
            }
        }

        private async void ClearFilterButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button)
            {
                TextBox targetTextBox = null;
                
                // Find the associated TextBox based on button name
                if (button.Name == "ContentTypesClearButton")
                {
                    targetTextBox = ContentTypesFilterBox;
                    ContentTypesList.SelectedItems.Clear();
                    // Ensure clear button visibility is updated immediately
                    UpdateContentTypesClearButton();
                }
                else if (button.Name == "CreatorsClearButton")
                {
                    targetTextBox = CreatorsFilterBox;
                    CreatorsList.SelectedItems.Clear();
                    // Ensure clear button visibility is updated immediately
                    UpdateCreatorsClearButton();
                }
                else if (button.Name == "LicenseTypeClearButton")
                {
                    targetTextBox = LicenseTypeFilterBox;
                    LicenseTypeList.SelectedItems.Clear();
                    // Ensure clear button visibility is updated immediately
                    UpdateLicenseTypeClearButton();
                }
                else if (button.Name == "SubfoldersClearButton")
                {
                    targetTextBox = SubfoldersFilterBox;
                    SubfoldersFilterList.SelectedItems.Clear();
                    // Ensure clear button visibility is updated immediately
                    UpdateSubfoldersClearButton();
                }
                else if (button.Name == "VpbTagsClearButton")
                {
                    targetTextBox = VpbTagFilterBox;
                    VpbTagFilterList.SelectedItems.Clear();
                    UpdateVpbTagsClearButton();
                }
                else if (button.Name == "VpbLookClearButton")
                {
                    targetTextBox = VpbLookFilterBox;
                    VpbLookFilterList.SelectedItems.Clear();
                    UpdateVpbLookClearButton();
                }
                else if (button.Name == "VpbHubCategoryClearButton")
                {
                    targetTextBox = VpbHubCategoryFilterBox;
                    VpbHubCategoryFilterList.SelectedItems.Clear();
                    UpdateVpbHubCategoryClearButton();
                }
                else if (button.Name == "VpbHubTagClearButton")
                {
                    targetTextBox = VpbHubTagFilterBox;
                    VpbHubTagFilterList.SelectedItems.Clear();
                    UpdateVpbHubTagClearButton();
                }
                else if (button.Name == "PackageSearchClearButton")
                {
                    targetTextBox = PackageSearchBox;
                    // Context-aware: clear text OR clear main table selection
                    bool hasText = !string.IsNullOrWhiteSpace(PackageSearchBox.Text);
                    
                    if (hasText)
                    {
                        PackageSearchBox.Text = "";
                        FilterPackages("");
                    }
                    else if (PackageDataGrid.SelectedItems.Count > 0)
                    {
                        // Temporarily disable selection changed events to prevent dependency refresh
                        PackageDataGrid.SelectionChanged -= PackageDataGrid_SelectionChanged;
                        try
                        {
                            PackageDataGrid.SelectedItems.Clear();
                            
                            // Explicitly refresh displays after clearing selection
                            await Dispatcher.InvokeAsync(async () =>
                            {
                                await RefreshSelectionDisplaysImmediate();
                            });
                            
                            // Update visibility after selection change is processed
                            var _ = Dispatcher.BeginInvoke(new Action(() => 
                            {
                                UpdatePackageSearchClearButton();
                                // UpdatePackageButtonBar will handle showing placeholder
                                UpdatePackageButtonBar();
                            }));
                        }
                        finally
                        {
                            // Re-enable selection changed events
                            PackageDataGrid.SelectionChanged += PackageDataGrid_SelectionChanged;
                        }
                        return; // Exit early to avoid calling ApplyFilters() below
                    }
                    return; // Exit early if nothing to do
                }
                else if (button.Name == "DepsSearchClearButton")
                {
                    targetTextBox = DepsSearchBox;
                    // Context-aware: clear text OR clear dependencies table selection
                    bool hasText = !string.IsNullOrWhiteSpace(DepsSearchBox.Text);
                    
                    if (hasText)
                    {
                        DepsSearchBox.Text = "";
                        FilterDependencies("");
                    }
                    else if (DependenciesDataGrid.SelectedItems.Count > 0)
                    {
                        // Clear selection if no text but items are selected
                        DependenciesDataGrid.SelectedItems.Clear();
                        // Update visibility after selection change is processed
                        var _ = Dispatcher.BeginInvoke(new Action(() => UpdateDepsSearchClearButton()));
                        return; // Exit early
                    }
                }
                
                if (targetTextBox != null && button.Name != "PackageSearchClearButton" && button.Name != "DepsSearchClearButton")
                {
                    // Clear the text
                    targetTextBox.Text = "";
                    
                    // Update clear button visibility and apply filters after clearing
                    UpdateClearButtonVisibility();
                    ApplyFilters();
                    UpdateClearAllFiltersButtonVisibility();
                }
            }
        }

        private void ClearAllFilters_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                switch (_currentContentMode)
                {
                    case "Scenes":
                        ClearAllSceneFilters();
                        break;
                    case "Custom":
                        ClearAllCustomFilters();
                        break;
                    default:
                        ClearAllPackageFilters();
                        break;
                }

                UpdateClearButtonVisibility();
                UpdateClearAllFiltersButtonVisibility();
            }
            catch (Exception)
            {
            }
        }

        private void ClearAllPackageFilters()
        {
            if (!IsLoaded)
                return;

            try
            {
                _suppressSelectionEvents = true;

                _filterManager?.ClearAllFilters();

                StatusFilterList?.SelectedItems?.Clear();
                CreatorsList?.SelectedItems?.Clear();
                ContentTypesList?.SelectedItems?.Clear();
                LicenseTypeList?.SelectedItems?.Clear();
                FileSizeFilterList?.SelectedItems?.Clear();
                SubfoldersFilterList?.SelectedItems?.Clear();
                DestinationsFilterList?.SelectedItems?.Clear();
                VpbRatingFilterList?.SelectedItems?.Clear();
                VpbTagFilterList?.SelectedItems?.Clear();
                VpbLookFilterList?.SelectedItems?.Clear();
                VpbHubCategoryFilterList?.SelectedItems?.Clear();
                VpbHubTagFilterList?.SelectedItems?.Clear();

                if (DamagedFilterList != null)
                {
                    DamagedFilterList.SelectedItem = null;
                }

                if (DateFilterList != null)
                {
                    DateFilterList.SelectedIndex = 0;
                }
                if (CustomDateRangePanel != null)
                {
                    CustomDateRangePanel.Visibility = Visibility.Collapsed;
                }
                if (StartDatePicker != null)
                {
                    StartDatePicker.SelectedDate = null;
                }
                if (EndDatePicker != null)
                {
                    EndDatePicker.SelectedDate = null;
                }

                // Restore search / filter text boxes to placeholder state
                FilterTextBox_LostFocus(PackageSearchBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(CreatorsFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(ContentTypesFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(LicenseTypeFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(SubfoldersFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(VpbTagFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(VpbLookFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(VpbHubCategoryFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(VpbHubTagFilterBox, new RoutedEventArgs());

                // Reload packages using the cleared filter manager
                ApplyFilters();
            }
            catch (Exception)
            {
            }
            finally
            {
                _suppressSelectionEvents = false;
            }
        }

        private void ClearAllSceneFilters()
        {
            if (!IsLoaded)
                return;

            try
            {
                _suppressSelectionEvents = true;

                SceneTypeFilterList?.SelectedItems?.Clear();
                SceneCreatorFilterList?.SelectedItems?.Clear();
                SceneStatusFilterList?.SelectedItems?.Clear();
                SceneSourceFilterList?.SelectedItems?.Clear();
                SceneDateFilterList?.SelectedItems?.Clear();
                SceneFileSizeFilterList?.SelectedItems?.Clear();

                FilterTextBox_LostFocus(SceneSearchBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(SceneTypeFilterBox, new RoutedEventArgs());
                FilterTextBox_LostFocus(SceneCreatorFilterBox, new RoutedEventArgs());

                ApplySceneFilters();
            }
            catch (Exception)
            {
            }
            finally
            {
                _suppressSelectionEvents = false;
            }
        }

        private void ClearAllCustomFilters()
        {
            if (!IsLoaded)
                return;

            try
            {
                _suppressSelectionEvents = true;

                _customAtomSearchText = "";

                PresetCategoryFilterList?.SelectedItems?.Clear();
                PresetSubfolderFilterList?.SelectedItems?.Clear();
                PresetDateFilterList?.SelectedItems?.Clear();
                PresetFileSizeFilterList?.SelectedItems?.Clear();
                PresetStatusFilterList?.SelectedItems?.Clear();

                if (CustomAtomSearchBox != null)
                    CustomAtomSearchBox.Text = "";
                if (PresetCategoryFilterBox != null)
                    PresetCategoryFilterBox.Text = "";
                if (PresetSubfolderFilterBox != null)
                    PresetSubfolderFilterBox.Text = "";

                VpbRatingFilterList?.SelectedItems?.Clear();
                VpbTagFilterList?.SelectedItems?.Clear();
                if (VpbTagFilterBox != null)
                    VpbTagFilterBox.Text = "";

                ApplyPresetFilters();
            }
            catch (Exception)
            {
            }
            finally
            {
                _suppressSelectionEvents = false;
            }
        }

        #endregion
        #region Clear Button Handlers

        private void ClearPackageSearch_Click(object sender, RoutedEventArgs e)
        {
            ClearSearchBox(PackageSearchBox, "", FilterPackages);
        }

        private void ClearDepsSearch_Click(object sender, RoutedEventArgs e)
        {
            ClearSearchBox(DepsSearchBox, "", FilterDependencies);
        }

        private void DependenciesTab_Click(object sender, RoutedEventArgs e)
        {
            SwitchToDependenciesTab();
        }

        private void DependentsTab_Click(object sender, RoutedEventArgs e)
        {
            SwitchToDependentsTab();
        }

        private void DependenciesTabs_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Only allow tab switching in packages mode - not in scenes or presets mode
            if (_currentContentMode != "Packages")
            {
                e.Handled = false;
                return;
            }

            if (e.Delta > 0)
            {
                SwitchToDependenciesTab();
            }
            else if (e.Delta < 0)
            {
                SwitchToDependentsTab();
            }
            e.Handled = true;
        }

        private void PackageInfoTabs_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Only handle scroll wheel if directly over the WrapPanel (tab headers area)
            if (sender is WrapPanel && PackageInfoTabControl?.Items.Count > 1)
            {
                // Check if the original source is actually a tab header element, not content
                var originalSource = e.OriginalSource as DependencyObject;
                bool isOverTabHeader = false;
                
                // Walk up the visual tree to see if we hit a TabItem before hitting content
                while (originalSource != null)
                {
                    // If we find content controls first, we're not over a tab header
                    if (originalSource is DataGrid || originalSource is ListBox || originalSource is ScrollViewer || 
                        originalSource is TextBox || originalSource is Button || originalSource is Border)
                    {
                        // Check if this is the content presenter (tab content area)
                        if (originalSource is ContentPresenter cp && cp.Name == "PART_SelectedContentHost")
                        {
                            return; // Definitely over content area
                        }
                        // Check if this is a border that's part of content
                        if (originalSource is Border border && border.Parent is ContentPresenter)
                        {
                            return; // Over content area
                        }
                    }
                    
                    // If we find a TabItem, we're over a tab header
                    if (originalSource is TabItem)
                    {
                        isOverTabHeader = true;
                        break;
                    }
                    
                    // If we reach the WrapPanel, we're in the header area
                    if (originalSource == sender)
                    {
                        isOverTabHeader = true;
                        break;
                    }
                    
                    originalSource = VisualTreeHelper.GetParent(originalSource);
                }

                // Only proceed if we're actually over a tab header
                if (isOverTabHeader)
                {
                    int currentIndex = PackageInfoTabControl.SelectedIndex;
                    int newIndex = currentIndex;

                    if (e.Delta > 0)
                    {
                        newIndex = (currentIndex - 1 + PackageInfoTabControl.Items.Count) % PackageInfoTabControl.Items.Count;
                    }
                    else if (e.Delta < 0)
                    {
                        newIndex = (currentIndex + 1) % PackageInfoTabControl.Items.Count;
                    }

                    if (newIndex != currentIndex)
                    {
                        PackageInfoTabControl.SelectedIndex = newIndex;
                        e.Handled = true;
                    }
                }
            }
        }

        private void SwitchToDependenciesTab()
        {
            if (_showingDependents)
            {
                _showingDependents = false;
                UpdateTabVisuals();
                RefreshDependenciesDisplay();
            }
        }

        private void SwitchToDependentsTab()
        {
            if (!_showingDependents)
            {
                _showingDependents = true;
                UpdateTabVisuals();
                RefreshDependenciesDisplay();
            }
        }

        private void UpdateTabVisuals()
        {
            if (_showingDependents)
            {
                DependenciesTab.Tag = null;
                DependentsTab.Tag = "Active";
            }
            else
            {
                DependenciesTab.Tag = "Active";
                DependentsTab.Tag = null;
            }
        }


        private void ClearCreatorsSearch_Click(object sender, RoutedEventArgs e)
        {
            // CreatorsSearchBox doesn't exist yet - just filter
            FilterCreators("");
            UpdateClearButtonVisibility();
        }

        /// <summary>
        /// Helper to clear search box and reset filter
        /// </summary>
        private void ClearSearchBox(TextBox searchBox, string placeholder, Action<string> filterAction)
        {
            searchBox.Text = "";
            filterAction("");
            UpdateClearButtonVisibility();
        }

        #endregion

        #region Window Event Handlers

        private void ToggleLinkedFilters_Click(object sender, RoutedEventArgs e)
        {
            var settings = _settingsManager?.Settings;
            if (settings != null)
            {
                // Toggle the setting
                settings.CascadeFiltering = !settings.CascadeFiltering;
                _cascadeFiltering = settings.CascadeFiltering;
                
                // Update button appearance
                UpdateLinkedFiltersButtonState();
                
                // Refresh filter lists to apply change
                RefreshFilterLists();
                
                SetStatus(settings.CascadeFiltering ? UiText.Get("LinkedFiltersEnabled") : UiText.Get("LinkedFiltersDisabled"));
            }
        }

        private void UpdateLinkedFiltersButtonState()
        {
            var settings = _settingsManager?.Settings;
            if (settings != null && LinkedFiltersButton != null)
            {
                // Update button appearance based on state
                // CascadeFiltering = true means filters are linked (multiple selections, all visible)
                // CascadeFiltering = false means filters are isolated (single selection, hide incompatible)
                if (settings.CascadeFiltering)
                {
                    // On state - linked/connected
                    if (LinkedStatusText != null)
                        LinkedStatusText.Text = UiText.Get("On");
                    LinkedFiltersButton.FontWeight = FontWeights.Bold;
                    LinkedFiltersButton.BorderThickness = new Thickness(2);
                    LinkedFiltersButton.Background = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromArgb(0x40, 0x00, 0xFF, 0x00)); // Subtle green tint
                }
                else
                {
                    // Off state - isolated/disconnected
                    if (LinkedStatusText != null)
                        LinkedStatusText.Text = UiText.Get("Off");
                    LinkedFiltersButton.FontWeight = FontWeights.Normal;
                    LinkedFiltersButton.BorderThickness = new Thickness(1);
                    LinkedFiltersButton.Background = (System.Windows.Media.Brush)FindResource(SystemColors.ControlBrushKey);
                }
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            var settings = _settingsManager.Settings;

            if (CustomAtomItems.Count == 0)
            {
                _ = LoadCustomAtomItemsAsync();
            }
            
            // Disable Hub buttons while loading packages
            _isLoadingPackages = true;
            DisableHubButtons();
            
            // Load caches asynchronously, then refresh packages after cache is ready
            // This prevents rebuilding the cache on every startup
            _ = LoadCachesAndRefreshAsync(settings);
            
            // Bind ScenesDataGrid ItemsSource to ScenesView for filtering support
            ScenesDataGrid.ItemsSource = ScenesView;
            
            // Bind CustomAtomDataGrid ItemsSource to CustomAtomItemsView for filtering support
            if (CustomAtomDataGrid != null)
                CustomAtomDataGrid.ItemsSource = CustomAtomItemsView;
            
            // Initialize ImageListView control with service configuration
            InitializeImageListView();
            
            // Initialize button states
            UpdateLinkedFiltersButtonState();

            // Check for app updates
            _ = CheckForAppUpdatesAsync();

            _ = MigrateLegacyDiscardsAsync(settings);

            ApplyMaximizedChromeInset();
        }

        /// <summary>One-time: move .var files from DiscardedPackages into DeletedPackages. Scenes/presets stay — legacy folder mixed .json/.vap so extension cannot tell them apart.</summary>
        private async Task MigrateLegacyDiscardsAsync(AppSettings settings)
        {
            if (settings == null || settings.LegacyDiscardsMigrated)
                return;

            var gameRoot = settings.SelectedFolder;
            if (string.IsNullOrEmpty(gameRoot) || !Directory.Exists(gameRoot))
                return;

            try
            {
                var result = await Task.Run(() => DiscardPaths.MigrateLegacyVarDiscards(gameRoot));

                // Only mark done when nothing was left locked, so a retry gets the stragglers
                if (result.Failed == 0)
                {
                    settings.LegacyDiscardsMigrated = true;
                    await _settingsManager.SaveSettingsAsync();
                }

                if (result.MovedAnything)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"Moved {result.Moved} discarded package(s) into {DiscardPaths.DeletedPackages}.");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Legacy discard migration failed: {ex}");
            }
        }
        
        private async Task LoadCachesAndRefreshAsync(AppSettings settings)
        {
            try
            {
                // Load binary cache first (critical for performance)
                await _packageManager.LoadBinaryCacheAsync();
                
                // Load image caches in parallel
                await _imageManager.LoadImageCacheAsync();
                await Task.Run(() => _hubService?.LoadImageCache());
                
                // Now refresh packages with cache ready
                if (!string.IsNullOrEmpty(settings.SelectedFolder) && 
                    System.IO.Directory.Exists(settings.SelectedFolder))
                {
                    RefreshPackages();
                    
                    // Update playlist tags cache after packages are loaded to ensure indicators show
                    UpdatePlaylistTagsCache();
                    
                    // Refresh the DataGrid to show updated playlist tags
                    PackageDataGrid?.Items?.Refresh();
                }
                
                // Apply window settings after packages are loaded
                ApplyWindowSettings(settings);
            }
            catch (Exception)
            {
            }
        }
        
        private void ApplyWindowSettings(AppSettings settings)
        {
            // Apply window settings
            if (settings.WindowWidth > 0 && settings.WindowHeight > 0)
            {
                this.Width = settings.WindowWidth;
                this.Height = settings.WindowHeight;
            }
            
            if (settings.WindowLeft >= 0 && settings.WindowTop >= 0)
            {
                this.Left = settings.WindowLeft;
                this.Top = settings.WindowTop;
            }
            
            if (settings.WindowMaximized)
            {
                this.WindowState = WindowState.Maximized;
            }

            ApplyMaximizedChromeInset();
            
            // Restore splitter positions
            if (settings.LeftPanelWidth > 0)
                LeftPanelColumn.Width = new GridLength(settings.LeftPanelWidth, GridUnitType.Star);
            if (settings.CenterPanelWidth > 0)
                CenterPanelColumn.Width = new GridLength(settings.CenterPanelWidth, GridUnitType.Star);
            if (settings.RightPanelWidth > 0)
                RightPanelColumn.Width = new GridLength(settings.RightPanelWidth, GridUnitType.Star);
            if (settings.ImagesPanelWidth > 0)
                ImagesPanelColumn.Width = new GridLength(settings.ImagesPanelWidth, GridUnitType.Star);
            
            // Restore deps/info splitter height
            if (settings.DepsInfoSplitterHeight > 0 && settings.DepsInfoSplitterHeight < 1)
            {
                DepsListRow.Height = new GridLength(settings.DepsInfoSplitterHeight, GridUnitType.Star);
                InfoRow.Height = new GridLength(Math.Max(0.1, 1 - settings.DepsInfoSplitterHeight), GridUnitType.Star);
            }
            else
            {
                DepsListRow.Height = new GridLength(0.5, GridUnitType.Star);
                InfoRow.Height = new GridLength(0.5, GridUnitType.Star);
            }
            
            // Apply other UI settings
            ApplySettingsToUI();

            // Apply pane visibility last so widths/splitters are consistent
            ApplyPaneVisibility(settings);
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            CloseHubBrowserForExit();

            // Save current window state
            var settings = _settingsManager.Settings;
            
            if (this.WindowState == WindowState.Normal)
            {
                settings.WindowWidth = this.Width;
                settings.WindowHeight = this.Height;
                settings.WindowLeft = this.Left;
                settings.WindowTop = this.Top;
            }
            
            settings.WindowMaximized = this.WindowState == WindowState.Maximized;
            
            // Save splitter positions
            SaveSplitterPositions();
            
            // Force immediate save
            _settingsManager.SaveSettingsImmediate();
            
            // Dispose of managers
            _settingsManager?.Dispose();
        }

        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (this.IsLoaded && this.WindowState == WindowState.Normal)
            {
                _settingsManager.Settings.WindowWidth = this.Width;
                _settingsManager.Settings.WindowHeight = this.Height;
            }
        }

        private void OnWindowLocationChanged(object sender, EventArgs e)
        {
            if (this.IsLoaded && this.WindowState == WindowState.Normal)
            {
                _settingsManager.Settings.WindowLeft = this.Left;
                _settingsManager.Settings.WindowTop = this.Top;
            }
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            // Update maximize/restore button icon based on window state
            if (MaximizeRestoreButton != null)
            {
                if (this.WindowState == WindowState.Maximized)
                {
                    MaximizeRestoreButton.Content = "❒"; // Restore symbol
                }
                else
                {
                    MaximizeRestoreButton.Content = "□"; // Maximize symbol
                }
            }

            ApplyMaximizedChromeInset();
        }

        /// <summary>WindowChrome maximize overshoots the monitor by the resize frame. Inset content so title bar and status bar stay on-screen.</summary>
        private void ApplyMaximizedChromeInset()
        {
            if (PresentationSource.FromVisual(this) == null)
                return;

            var chrome = WindowChrome.GetWindowChrome(this);

            if (WindowState == WindowState.Maximized)
            {
                double inset = GetMaximizedInsetDip();
                SetResourceReference(BorderBrushProperty, SystemColors.WindowBrushKey);
                BorderThickness = new Thickness(inset);
                if (chrome != null)
                    chrome.CornerRadius = new CornerRadius(0);
            }
            else
            {
                ClearValue(BorderThicknessProperty);
                ClearValue(BorderBrushProperty);
                if (chrome != null)
                    chrome.CornerRadius = new CornerRadius(8);
            }
        }

        private double GetMaximizedInsetDip()
        {
            var dpiInfo = VisualTreeHelper.GetDpi(this);
            uint dpi = (uint)Math.Round(dpiInfo.PixelsPerInchX);
            if (dpi == 0)
                dpi = 96;

            int px = GetSystemMetricsForDpi(SM_CXFRAME, dpi) + GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi);
            if (px <= 0)
                px = (int)Math.Round(8 * (dpiInfo.DpiScaleX > 0 ? dpiInfo.DpiScaleX : 1.0));

            return px * 96.0 / dpi;
        }

        private void SaveSplitterPositions()
        {
            var settings = _settingsManager.Settings;
            
            // Save column widths
            if (LeftPanelColumn.Width.IsStar)
                settings.LeftPanelWidth = LeftPanelColumn.Width.Value;
            if (CenterPanelColumn.Width.IsStar)
                settings.CenterPanelWidth = CenterPanelColumn.Width.Value;
            if (RightPanelColumn.Width.IsStar)
                settings.RightPanelWidth = RightPanelColumn.Width.Value;
            if (ImagesPanelColumn.Width.IsStar)
                settings.ImagesPanelWidth = ImagesPanelColumn.Width.Value;
            
            // Save deps/info splitter height
            if (DepsListRow.Height.IsStar)
                settings.DepsInfoSplitterHeight = DepsListRow.Height.Value;
        }

        #endregion
        #region Keyboard Navigation Handlers

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
            {
                KeyboardShortcuts_Click(sender, e);
                e.Handled = true;
                return;
            }

            // Handle Space key for dependencies when using sort button scroll
            if (e.Key == Key.Space && _dependenciesDataGridHasFocus && DependenciesDataGrid?.SelectedItems.Count > 0)
            {
                // Prevent key repeat - only trigger on first press
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                // Check if Ctrl is pressed for multiple selection, or single item without Ctrl
                bool isCtrlPressed = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool isSingleSelection = DependenciesDataGrid.SelectedItems.Count == 1;

                // Only allow: single item with Space, or multiple items with Ctrl+Space
                if (isSingleSelection || isCtrlPressed)
                {
                    var selectedDependencies = DependenciesDataGrid.SelectedItems.Cast<DependencyItem>().ToList();

                    // Check if all selected items have the same status
                    var statuses = selectedDependencies.Select(d => d.Status).Distinct().ToList();

                    if (statuses.Count == 1)
                    {
                        // All items have same status - proceed with operation
                        var status = statuses[0];

                        if (status == "Available" || status == "Outdated" || status == "Archived")
                        {
                            // Trigger load
                            LoadDependencies_Click(sender, e);
                            e.Handled = true;
                        }
                        else if (status == "Loaded")
                        {
                            // Trigger unload
                            UnloadDependencies_Click(sender, e);
                            e.Handled = true;
                        }
                    }
                }
            }
        }

        private async void PackageDataGrid_KeyDown(object sender, KeyEventArgs e)
        {
            // Handle C to filter by creator (single selection only)
            if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.None)
            {
                // Prevent key repeat - only trigger on first press
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                // Only allow when exactly one package is selected
                if (PackageDataGrid?.SelectedItems?.Count == 1)
                {
                    FilterByCreatorFromSelectedPackage();
                    e.Handled = true;
                }

                return;
            }

            // Handle Shift+Space to load with dependencies
            if (e.Key == Key.Space && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && PackageDataGrid.SelectedItems.Count > 0)
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                var selectedPackages = PackageDataGrid.SelectedItems.Cast<PackageItem>()
                    .Where(p => p.Status == "Available")
                    .ToList();

                if (selectedPackages.Count > 0 && LoadPackagesWithDepsButton.IsEnabled)
                {
                    LoadPackagesWithDepsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    e.Handled = true;
                    // Restore focus to DataGrid cell after operation
                    _ = Dispatcher.BeginInvoke(new Action(() => 
                    {
                        PackageDataGrid.Focus();
                        if (PackageDataGrid.SelectedItem != null)
                        {
                            PackageDataGrid.CurrentCell = new DataGridCellInfo(PackageDataGrid.SelectedItem, PackageDataGrid.Columns[0]);
                        }
                    }), System.Windows.Threading.DispatcherPriority.Background);
                }
                return;
            }

            // Handle spacebar (Space) or Ctrl+Space to toggle load/unload
            if (e.Key == Key.Space && PackageDataGrid.SelectedItems.Count > 0)
            {
                // Prevent key repeat - only trigger on first press
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }
                
                // Check if Ctrl is pressed for multiple selection, or single item without Ctrl
                bool isCtrlPressed = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool isSingleSelection = PackageDataGrid.SelectedItems.Count == 1;
                
                // Only allow: single item with Space, or multiple items with Ctrl+Space
                if (isSingleSelection || isCtrlPressed)
                {
                    var selectedPackages = PackageDataGrid.SelectedItems.Cast<PackageItem>().ToList();
                    
                    // For EXTERNAL packages, treat them as "Available" for load purposes
                    var normalizedStatuses = selectedPackages.Select(p => 
                        p.IsExternal ? "Available" : p.Status
                    ).Distinct().ToList();
                    
                    if (normalizedStatuses.Count == 1)
                    {
                        // All items have same normalized status - proceed with operation
                        var status = normalizedStatuses[0];
                        
                        if (status == "Available")
                        {
                            if (!LoadPackagesButton.IsEnabled)
                            {
                                e.Handled = true;
                                return;
                            }
                            LoadPackagesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            e.Handled = true;
                            // Restore focus to selected row in DataGrid after operation
                            _ = Dispatcher.BeginInvoke(new Action(() => 
                            {
                                PackageDataGrid.Focus();
                                if (PackageDataGrid.SelectedItem != null)
                                {
                                    PackageDataGrid.CurrentCell = new DataGridCellInfo(PackageDataGrid.SelectedItem, PackageDataGrid.Columns[0]);
                                }
                            }), System.Windows.Threading.DispatcherPriority.Background);
                        }
                        else if (status == "Loaded")
                        {
                            // Trigger unload button click
                            UnloadPackagesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            e.Handled = true;
                            // Restore focus to DataGrid cell after operation
                            _ = Dispatcher.BeginInvoke(new Action(() => 
                            {
                                PackageDataGrid.Focus();
                                if (PackageDataGrid.SelectedItem != null)
                                {
                                    PackageDataGrid.CurrentCell = new DataGridCellInfo(PackageDataGrid.SelectedItem, PackageDataGrid.Columns[0]);
                                }
                            }), System.Windows.Threading.DispatcherPriority.Background);
                        }
                        else
                        {
                            SetStatus($"Space does nothing: status is {status}.");
                            e.Handled = true;
                        }
                    }
                    else
                    {
                        SetStatus(UiText.Get("SpaceDoesNothingMixedLoadedAvailableSelectOne"));
                        e.Handled = true;
                    }
                }
                else
                {
                    SetStatus(UiText.Get("SpaceLoadsOneItemCtrlSpaceForMultiple"));
                    e.Handled = true;
                }
                
                return;
            }
            
            if (e.Key == Key.Delete && PackageDataGrid.SelectedItems.Count > 0)
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                DiscardSelected_Click(sender, null);
                e.Handled = true;
                return;
            }

            // Handle arrow key navigation to trigger image loading
            if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.PageUp || e.Key == Key.PageDown || e.Key == Key.Home || e.Key == Key.End)
            {
                // Let the default navigation happen first
                await Task.Delay(50); // Small delay to let selection change
                
                // Then trigger image loading for the new selection
                await RefreshSelectionDisplaysImmediate();
            }
        }

        private void DependenciesDataGrid_KeyDown(object sender, KeyEventArgs e)
        {
            // Handle spacebar (Space) or Ctrl+Space to toggle load/unload for dependencies
            if (e.Key == Key.Space && DependenciesDataGrid.SelectedItems.Count > 0)
            {
                // Prevent key repeat - only trigger on first press
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }
                
                // Check if Ctrl is pressed for multiple selection, or single item without Ctrl
                bool isCtrlPressed = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool isSingleSelection = DependenciesDataGrid.SelectedItems.Count == 1;
                
                // Only allow: single item with Space, or multiple items with Ctrl+Space
                if (isSingleSelection || isCtrlPressed)
                {
                    var selectedDependencies = DependenciesDataGrid.SelectedItems.Cast<DependencyItem>().ToList();
                    
                    // Check if all selected items have the same status
                    var statuses = selectedDependencies.Select(d => d.Status).Distinct().ToList();
                    
                    if (statuses.Count == 1)
                    {
                        // All items have same status - proceed with operation
                        var status = statuses[0];
                        
                        if (status == "Available" || status == "Outdated" || status == "Archived")
                        {
                            // Trigger load
                            LoadDependencies_Click(sender, e);
                            e.Handled = true;
                        }
                        else if (status == "Loaded")
                        {
                            // Trigger unload
                            UnloadDependencies_Click(sender, e);
                            e.Handled = true;
                        }
                        else
                        {
                            SetStatus($"Space does nothing: status is {status}.");
                            e.Handled = true;
                        }
                    }
                    else
                    {
                        SetStatus(UiText.Get("SpaceDoesNothingMixedStatusesSelectOneStatus"));
                        e.Handled = true;
                    }
                }
                else
                {
                    SetStatus(UiText.Get("SpaceLoadsOneItemCtrlSpaceForMultiple"));
                    e.Handled = true;
                }
                
                return;
            }
        }

        private void ScenesDataGrid_KeyDown(object sender, KeyEventArgs e)
        {
            // Handle Space or Ctrl+Space to load all dependencies
            if (e.Key == Key.Space && ScenesDataGrid.SelectedItems.Count > 0)
            {
                // Prevent key repeat - only trigger on first press
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                // Check if Ctrl is pressed for multiple selection, or single item without Ctrl
                bool isCtrlPressed = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool isSingleSelection = ScenesDataGrid.SelectedItems.Count == 1;

                // Only allow: single item with Space, or multiple items with Ctrl+Space
                if (isSingleSelection || isCtrlPressed)
                {
                    // Check if there are available dependencies to load
                    var hasAvailableDependencies = Dependencies.Any(d => d.Status == "Available" && d.Name != "No dependencies");
                    if (hasAvailableDependencies)
                    {
                        // Trigger load all dependencies button click
                        LoadAllDependenciesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        e.Handled = true;
                        // Restore focus to DataGrid cell after operation
                        _ = Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ScenesDataGrid.Focus();
                            if (ScenesDataGrid.SelectedItem != null)
                            {
                                ScenesDataGrid.CurrentCell = new DataGridCellInfo(ScenesDataGrid.SelectedItem, ScenesDataGrid.Columns[0]);
                            }
                        }), System.Windows.Threading.DispatcherPriority.Background);
                    }
                }

                return;
            }

            if (e.Key == Key.Delete && ScenesDataGrid.SelectedItems.Count > 0)
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                DiscardSelectedScenes_Click(sender, null);
                e.Handled = true;
            }
        }

        private void CustomAtomDataGrid_KeyDown(object sender, KeyEventArgs e)
        {
            // Handle Space or Ctrl+Space to load all dependencies
            if (e.Key == Key.Space && CustomAtomDataGrid.SelectedItems.Count > 0)
            {
                // Prevent key repeat - only trigger on first press
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                // Check if Ctrl is pressed for multiple selection, or single item without Ctrl
                bool isCtrlPressed = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool isSingleSelection = CustomAtomDataGrid.SelectedItems.Count == 1;

                // Only allow: single item with Space, or multiple items with Ctrl+Space
                if (isSingleSelection || isCtrlPressed)
                {
                    // Check if there are available dependencies to load
                    var hasAvailableDependencies = Dependencies.Any(d => d.Status == "Available" && d.Name != "No dependencies");
                    if (hasAvailableDependencies)
                    {
                        // Trigger load all dependencies button click
                        LoadAllDependenciesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        e.Handled = true;
                        // Restore focus to DataGrid cell after operation
                        _ = Dispatcher.BeginInvoke(new Action(() =>
                        {
                            CustomAtomDataGrid.Focus();
                            if (CustomAtomDataGrid.SelectedItem != null)
                            {
                                CustomAtomDataGrid.CurrentCell = new DataGridCellInfo(CustomAtomDataGrid.SelectedItem, CustomAtomDataGrid.Columns[0]);
                            }
                        }), System.Windows.Threading.DispatcherPriority.Background);
                    }
                }

                return;
            }

            if (e.Key == Key.Delete && CustomAtomDataGrid.SelectedItems.Count > 0)
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                DiscardSelectedCustomAtoms_Click(sender, null);
                e.Handled = true;
            }
        }

        #endregion

        #region Dependencies Drag Selection Handlers

        private void DependenciesDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // CRITICAL: Wrap everything in try-catch to prevent app crash
            try
            {
                // Check if we actually clicked on a row (not on empty space)
                var dataGrid = sender as DataGrid;
                if (dataGrid == null)
                    return;
                
                DependencyObject hitElement = null;
                try
                {
                    hitElement = dataGrid.InputHitTest(e.GetPosition(dataGrid)) as DependencyObject;
                }
                catch
                {
                    return;
                }
                
                DataGridRow row = null;
                try
                {
                    row = FindParent<DataGridRow>(hitElement);
                }
                catch
                {
                    return;
                }
                
                if (row == null)
                    return;

                // Only handle if exactly 1 item is selected (ignore group selections)
                if (DependenciesDataGrid.SelectedItems == null || DependenciesDataGrid.SelectedItems.Count != 1)
                    return;

                var selectedDep = DependenciesDataGrid.SelectedItems[0] as DependencyItem;
                if (selectedDep == null || string.IsNullOrEmpty(selectedDep.Name))
                    return;

                // Handle based on status
                // Check if status is a hex color (external destination) or standard status
                bool isExternalDestination = !string.IsNullOrEmpty(selectedDep.Status) && selectedDep.Status.StartsWith("#");
                
                if (selectedDep.Status == "Loaded" || selectedDep.Status == "Available" || isExternalDestination)
                {
                    // Open folder path for loaded/available items or external destinations
                    OpenDependencyFolderPath(selectedDep);
                }
                else if (selectedDep.Status == "Missing" || selectedDep.Status == "Unknown")
                {
                    // Copy to clipboard for missing items
                    CopyDependencyToClipboard(selectedDep);
                }
                
                // Mark event as handled to prevent further processing
                e.Handled = true;
            }
            catch { }
        }

        private void OpenDependencyFolderPath(DependencyItem dependency)
        {
            try
            {
                if (dependency == null)
                    return;
                
                if (_packageFileManager == null)
                {
                    SetStatus(UiText.Get("PackageFileManagerNotInitialized"));
                    return;
                }

                // First, check if this dependency exists in external destinations
                var externalFilePath = FindDependencyInExternalDestinations(dependency.Name);
                
                if (!string.IsNullOrEmpty(externalFilePath) && System.IO.File.Exists(externalFilePath))
                {
                    // Open folder and select the external file
                    OpenFolderAndSelectFile(externalFilePath);
                    SetStatus((UiText.IsChinese ? $"已打开所在目录 {dependency.Name}" : $"Opened folder for: {dependency.Name}"));
                    return;
                }

                // Dependencies may have .latest suffix, use ResolveDependencyToFilePath
                string filePath = null;
                
                try
                {
                    // Try to resolve the dependency to an actual file path
                    filePath = _packageFileManager.ResolveDependencyToFilePath(dependency.Name);
                }
                catch { }
                
                // If ResolveDependencyToFilePath didn't work, try GetPackageFileInfo
                if (string.IsNullOrEmpty(filePath))
                {
                    try
                    {
                        var fileInfo = _packageFileManager.GetPackageFileInfo(dependency.Name);
                        if (fileInfo != null)
                        {
                            filePath = fileInfo.CurrentPath;
                        }
                    }
                    catch { }
                }
                
                if (!string.IsNullOrEmpty(filePath) && System.IO.File.Exists(filePath))
                {
                    // Open folder and select the file - Explorer will reuse existing window if same folder
                    OpenFolderAndSelectFile(filePath);
                    SetStatus((UiText.IsChinese ? $"已打开所在目录 {dependency.Name}" : $"Opened folder for: {dependency.Name}"));
                }
                else
                {
                    SetStatus($"File not found: {dependency.Name}");
                }
            }
            catch (Exception ex)
            {
                SetStatus((UiText.IsChinese ? $"无法打开目录 {ex.Message}" : $"Failed to open folder: {ex.Message}"));
            }
        }
        
        /// <summary>
        /// Finds a dependency package in external destinations
        /// Returns the file path if found, otherwise empty string
        /// </summary>
        private string FindDependencyInExternalDestinations(string packageBaseName)
        {
            if (string.IsNullOrEmpty(packageBaseName) || _packageManager?.PackageMetadata == null)
                return "";
            
            // Search through all packages in metadata to find external ones matching the dependency
            foreach (var kvp in _packageManager.PackageMetadata)
            {
                var metadata = kvp.Value;
                
                // Check if this is an external package
                if (!metadata.IsExternal || string.IsNullOrEmpty(metadata.ExternalDestinationName))
                    continue;
                
                // Build the package name from metadata (Creator.PackageName format)
                var packageName = $"{metadata.CreatorName}.{metadata.PackageName}";
                
                // Check if this matches the dependency we're looking for
                if (packageName.Equals(packageBaseName, StringComparison.OrdinalIgnoreCase))
                {
                    // Return the file path if it exists
                    if (!string.IsNullOrEmpty(metadata.FilePath) && System.IO.File.Exists(metadata.FilePath))
                    {
                        return metadata.FilePath;
                    }
                }
            }
            
            return "";
        }

        private void CopyDependencyToClipboard(DependencyItem dependency)
        {
            try
            {
                System.Windows.Clipboard.SetText(dependency.Name);
                SetStatus((UiText.IsChinese ? $"已复制到剪贴板 {dependency.Name}" : $"Copied to clipboard: {dependency.Name}"));
            }
            catch (Exception ex)
            {
                SetStatus((UiText.IsChinese ? $"复制到剪贴板失败 {ex.Message}" : $"Failed to copy to clipboard: {ex.Message}"));
            }
        }

        private void PackageDataGrid_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                var dataGrid = sender as DataGrid;
                var hitTest = VisualTreeHelper.HitTest(dataGrid, e.GetPosition(dataGrid));
                var hitVisual = hitTest?.VisualHit as DependencyObject;

                // Star strip is a click target; arming drag here would turn a wobble while rating into a package drag.
                if (FindParent<VPM.Windows.VpbStarStrip>(hitVisual) != null)
                    return;

                var dataGridRow = FindParent<DataGridRow>(hitVisual);

                if (dataGridRow != null)
                {
                    _dragStartPoint = e.GetPosition(dataGrid);
                    _dragStartItem = dataGridRow;
                    _dragButton = e.ChangedButton;
                    _isDragging = false;

                    // Start drag watch timer
                    _dragWatchTimer?.Stop();
                    _dragWatchTimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(50)
                    };
                    _dragWatchTimer.Tick += DragWatchTimer_Tick;
                    _dragWatchTimer.Start();
                }
            }
        }

        private void PackageDataGrid_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == _dragButton)
            {
                var wasDragging = _isDragging;
                
                _dragWatchTimer?.Stop();
                _isDragging = false;
                _dragButton = null;
                _dragStartItem = null;
                
                // Ensure selection events are re-enabled
                _suppressSelectionEvents = false;
                
                // Trigger image loading if we were dragging
                if (wasDragging && PackageDataGrid?.SelectedItems?.Count > 0)
                {
                    // Re-trigger the selection changed handler to load images
                    PackageDataGrid_SelectionChanged(PackageDataGrid, null);
                }
            }
        }

        private void PackageDataGrid_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragButton == MouseButton.Left && _dragStartItem != null)
            {
                var dataGrid = sender as DataGrid;
                var currentPoint = e.GetPosition(dataGrid);
                
                // Only start drag selection if we've moved a reasonable distance
                if (Math.Abs(currentPoint.X - _dragStartPoint.X) > 8 || Math.Abs(currentPoint.Y - _dragStartPoint.Y) > 8)
                {
                    // Now we're actually dragging
                    if (!_isDragging)
                    {
                        _isDragging = true;
                    }
                    
                    var hitTest = VisualTreeHelper.HitTest(dataGrid, currentPoint);
                    var currentItem = FindParent<DataGridRow>(hitTest?.VisualHit as DependencyObject);
                    
                    // Normal left button drag selection - select range
                    if (currentItem != null && _dragStartItem != null)
                    {
                        // Suppress selection events only during actual dragging
                        _suppressSelectionEvents = true;
                        try
                        {
                            SelectItemsBetween(dataGrid, _dragStartItem, currentItem);
                        }
                        finally
                        {
                            // Don't re-enable here - wait for mouse up
                        }
                    }
                }
            }
        }

        private void DependenciesDataGrid_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                var dataGrid = sender as DataGrid;
                var hitTest = VisualTreeHelper.HitTest(dataGrid, e.GetPosition(dataGrid));
                var dataGridRow = FindParent<DataGridRow>(hitTest?.VisualHit as DependencyObject);
                
                if (dataGridRow != null)
                {
                    _dragStartPoint = e.GetPosition(dataGrid);
                    _dragStartItem = dataGridRow;
                    _dragButton = e.ChangedButton;
                    _isDragging = false;

                    // Start drag watch timer
                    _dragWatchTimer?.Stop();
                    _dragWatchTimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(50)
                    };
                    _dragWatchTimer.Tick += DragWatchTimer_Tick;
                    _dragWatchTimer.Start();

                }
            }
        }

        private void DependenciesDataGrid_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == _dragButton)
            {
                var wasDragging = _isDragging;
                
                _dragWatchTimer?.Stop();
                _isDragging = false;
                _dragButton = null;
                _dragStartItem = null;
                
                // Ensure selection events are re-enabled
                _suppressSelectionEvents = false;
                
                // Update deps search clear button after drag selection
                if (wasDragging)
                {
                    UpdateDepsSearchClearButton();
                }
                
                // Dependencies don't trigger image refresh, but log the completion
            }
        }

        private void DependenciesDataGrid_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragButton == MouseButton.Left && _dragStartItem != null)
            {
                var dataGrid = sender as DataGrid;
                var currentPoint = e.GetPosition(dataGrid);
                
                // Only start drag selection if we've moved a reasonable distance
                if (Math.Abs(currentPoint.X - _dragStartPoint.X) > 8 || Math.Abs(currentPoint.Y - _dragStartPoint.Y) > 8)
                {
                    // Now we're actually dragging
                    if (!_isDragging)
                    {
                        _isDragging = true;
                    }
                    
                    var hitTest = VisualTreeHelper.HitTest(dataGrid, currentPoint);
                    var currentItem = FindParent<DataGridRow>(hitTest?.VisualHit as DependencyObject);
                    
                    // Normal left button drag selection - select range
                    if (currentItem != null && _dragStartItem != null)
                    {
                        // Suppress selection events only during actual dragging
                        _suppressSelectionEvents = true;
                        try
                        {
                            SelectItemsBetween(dataGrid, _dragStartItem, currentItem);
                        }
                        finally
                        {
                            // Don't re-enable here - wait for mouse up
                        }
                    }
                }
            }
        }

        #endregion

        #region Drag Selection Helper Methods

        private void SelectItemsBetween(object control, object startItem, object endItem)
        {
            try
            {
                if (control is DataGrid dataGrid)
                {
                    // DataGrid selection logic
                    var startIndex = dataGrid.ItemContainerGenerator.IndexFromContainer(startItem as DataGridRow);
                    var endIndex = dataGrid.ItemContainerGenerator.IndexFromContainer(endItem as DataGridRow);
                    
                    if (startIndex == -1 || endIndex == -1) return;
                    
                    // Ensure start is before end
                    if (startIndex > endIndex)
                    {
                        var temp = startIndex;
                        startIndex = endIndex;
                        endIndex = temp;
                    }
                    
                    // Clear selection if not holding Ctrl
                    if (!Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.RightCtrl))
                    {
                        dataGrid.SelectedItems.Clear();
                    }
                    
                    // Select all items in range
                    for (int i = startIndex; i <= endIndex; i++)
                    {
                        var item = dataGrid.Items[i];
                        if (item != null && !dataGrid.SelectedItems.Contains(item))
                        {
                            dataGrid.SelectedItems.Add(item);
                        }
                    }
                }
                else if (control is ListView listView)
                {
                    // ListView selection logic (for dependencies)
                    var startIndex = listView.ItemContainerGenerator.IndexFromContainer(startItem as ListViewItem);
                    var endIndex = listView.ItemContainerGenerator.IndexFromContainer(endItem as ListViewItem);
                    
                    if (startIndex == -1 || endIndex == -1) return;
                    
                    // Ensure start is before end
                    if (startIndex > endIndex)
                    {
                        var temp = startIndex;
                        startIndex = endIndex;
                        endIndex = temp;
                    }
                    
                    // Clear selection if not holding Ctrl
                    if (!Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.RightCtrl))
                    {
                        listView.SelectedItems.Clear();
                    }
                    
                    // Select all items in range
                    for (int i = startIndex; i <= endIndex; i++)
                    {
                        var container = listView.ItemContainerGenerator.ContainerFromIndex(i) as ListViewItem;
                        if (container != null)
                        {
                            container.IsSelected = true;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Ignore selection errors during drag operations
            }
        }

        private T FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            if (child == null) return null;
            
            DependencyObject parentObject = VisualTreeHelper.GetParent(child);
            
            if (parentObject == null) return null;
            
            T parent = parentObject as T;
            if (parent != null)
                return parent;
            else
                return FindParent<T>(parentObject);
        }

        private async Task RefreshSelectionDisplays()
        {
            await RefreshSelectionDisplaysImmediate();
        }
        
        private async Task RefreshSelectionDisplaysImmediate()
        {
            // Cancel any previous image loading operation
            _imageLoadingCts?.Cancel();
            _imageLoadingCts?.Dispose();
            _imageLoadingCts = new System.Threading.CancellationTokenSource();
            var imageToken = _imageLoadingCts.Token;
            
            // Always allow new selections to interrupt previous image loading
            // This ensures clicking on a package always loads its images, even if previous loading is in progress
            
            // Skip if already displaying images to prevent concurrent operations
            // if (_isDisplayingImages)
            // {
            //    return;
            // }
            
            try
            {
                _isDisplayingImages = true;
                var selectedPackages = PackageDataGrid.SelectedItems.Cast<PackageItem>().ToList();
                
                if (selectedPackages.Count == 0)
                {
                    PackageInfoTextBlock.Text = UiText.Get("NoPackagesSelected");
                    
                    // Clear images when no packages are selected
                    PreviewImages.Clear();
                    
                    // Clear dependencies when no packages are selected to prevent loading all deps
                    ClearDependenciesDisplay();
                    
                    // Clear category tabs when no packages are selected
                    ClearCategoryTabs();
                    
                    // Hide preview panel when no packages are selected
                    HidePreviewPanel();
                    
                    // Reset both tab counts to 0
                    _dependenciesCount = 0;
                    _dependentsCount = 0;
                    DependenciesCountText.Text = "(0)";
                    DependentsCountText.Text = "(0)";
                    
                    // Don't show dependency images when no packages are selected
                    // DisplaySelectedDependenciesImages();
                }
                else if (selectedPackages.Count == 1)
                {
                    var packageItem = selectedPackages[0];
                    
                    DisplayPackageInfo(packageItem);
                    UpdateBothTabCounts(packageItem);
                    
                    RefreshDependenciesDisplay();
                    
                    await DisplayPackageImagesAsync(packageItem, imageToken);
                }
                else
                {
                    DisplayMultiplePackageInfo(selectedPackages);
                    UpdateBothTabCountsForMultiple(selectedPackages);
                    
                    RefreshDependenciesDisplay();
                    
                    // Use standard loading (now optimized)
                    await DisplayMultiplePackageImagesAsync(selectedPackages, null, imageToken);
                }
                
                // Reset scroll position to top for fresh selections
                if (ImagesListView != null)
                {
                    var scrollViewer = FindVisualChild<ScrollViewer>(ImagesListView);
                    scrollViewer?.ScrollToTop();
                }
                
                // Update button bar based on selection
                UpdatePackageButtonBar();
            }
            catch (Exception)
            {
            }
            finally
            {
                _isDisplayingImages = false;
            }
        }
        
        /// <summary>
        /// Refreshes selection displays without loading images (for drag operations)
        /// </summary>
        private async Task RefreshSelectionDisplaysWithoutImages()
        {
            try
            {
                var selectedPackages = PackageDataGrid.SelectedItems.Cast<PackageItem>().ToList();
                
                if (selectedPackages.Count == 0)
                {
                    // Clear images when no selection
                    PreviewImages.Clear();
                    PackageInfoTextBlock.Text = UiText.Get("NoPackagesSelected");
                    ClearDependenciesDisplay();
                    ClearCategoryTabs();
                    
                    // Reset both tab counts to 0
                    _dependenciesCount = 0;
                    _dependentsCount = 0;
                    DependenciesCountText.Text = "(0)";
                    DependentsCountText.Text = "(0)";
                    
                    // Check if dependencies are selected and show their images
                    DisplaySelectedDependenciesImages();
                }
                else if (selectedPackages.Count == 1)
                {
                    var packageItem = selectedPackages[0];
                    DisplayPackageInfo(packageItem);
                    
                    UpdateBothTabCounts(packageItem);
                    
                    if (_showingDependents)
                        DisplayDependents(packageItem);
                    else
                        DisplayDependencies(packageItem);
                    
                    // Skip image loading for drag operations - will be loaded after delay
                }
                else
                {
                    DisplayMultiplePackageInfo(selectedPackages);
                    
                    UpdateBothTabCountsForMultiple(selectedPackages);
                    
                    if (_showingDependents)
                        DisplayConsolidatedDependents(selectedPackages);
                    else
                        DisplayConsolidatedDependencies(selectedPackages);
                    
                    // Skip image loading for drag operations - will be loaded after delay
                }
                
                // Update button bar based on selection
                UpdatePackageButtonBar();
            }
            catch (Exception)
            {
            }
            
            // Return completed task since this is synchronous UI work
            await Task.CompletedTask;
        }
        
        /// <summary>
        /// Loads images for the current selection (used after drag operations)
        /// </summary>
        private async Task LoadImagesForCurrentSelection()
        {
            try
            {
                var selectedPackages = PackageDataGrid.SelectedItems.Cast<PackageItem>().ToList();
                
                if (selectedPackages.Count == 1)
                {
                    var packageItem = selectedPackages[0];
                    await DisplayPackageImagesAsync(packageItem);
                }
                else if (selectedPackages.Count > 1)
                {
                    await DisplayMultiplePackageImagesAsync(selectedPackages);
                }
                // If no selection, images are already cleared
            }
            catch (Exception)
            {
                // Ignore errors in delayed image loading
            }
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Opens Windows Explorer and selects the specified file.
        /// Note: Windows Explorer opens a new window each time by design when using /select.
        /// </summary>
        private void OpenFolderAndSelectFile(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                {
                    SetStatus(UiText.Get("CannotOpenFolderInvalidFilePath"));
                    return;
                }

                // Ensure path is absolute and uses correct separators
                try 
                {
                    filePath = Path.GetFullPath(filePath);
                }
                catch
                {
                    // If path is invalid, try to use it as is if it exists, otherwise return
                    if (!File.Exists(filePath))
                    {
                        SetStatus($"Cannot open folder: Path is invalid: {filePath}");
                        return;
                    }
                }

                if (!File.Exists(filePath))
                {
                    SetStatus($"Cannot open folder: File does not exist: {filePath}");
                    return;
                }

                // Use /select to open Explorer and select the file
                // Note: This will open a new window each time - this is standard Windows behavior
                // Ensure arguments are properly quoted and separated
                var argument = $"/select, \"{filePath}\"";
                
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = argument,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                SetStatus($"Error opening folder: {ex.Message}");
            }
        }

        /// <summary>
        /// Display image previews for selected dependencies
        /// </summary>
        private async void DisplaySelectedDependenciesImages()
        {
            try
            {
                // Skip dependency image display in scene mode - scenes manage their own image display
                if (_currentContentMode == "Scenes")
                {
                    return;
                }
                
                // Skip if already displaying images to prevent concurrent operations
                if (_isDisplayingImages)
                {
                    return;
                }
                
                // Get both selected packages and dependencies
                var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>()?.ToList() ?? new List<PackageItem>();
                var selectedDependencies = DependenciesDataGrid?.SelectedItems?.Cast<DependencyItem>()?.ToList() ?? new List<DependencyItem>();

                // Skip image loading for large selections to prevent UI hang
                // Large selections are typically for batch operations (load/unload/optimize)
                if (selectedDependencies.Count > 50)
                {
                    PreviewImages.Clear();
                    SetStatus($"{selectedDependencies.Count} dependencies selected – image preview disabled for performance");
                    _isDisplayingImages = false;
                    return;
                }

                // Check if the selection has actually changed
                var currentPackageNames = selectedPackages.Select(p => p.Name).OrderBy(n => n).ToList();
                var currentDependencyNames = selectedDependencies.Select(d => d.DisplayName).OrderBy(n => n).ToList();

                if (currentPackageNames.SequenceEqual(_currentlyDisplayedPackages) &&
                    currentDependencyNames.SequenceEqual(_currentlyDisplayedDependencies))
                {
                    // Selection hasn't changed, no need to reload images
                    return;
                }
                
                // Always allow new selections to interrupt previous image loading
                _isDisplayingImages = true;

                // Update the tracking
                _currentlyDisplayedPackages = currentPackageNames;
                _currentlyDisplayedDependencies = currentDependencyNames;

                // Convert selected dependencies to package items
                // DisplayMultiplePackageImagesAsync uses LoadImageAsync which has cache-first strategy
                // and doesn't hold archives open, so no pre-indexing needed here
                List<PackageItem> dependencyPackages = await Task.Run(() =>
                {
                    return ConvertDependenciesToPackages(selectedDependencies);
                });
                
                // Ensure dependency/dependent packages are indexed for image display
                // This is necessary because dependents may not have been in the initial index build
                if (dependencyPackages.Count > 0 && _imageManager != null && _packageManager != null)
                {
                    var unindexedPaths = new List<string>();
                    foreach (var depPackage in dependencyPackages)
                    {
                        var packageKey = !string.IsNullOrEmpty(depPackage.MetadataKey) ? depPackage.MetadataKey : depPackage.Name;
                        if (_packageManager.PackageMetadata.TryGetValue(packageKey, out var metadata))
                        {
                            var packageBase = System.IO.Path.GetFileNameWithoutExtension(metadata.Filename);
                            if (!_imageManager.ImageIndex.ContainsKey(packageBase))
                            {
                                unindexedPaths.Add(metadata.FilePath);
                            }
                        }
                    }
                    
                    // Index any missing packages
                    if (unindexedPaths.Count > 0)
                    {
                        await _imageManager.BuildImageIndexFromVarsAsync(unindexedPaths, false, maxImagesPerVar: 50);
                    }
                }

                // If dependencies are selected, show ONLY their images, not the parent packages
                var allPackages = new List<PackageItem>();
                var packageSources = new List<bool>(); // true = package, false = dependency

                if (dependencyPackages != null && dependencyPackages.Count > 0)
                {
                    // Show only dependency/dependent images
                    allPackages = dependencyPackages;
                    packageSources = Enumerable.Repeat(false, dependencyPackages.Count).ToList();
                }
                else
                {
                    // Show only parent package images
                    allPackages = selectedPackages;
                    packageSources = Enumerable.Repeat(true, selectedPackages.Count).ToList();
                }

                if (allPackages.Count == 0)
                {
                    PreviewImages.Clear();
                }
                else
                {
                    // Display images for either parent packages or selected dependencies/dependents
                    // Use cancellation token so image loading can be interrupted by load/unload/optimize operations
                    if (_imageLoadingCts == null)
                    {
                        _imageLoadingCts = new System.Threading.CancellationTokenSource();
                    }
                    
                    if (allPackages.Count == 1)
                    {
                        await DisplayPackageImagesAsync(allPackages[0], _imageLoadingCts.Token);
                    }
                    else
                    {
                        await DisplayMultiplePackageImagesAsync(allPackages, packageSources, _imageLoadingCts.Token);
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                _isDisplayingImages = false;
            }
        }

        /// <summary>
        /// Convert selected dependencies to package items by finding matching packages
        /// </summary>
        private List<PackageItem> ConvertDependenciesToPackages(List<DependencyItem> dependencies)
        {
            var result = new List<PackageItem>();

            if (dependencies == null || dependencies.Count == 0)
            {
                return result;
            }

            if (_packageManager?.PackageMetadata == null || _packageManager.PackageMetadata.Count == 0)
            {
                return result;
            }

            // Use cached lookup to avoid rebuilding on every call (major performance improvement)
            // Only rebuild if package metadata count has changed
            var currentVersion = _packageManager.PackageMetadata.Count;
            if (_packageLookupCache == null || _packageLookupCacheVersion != currentVersion)
            {
                _packageLookupCache = new Dictionary<string, List<(string key, int version)>>(StringComparer.OrdinalIgnoreCase);
                
                foreach (var kvp in _packageManager.PackageMetadata)
                {
                    var key = kvp.Key;
                    var normalizedKey = NormalizePackageName(key); // Remove #archived suffix
                    var version = ExtractVersionFromPackageName(normalizedKey);
                    
                    // Extract base name (without version number)
                    // e.g., "Creator.Package.1" -> "Creator.Package"
                    string baseName = normalizedKey;
                    if (version > 0)
                    {
                        var parts = normalizedKey.Split('.');
                        if (parts.Length >= 3 && int.TryParse(parts.Last(), out _))
                        {
                            baseName = string.Join(".", parts.Take(parts.Length - 1));
                        }
                    }
                    
                    if (!_packageLookupCache.ContainsKey(baseName))
                    {
                        _packageLookupCache[baseName] = new List<(string, int)>();
                    }
                    
                    _packageLookupCache[baseName].Add((key, version));
                }
                
                _packageLookupCacheVersion = currentVersion;
            }

            foreach (var dependency in dependencies)
            {
                // Skip placeholder items
                if (dependency.Name == "No dependencies" || dependency.Name == "No dependencies found" ||
                    dependency.Name == "No dependents" || dependency.Name == "No dependents found")
                    continue;

                string baseDependencyName = dependency.Name;
                bool isLatest = string.Equals(dependency.Version, "latest", StringComparison.OrdinalIgnoreCase);
                int? requestedVersion = null;
                if (!string.IsNullOrEmpty(dependency.Version) && !isLatest)
                {
                    if (int.TryParse(dependency.Version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var versionNumber))
                    {
                        requestedVersion = versionNumber;
                    }
                }

                // Fast lookup using pre-built cache instead of scanning all keys
                if (!_packageLookupCache.TryGetValue(baseDependencyName, out var matchingEntries))
                {
                    continue;
                }

                string selectedKey = null;

                if (requestedVersion.HasValue)
                {
                    // Find exact version match
                    var versionMatch = matchingEntries.FirstOrDefault(e => e.version == requestedVersion.Value);
                    if (versionMatch != default)
                    {
                        selectedKey = versionMatch.key;
                    }
                }

                if (selectedKey == null)
                {
                    if (isLatest)
                    {
                        // Find highest version
                        var maxVersion = matchingEntries.Max(e => e.version);
                        selectedKey = matchingEntries
                            .Where(e => e.version == maxVersion)
                            .Select(e => e.key)
                            .FirstOrDefault();
                        
                        // Prefer archived if available
                        var archivedKey = matchingEntries
                            .Where(e => e.version == maxVersion && e.key.EndsWith("#archived", StringComparison.OrdinalIgnoreCase))
                            .Select(e => e.key)
                            .FirstOrDefault();
                        if (!string.IsNullOrEmpty(archivedKey))
                        {
                            selectedKey = archivedKey;
                        }
                    }
                    else
                    {
                        // No specific version requested, use first match (prefer archived)
                        var archivedKey = matchingEntries.FirstOrDefault(e => e.key.EndsWith("#archived", StringComparison.OrdinalIgnoreCase));
                        selectedKey = archivedKey != default ? archivedKey.key : matchingEntries.First().key;
                    }
                }

                if (string.IsNullOrEmpty(selectedKey))
                {
                    continue;
                }

                if (_packageManager.PackageMetadata.TryGetValue(selectedKey, out var metadata))
                {
                    var packageItem = CreatePackageItemFromMetadata(selectedKey, metadata);
                    result.Add(packageItem);
                }
            }

            return result;
        }

        /// <summary>
        /// Extract version number from a package name like "Creator.Package.123"
        /// </summary>
        private static string NormalizePackageName(string packageName)
        {
            if (string.IsNullOrEmpty(packageName))
            {
                return packageName;
            }

            return packageName.EndsWith("#archived", StringComparison.OrdinalIgnoreCase)
                ? packageName[..^9]
                : packageName;
        }

        private int ExtractVersionFromPackageName(string packageName)
        {
            var normalizedName = NormalizePackageName(packageName);
            var parts = normalizedName.Split('.');
            if (parts.Length >= 3 && int.TryParse(parts.Last(), out var version))
            {
                return version;
            }
            return 0; // Default version if no version found
        }

        private static string SelectPreferredMetadataKey(List<string> candidateKeys)
        {
            if (candidateKeys == null || candidateKeys.Count == 0)
            {
                return null;
            }

            // Prefer archived variant if available to match archived dependency context
            var archivedKey = candidateKeys.FirstOrDefault(k => k.EndsWith("#archived", StringComparison.OrdinalIgnoreCase));
            return archivedKey ?? candidateKeys.First();
        }

        private PackageItem CreatePackageItemFromMetadata(string metadataKey, VarMetadata metadata)
        {
            if (metadata == null)
            {
                return null;
            }

            string packageName = metadataKey.EndsWith("#archived", StringComparison.OrdinalIgnoreCase)
                ? metadataKey
                : Path.GetFileNameWithoutExtension(metadata.Filename);

            return new PackageItem
            {
                MetadataKey = metadataKey,
                Name = packageName,
                Status = metadata.Status,
                Creator = metadata.CreatorName ?? "Unknown",
                DependencyCount = metadata.Dependencies?.Length ?? 0,
                DependentsCount = 0, // Will be calculated on full refresh
                FileSize = metadata.FileSize,
                ModifiedDate = metadata.ModifiedDate,
                IsLatestVersion = true,
                IsDuplicate = metadata.IsDuplicate,
                DuplicateLocationCount = metadata.DuplicateLocationCount,
                IsOldVersion = metadata.IsOldVersion,
                LatestVersionNumber = metadata.LatestVersionNumber,
                IsDamaged = metadata.IsDamaged,
                DamageReason = metadata.DamageReason,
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
                ExternalDestinationName = metadata.ExternalDestinationName,
                ExternalDestinationColorHex = metadata.ExternalDestinationColorHex,
                OriginalExternalDestinationColorHex = metadata.OriginalExternalDestinationColorHex
            };
        }

        #endregion

        #region Filter Resize Thumb Event Handlers

        private void FilterResizeThumb_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        {
            if (sender is System.Windows.Controls.Primitives.Thumb thumb && thumb.Tag is string filterType)
            {
                try
                {
                    // Update the height dynamically as the thumb is being dragged
                    ListBox targetList = GetFilterListBox(filterType);
                    
                    if (targetList != null)
                    {
                        double newHeight = targetList.ActualHeight + e.VerticalChange;
                        // Clamp to min height only, allow very large max height (effectively unlimited)
                        double minHeight = targetList.MinHeight > 0 ? targetList.MinHeight : 50;
                        double maxHeight = 5000; // Very large maximum height (effectively unlimited for practical use)
                        newHeight = Math.Max(minHeight, Math.Min(maxHeight, newHeight));
                        targetList.Height = newHeight;
                    }
                }
                catch (Exception)
                {
                    // Ignore errors during drag
                }
            }
        }

        private void FilterResizeThumb_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            if (sender is System.Windows.Controls.Primitives.Thumb thumb && thumb.Tag is string filterType)
            {
                try
                {
                    // Save the new height to settings based on which filter was resized
                    switch (filterType)
                    {
                        case "DateFilter":
                            if (DateFilterList != null)
                                _settingsManager.Settings.DateFilterHeight = DateFilterList.ActualHeight;
                            break;
                        case "StatusFilter":
                            if (StatusFilterList != null)
                                _settingsManager.Settings.StatusFilterHeight = StatusFilterList.ActualHeight;
                            break;
                        case "ContentTypesFilter":
                            if (ContentTypesList != null)
                                _settingsManager.Settings.ContentTypesFilterHeight = ContentTypesList.ActualHeight;
                            break;
                        case "CreatorsFilter":
                            if (CreatorsList != null)
                                _settingsManager.Settings.CreatorsFilterHeight = CreatorsList.ActualHeight;
                            break;
                        case "SubfoldersFilter":
                            if (SubfoldersFilterList != null)
                                _settingsManager.Settings.SubfoldersFilterHeight = SubfoldersFilterList.ActualHeight;
                            break;
                        case "LicenseTypeFilter":
                            if (LicenseTypeList != null)
                                _settingsManager.Settings.LicenseTypeFilterHeight = LicenseTypeList.ActualHeight;
                            break;
                        case "FileSizeFilter":
                            if (FileSizeFilterList != null)
                                _settingsManager.Settings.FileSizeFilterHeight = FileSizeFilterList.ActualHeight;
                            break;
                        case "DamagedFilter":
                            if (DamagedFilterList != null)
                                _settingsManager.Settings.DamagedFilterHeight = DamagedFilterList.ActualHeight;
                            break;
                        case "DestinationsFilter":
                            if (DestinationsFilterList != null)
                                _settingsManager.Settings.DestinationsFilterHeight = DestinationsFilterList.ActualHeight;
                            break;
                        case "PlaylistsFilter":
                            if (PlaylistsFilterList != null)
                                _settingsManager.Settings.PlaylistsFilterHeight = PlaylistsFilterList.ActualHeight;
                            break;
                        case "VpbRatingFilter":
                            if (VpbRatingFilterList != null)
                                _settingsManager.Settings.VpbRatingFilterHeight = VpbRatingFilterList.ActualHeight;
                            break;
                        case "VpbTagFilter":
                            if (VpbTagFilterList != null)
                                _settingsManager.Settings.VpbTagFilterHeight = VpbTagFilterList.ActualHeight;
                            break;
                        case "VpbLookFilter":
                            if (VpbLookFilterList != null)
                                _settingsManager.Settings.VpbLookFilterHeight = VpbLookFilterList.ActualHeight;
                            break;
                        case "VpbHubCategoryFilter":
                            if (VpbHubCategoryFilterList != null)
                                _settingsManager.Settings.VpbHubCategoryFilterHeight = VpbHubCategoryFilterList.ActualHeight;
                            break;
                        case "VpbHubTagFilter":
                            if (VpbHubTagFilterList != null)
                                _settingsManager.Settings.VpbHubTagFilterHeight = VpbHubTagFilterList.ActualHeight;
                            break;
                    }
                }
                catch (Exception)
                {
                    // Ignore errors saving filter heights
                }
            }
        }

        private ListBox GetFilterListBox(string filterType)
        {
            return filterType switch
            {
                "DateFilter" => DateFilterList,
                "StatusFilter" => StatusFilterList,
                "ContentTypesFilter" => ContentTypesList,
                "CreatorsFilter" => CreatorsList,
                "SubfoldersFilter" => SubfoldersFilterList,
                "LicenseTypeFilter" => LicenseTypeList,
                "FileSizeFilter" => FileSizeFilterList,
                "DamagedFilter" => DamagedFilterList,
                "DestinationsFilter" => DestinationsFilterList,
                "PlaylistsFilter" => PlaylistsFilterList,
                "VpbRatingFilter" => VpbRatingFilterList,
                "VpbTagFilter" => VpbTagFilterList,
                "VpbLookFilter" => VpbLookFilterList,
                "VpbHubCategoryFilter" => VpbHubCategoryFilterList,
                "VpbHubTagFilter" => VpbHubTagFilterList,
                _ => null
            };
        }

        private void ToggleFilterVisibility_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string filterType)
            {
                try
                {
                    // Toggle visibility for the specified filter section
                    bool newVisibility = false;
                    ListBox targetList = null;
                    Grid textBoxGrid = null;
                    Grid expandedGrid = null;
                    Grid collapsedGrid = null;
                    
                    switch (filterType)
                    {
                        case "DateFilter":
                            newVisibility = !_settingsManager.Settings.DateFilterVisible;
                            _settingsManager.Settings.DateFilterVisible = newVisibility;
                            targetList = DateFilterList;
                            expandedGrid = DateFilterExpandedGrid;
                            collapsedGrid = DateFilterCollapsedGrid;
                            break;
                        case "StatusFilter":
                            newVisibility = !_settingsManager.Settings.StatusFilterVisible;
                            _settingsManager.Settings.StatusFilterVisible = newVisibility;
                            targetList = StatusFilterList;
                            expandedGrid = StatusFilterExpandedGrid;
                            collapsedGrid = StatusFilterCollapsedGrid;
                            break;
                        case "ContentTypesFilter":
                            newVisibility = !_settingsManager.Settings.ContentTypesFilterVisible;
                            _settingsManager.Settings.ContentTypesFilterVisible = newVisibility;
                            targetList = ContentTypesList;
                            textBoxGrid = ContentTypesFilterTextBoxGrid;
                            collapsedGrid = ContentTypesFilterCollapsedGrid;
                            break;
                        case "CreatorsFilter":
                            newVisibility = !_settingsManager.Settings.CreatorsFilterVisible;
                            _settingsManager.Settings.CreatorsFilterVisible = newVisibility;
                            targetList = CreatorsList;
                            textBoxGrid = CreatorsFilterTextBoxGrid;
                            collapsedGrid = CreatorsFilterCollapsedGrid;
                            break;
                        case "LicenseTypeFilter":
                            newVisibility = !_settingsManager.Settings.LicenseTypeFilterVisible;
                            _settingsManager.Settings.LicenseTypeFilterVisible = newVisibility;
                            targetList = LicenseTypeList;
                            textBoxGrid = LicenseTypeFilterTextBoxGrid;
                            collapsedGrid = LicenseTypeFilterCollapsedGrid;
                            break;
                        case "FileSizeFilter":
                            newVisibility = !_settingsManager.Settings.FileSizeFilterVisible;
                            _settingsManager.Settings.FileSizeFilterVisible = newVisibility;
                            targetList = FileSizeFilterList;
                            expandedGrid = FileSizeFilterExpandedGrid;
                            collapsedGrid = FileSizeFilterCollapsedGrid;
                            break;
                        case "SubfoldersFilter":
                            newVisibility = !_settingsManager.Settings.SubfoldersFilterVisible;
                            _settingsManager.Settings.SubfoldersFilterVisible = newVisibility;
                            targetList = SubfoldersFilterList;
                            expandedGrid = SubfoldersFilterTextBoxGrid;
                            collapsedGrid = SubfoldersFilterCollapsedGrid;
                            break;
                        case "DamagedFilter":
                            newVisibility = !_settingsManager.Settings.DamagedFilterVisible;
                            _settingsManager.Settings.DamagedFilterVisible = newVisibility;
                            targetList = DamagedFilterList;
                            expandedGrid = DamagedFilterExpandedGrid;
                            collapsedGrid = DamagedFilterCollapsedGrid;
                            break;
                        case "SceneTypeFilter":
                            newVisibility = !_settingsManager.Settings.SceneTypeFilterVisible;
                            _settingsManager.Settings.SceneTypeFilterVisible = newVisibility;
                            targetList = SceneTypeFilterList;
                            textBoxGrid = SceneTypeFilterTextBoxGrid;
                            expandedGrid = null;
                            collapsedGrid = SceneTypeFilterCollapsedGrid;
                            break;
                        case "SceneCreatorFilter":
                            newVisibility = !_settingsManager.Settings.SceneCreatorFilterVisible;
                            _settingsManager.Settings.SceneCreatorFilterVisible = newVisibility;
                            targetList = SceneCreatorFilterList;
                            textBoxGrid = SceneCreatorFilterTextBoxGrid;
                            expandedGrid = null;
                            collapsedGrid = SceneCreatorFilterCollapsedGrid;
                            break;
                        case "SceneSourceFilter":
                            newVisibility = !_settingsManager.Settings.SceneSourceFilterVisible;
                            _settingsManager.Settings.SceneSourceFilterVisible = newVisibility;
                            targetList = SceneSourceFilterList;
                            expandedGrid = SceneSourceFilterExpandedGrid;
                            collapsedGrid = SceneSourceFilterCollapsedGrid;
                            break;
                        case "PresetCategoryFilter":
                            newVisibility = !_settingsManager.Settings.PresetCategoryFilterVisible;
                            _settingsManager.Settings.PresetCategoryFilterVisible = newVisibility;
                            targetList = PresetCategoryFilterList;
                            textBoxGrid = PresetCategoryFilterTextBoxGrid;
                            collapsedGrid = PresetCategoryFilterCollapsedGrid;
                            break;
                        case "PresetSubfolderFilter":
                            newVisibility = !_settingsManager.Settings.PresetSubfolderFilterVisible;
                            _settingsManager.Settings.PresetSubfolderFilterVisible = newVisibility;
                            targetList = PresetSubfolderFilterList;
                            textBoxGrid = PresetSubfolderFilterTextBoxGrid;
                            collapsedGrid = PresetSubfolderFilterCollapsedGrid;
                            break;
                        case "SceneDateFilter":
                            if (_settingsManager?.Settings != null)
                            {
                                _settingsManager.Settings.SceneDateFilterVisible = !_settingsManager.Settings.SceneDateFilterVisible;
                                ApplyFilterVisibilityStates(_settingsManager.Settings);
                            }
                            break;
                        case "SceneFileSizeFilter":
                            if (_settingsManager?.Settings != null)
                            {
                                _settingsManager.Settings.SceneFileSizeFilterVisible = !_settingsManager.Settings.SceneFileSizeFilterVisible;
                                ApplyFilterVisibilityStates(_settingsManager.Settings);
                            }
                            break;
                        case "PresetDateFilter":
                            newVisibility = !_settingsManager.Settings.PresetDateFilterVisible;
                            _settingsManager.Settings.PresetDateFilterVisible = newVisibility;
                            targetList = PresetDateFilterList;
                            expandedGrid = PresetDateFilterExpandedGrid;
                            collapsedGrid = PresetDateFilterCollapsedGrid;
                            break;
                        case "PresetFileSizeFilter":
                            newVisibility = !_settingsManager.Settings.PresetFileSizeFilterVisible;
                            _settingsManager.Settings.PresetFileSizeFilterVisible = newVisibility;
                            targetList = PresetFileSizeFilterList;
                            expandedGrid = PresetFileSizeFilterExpandedGrid;
                            collapsedGrid = PresetFileSizeFilterCollapsedGrid;
                            break;
                        case "SceneStatusFilter":
                            if (_settingsManager?.Settings != null)
                            {
                                _settingsManager.Settings.SceneStatusFilterVisible = !_settingsManager.Settings.SceneStatusFilterVisible;
                                ApplyFilterVisibilityStates(_settingsManager.Settings);
                            }
                            break;
                        case "PresetStatusFilter":
                            newVisibility = !_settingsManager.Settings.PresetStatusFilterVisible;
                            _settingsManager.Settings.PresetStatusFilterVisible = newVisibility;
                            targetList = PresetStatusFilterList;
                            expandedGrid = PresetStatusFilterExpandedGrid;
                            collapsedGrid = PresetStatusFilterCollapsedGrid;
                            break;
                        case "DestinationsFilter":
                            newVisibility = !_settingsManager.Settings.DestinationsFilterVisible;
                            _settingsManager.Settings.DestinationsFilterVisible = newVisibility;
                            targetList = DestinationsFilterList;
                            textBoxGrid = DestinationsFilterTextBoxGrid;
                            collapsedGrid = DestinationsFilterCollapsedGrid;
                            break;
                        case "PlaylistsFilter":
                            newVisibility = !_settingsManager.Settings.PlaylistsFilterVisible;
                            _settingsManager.Settings.PlaylistsFilterVisible = newVisibility;
                            targetList = PlaylistsFilterList;
                            expandedGrid = PlaylistsFilterExpandedGrid;
                            collapsedGrid = PlaylistsFilterCollapsedGrid;
                            break;
                        case "VpbRatingFilter":
                            newVisibility = !_settingsManager.Settings.VpbRatingFilterVisible;
                            _settingsManager.Settings.VpbRatingFilterVisible = newVisibility;
                            targetList = VpbRatingFilterList;
                            expandedGrid = VpbRatingFilterExpandedGrid;
                            collapsedGrid = VpbRatingFilterCollapsedGrid;
                            break;
                        case "VpbTagFilter":
                            newVisibility = !_settingsManager.Settings.VpbTagFilterVisible;
                            _settingsManager.Settings.VpbTagFilterVisible = newVisibility;
                            targetList = VpbTagFilterList;
                            expandedGrid = VpbTagFilterExpandedGrid;
                            collapsedGrid = VpbTagFilterCollapsedGrid;
                            break;
                        case "VpbLookFilter":
                            newVisibility = !_settingsManager.Settings.VpbLookFilterVisible;
                            _settingsManager.Settings.VpbLookFilterVisible = newVisibility;
                            targetList = VpbLookFilterList;
                            expandedGrid = VpbLookFilterExpandedGrid;
                            collapsedGrid = VpbLookFilterCollapsedGrid;
                            break;
                        case "VpbHubCategoryFilter":
                            newVisibility = !_settingsManager.Settings.VpbHubCategoryFilterVisible;
                            _settingsManager.Settings.VpbHubCategoryFilterVisible = newVisibility;
                            targetList = VpbHubCategoryFilterList;
                            expandedGrid = VpbHubCategoryFilterExpandedGrid;
                            collapsedGrid = VpbHubCategoryFilterCollapsedGrid;
                            break;
                        case "VpbHubTagFilter":
                            newVisibility = !_settingsManager.Settings.VpbHubTagFilterVisible;
                            _settingsManager.Settings.VpbHubTagFilterVisible = newVisibility;
                            targetList = VpbHubTagFilterList;
                            expandedGrid = VpbHubTagFilterExpandedGrid;
                            collapsedGrid = VpbHubTagFilterCollapsedGrid;
                            break;
                    }
                    
                    // Update UI elements
                    if (targetList != null)
                    {
                        if (newVisibility)
                        {
                            // Show expanded state
                            targetList.Visibility = System.Windows.Visibility.Visible;
                            if (textBoxGrid != null) textBoxGrid.Visibility = System.Windows.Visibility.Visible;
                            if (expandedGrid != null) expandedGrid.Visibility = System.Windows.Visibility.Visible;
                            if (collapsedGrid != null) collapsedGrid.Visibility = System.Windows.Visibility.Collapsed;
                        }
                        else
                        {
                            // Show collapsed state
                            targetList.Visibility = System.Windows.Visibility.Collapsed;
                            if (textBoxGrid != null) textBoxGrid.Visibility = System.Windows.Visibility.Collapsed;
                            if (expandedGrid != null) expandedGrid.Visibility = System.Windows.Visibility.Collapsed;
                            if (collapsedGrid != null) collapsedGrid.Visibility = System.Windows.Visibility.Visible;
                        }
                    }
                }
                catch (Exception)
                {
                    // Ignore errors toggling filter visibility
                }
            }
        }

        #endregion

        #region Filter Move Handlers

        /// <summary>
        /// Handles moving a filter up in the order
        /// </summary>
        private void FilterMoveUp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string filterType)
            {
                MoveFilter(filterType, -1);
            }
        }

        /// <summary>
        /// Handles moving a filter down in the order
        /// </summary>
        private void FilterMoveDown_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string filterType)
            {
                MoveFilter(filterType, 1);
            }
        }

        /// <summary>
        /// Moves a filter up or down in the order
        /// </summary>
        private void MoveFilter(string filterType, int direction)
        {
            try
            {
                // Get the appropriate filter order list based on current content mode
                List<string> filterOrder = GetCurrentFilterOrder();
                if (filterOrder == null)
                    return;

                // Ensure filter exists in order (migration for old settings)
                if (!filterOrder.Contains(filterType))
                {
                    Debug.WriteLine($"[MoveFilter] Filter '{filterType}' not found in order, adding it");
                    filterOrder.Add(filterType);
                    SaveCurrentFilterOrder(filterOrder);
                }

                // Find current index
                int currentIndex = filterOrder.IndexOf(filterType);
                if (currentIndex == -1)
                {
                    Debug.WriteLine($"[MoveFilter] Filter '{filterType}' could not be found after migration attempt");
                    return;
                }

                // Calculate new index
                int newIndex = currentIndex + direction;
                if (newIndex < 0 || newIndex >= filterOrder.Count)
                {
                    Debug.WriteLine($"[MoveFilter] Cannot move filter '{filterType}' beyond bounds (index {currentIndex}, direction {direction})");
                    return; // Can't move beyond bounds
                }

                // Swap positions
                filterOrder.RemoveAt(currentIndex);
                filterOrder.Insert(newIndex, filterType);

                // Save the new order and refresh the UI
                SaveCurrentFilterOrder(filterOrder);
                RefreshFilterOrder();
                
                Debug.WriteLine($"[MoveFilter] Successfully moved filter '{filterType}' from index {currentIndex} to {newIndex}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MoveFilter] Error moving filter '{filterType}': {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the current filter order list based on content mode
        /// </summary>
        private List<string> GetCurrentFilterOrder()
        {
            switch (_currentContentMode)
            {
                case "Packages":
                    return _settingsManager.Settings.PackageFilterOrder;
                case "Scenes":
                    return _settingsManager.Settings.SceneFilterOrder;
                case "Presets":
                    return _settingsManager.Settings.PresetFilterOrder;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Saves the current filter order to settings
        /// </summary>
        private void SaveCurrentFilterOrder(List<string> filterOrder)
        {
            switch (_currentContentMode)
            {
                case "Packages":
                    _settingsManager.Settings.PackageFilterOrder = new List<string>(filterOrder);
                    break;
                case "Scenes":
                    _settingsManager.Settings.SceneFilterOrder = new List<string>(filterOrder);
                    break;
                case "Presets":
                    _settingsManager.Settings.PresetFilterOrder = new List<string>(filterOrder);
                    break;
            }
        }

        /// <summary>
        /// Refreshes the filter order in the UI
        /// </summary>
        private void RefreshFilterOrder()
        {
            try
            {
                // Get the filter container
                var filterContainer = GetCurrentFilterContainer();
                if (filterContainer == null)
                    return;

                // Get the current filter order
                var filterOrder = GetCurrentFilterOrder();
                if (filterOrder == null)
                    return;

                // Create a dictionary to store filter elements
                var filterElements = new Dictionary<string, StackPanel>();

                // Collect all filter StackPanels
                for (int i = filterContainer.Children.Count - 1; i >= 0; i--)
                {
                    if (filterContainer.Children[i] is StackPanel stackPanel)
                    {
                        string filterType = GetFilterTypeFromStackPanel(stackPanel);
                        if (!string.IsNullOrEmpty(filterType) && filterOrder.Contains(filterType))
                        {
                            filterElements[filterType] = stackPanel;
                            filterContainer.Children.RemoveAt(i);
                        }
                    }
                }

                // Re-add filters in the correct order
                foreach (string filterType in filterOrder)
                {
                    if (filterElements.ContainsKey(filterType))
                    {
                        filterContainer.Children.Add(filterElements[filterType]);
                    }
                    else
                    {
                        Debug.WriteLine($"[RefreshFilterOrder] Warning: Filter '{filterType}' in order list but not found in container");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[RefreshFilterOrder] Error refreshing filter order: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the current filter container based on content mode
        /// </summary>
        private StackPanel GetCurrentFilterContainer()
        {
            switch (_currentContentMode)
            {
                case "Packages":
                    return PackageFiltersContainer;
                case "Scenes":
                    return SceneFiltersContainer;
                case "Presets":
                    return PresetFiltersContainer;
                default:
                    return null;
            }
        }

        #endregion
        
        #region Download Button Handlers
        
        /// <summary>
        /// Updates the visibility of the download missing button
        /// </summary>
        private void UpdateDownloadMissingButtonVisibility()
        {
            try
            {
                if (DownloadMissingButton == null || DependenciesDataGrid == null)
                    return;
                
                // Check if any selected dependencies are missing
                var hasMissingDeps = DependenciesDataGrid.SelectedItems
                    .Cast<DependencyItem>()
                    .Any(d => d.Status == "Missing" || d.Status == "Unknown");
                
                DownloadMissingButton.Visibility = hasMissingDeps ? Visibility.Visible : Visibility.Collapsed;
                
                // Update counter badge
                UpdateDownloadCounter();
            }
            catch { }
        }
        
        /// <summary>
        /// Updates the download counter badge on the download button
        /// </summary>
        private void UpdateDownloadCounter()
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    int activeDownloads = _currentProgressWindow?.GetActiveDownloadCount() ?? 0;
                    
                    if (activeDownloads > 0)
                    {
                        DownloadCounterText.Text = activeDownloads.ToString();
                        DownloadCounterBadge.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        DownloadCounterBadge.Visibility = Visibility.Collapsed;
                    }
                });
            }
            catch { }
        }
        
        /// <summary>
        /// Handles the download missing button click
        /// Opens Package Downloads window with missing dependencies pre-filled
        /// </summary>
        private void DownloadMissingButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Get missing dependencies
                var missingDeps = Dependencies
                    .Where(d => d.Status == "Missing" || d.Status == "Unknown")
                    .Select(d => d.DisplayName)
                    .ToList();
                
                if (missingDeps.Count == 0)
                {
                    CustomMessageBox.Show(UiText.Get("NoMissingDependenciesFound"),
                        "No Missing Dependencies", MessageBoxButton.OK, MessageBoxImage.Information);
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
                
                // Append missing dependencies and auto-trigger search
                _packageDownloadsWindow.AppendPackageNames(missingDeps, autoSearch: true);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error opening downloads window: {ex.Message}", 
                    UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        #endregion
        
        #region Toolbar Button Handlers
        
        /// <summary>
        /// Updates the toolbar button text with counters
        /// </summary>
        private void UpdateToolbarButtons()
        {
            try
            {
                int selectedCount = PackageDataGrid?.SelectedItems.Count ?? 0;
                
                // Note: Fix Duplicates button is now handled in UpdatePackageButtonBar() to avoid animation conflicts
            }
            catch { }
        }
        
        /// <summary>
        /// Opens the Fix Duplicates window with ALL duplicates detected by the app
        /// </summary>
        private async void FixDuplicates_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                
                // Find ALL duplicate packages in the app (not just selected ones)
                var duplicatePackages = FindAllDuplicateInstances();
                
                
                if (duplicatePackages.Count == 0)
                {
                    DarkMessageBox.Show(UiText.Get("NoDuplicatesFoundInThePackageCollection"), UiText.Get("FixDuplicates"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                // Cancel any pending image loading operations
                _imageLoadingCts?.Cancel();
                _imageLoadingCts = new System.Threading.CancellationTokenSource();
                
                // Clear image preview grid
                PreviewImages.Clear();
                
                // Release file locks for all duplicate packages
                var packageNames = duplicatePackages.Select(p => p.Name).ToList();
                await _imageManager.ReleasePackagesAsync(packageNames);
                
                // Get folder paths
                string addonPackagesPath = Path.Combine(_selectedFolder, "AddonPackages");
                string allPackagesPath = RepositoryFolder;
                var externalDestinations = _settingsManager?.Settings?.MoveToDestinations;

                string offloadedVarsPath = null;
                if (_settingsManager?.Settings?.BrowserAssistIntegration == true)
                {
                    var path = Services.BrowserAssistService.GetOffloadedVarsFolder(_selectedFolder);
                    if (Directory.Exists(path)) offloadedVarsPath = path;
                }

                // Open the duplicate management window
                var duplicateWindow = new DuplicateManagementWindow(duplicatePackages, addonPackagesPath, allPackagesPath, externalDestinations,
                    baCleanupCallback: _packageFileManager != null ? _packageFileManager.CleanupBrowserAssistCacheIfOffloaded : null,
                    offloadedVarsPath: offloadedVarsPath,
                    releaseFileLocksCallback: ReleaseDuplicateFileLocksAsync)
                {
                    Owner = this
                };

                var result = duplicateWindow.ShowDialog();

                // If user fixed duplicates, refresh the package list
                if (result == true)
                    await HandleDuplicatesFixedAsync();
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Error opening duplicate management window: {ex.Message}", 
                    UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Fix only the selected duplicate packages
        /// </summary>
        private async Task FixSelectedDuplicates()
        {
            try
            {
                // Even when only one duplicate is selected, show every duplicate in the fixer
                var duplicatePackages = FindAllDuplicateInstances();
                
                if (duplicatePackages.Count == 0)
                {
                    DarkMessageBox.Show(UiText.Get("NoDuplicatesFoundInThePackageCollection"), UiText.Get("FixDuplicates"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                // Cancel any pending image loading operations
                _imageLoadingCts?.Cancel();
                _imageLoadingCts = new System.Threading.CancellationTokenSource();
                
                // Clear image preview grid
                PreviewImages.Clear();
                
                // Release file locks for all duplicate packages
                var packageNames = duplicatePackages.Select(p => p.Name).ToList();
                await _imageManager.ReleasePackagesAsync(packageNames);
                
                // Get folder paths
                string addonPackagesPath = Path.Combine(_selectedFolder, "AddonPackages");
                string allPackagesPath = RepositoryFolder;
                var externalDestinations = _settingsManager?.Settings?.MoveToDestinations;

                string offloadedVarsPath = null;
                if (_settingsManager?.Settings?.BrowserAssistIntegration == true)
                {
                    var path = Services.BrowserAssistService.GetOffloadedVarsFolder(_selectedFolder);
                    if (Directory.Exists(path)) offloadedVarsPath = path;
                }

                // Open the duplicate management window
                var duplicateWindow = new DuplicateManagementWindow(duplicatePackages, addonPackagesPath, allPackagesPath, externalDestinations,
                    baCleanupCallback: _packageFileManager != null ? _packageFileManager.CleanupBrowserAssistCacheIfOffloaded : null,
                    offloadedVarsPath: offloadedVarsPath,
                    releaseFileLocksCallback: ReleaseDuplicateFileLocksAsync)
                {
                    Owner = this
                };
                
                var result = duplicateWindow.ShowDialog();
                
                // If user fixed duplicates, refresh the package list
                if (result == true)
                    await HandleDuplicatesFixedAsync();
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Error opening duplicate management window: {ex.Message}", 
                    UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Find ALL duplicate package instances in the app
        /// </summary>
        private List<PackageItem> FindAllDuplicateInstances()
        {
            var duplicatePackages = new List<PackageItem>();
            
            
            // Find all packages marked as duplicates or with DuplicateLocationCount > 1
            foreach (var package in Packages)
            {
                if (package.IsDuplicate || package.DuplicateLocationCount > 1)
                {
                    duplicatePackages.Add(package);
                }
            }
            
            return duplicatePackages;
        }

        private async Task ReleaseDuplicateFileLocksAsync(IEnumerable<string> filePaths)
        {
            if (_imageManager == null || filePaths == null)
                return;

            await _imageManager.BatchCloseFileHandlesAsync(filePaths);
        }
        
        /// <summary>
        /// Formats a number with K suffix for counts over 1000
        /// </summary>
        private string FormatCountWithSuffix(int count)
        {
            if (count >= 1000)
            {
                double thousands = count / 1000.0;
                return $"{thousands:0.#}K";
            }
            return count.ToString();
        }
        
        // UpdateDatabaseButtonSuccess method removed - button no longer exists in UI
        // Database status is now shown in the PackageSearchWindow itself
        
        /// <summary>
        /// Callback invoked when a package is downloaded from the PackageSearchWindow
        /// Updates the main package list and dependencies
        /// </summary>
        private async void OnPackageDownloadedFromSearchWindow(string packageName, string filePath)
        {
            try
            {
                
                if (!System.IO.File.Exists(filePath))
                {
                    return;
                }
                
                // Parse metadata in background
                var metadata = await Task.Run(() => _packageManager?.ParseVarMetadataComplete(filePath));
                if (metadata == null)
                {
                    return;
                }
                
                
                // Set status to Loaded before adding to dictionary
                metadata.Status = "Loaded";
                metadata.FilePath = filePath;
                
                // Update UI on dispatcher thread
                await Dispatcher.InvokeAsync(async () =>
                {
                    try
                    {
                        // Preserve package selection before making changes
                        var selectedPackageNames = PreserveDataGridSelections();
                        var selectedDeps = PreserveDependenciesDataGridSelections();
                        _suppressSelectionEvents = true;
                        
                        // Update dependency status - try multiple matching strategies
                        var dep = Dependencies.FirstOrDefault(d => 
                            d.Name.Equals(packageName, StringComparison.OrdinalIgnoreCase) ||
                            d.DisplayName.Equals(packageName, StringComparison.OrdinalIgnoreCase) ||
                            d.DisplayName.Equals(metadata.PackageName, StringComparison.OrdinalIgnoreCase) ||
                            packageName.StartsWith(d.Name + ".", StringComparison.OrdinalIgnoreCase));
                        
                        if (dep != null)
                        {
                            dep.Status = "Available";
                        }
                        
                        // Check if package already exists in the Packages collection
                        var existingPackage = Packages.FirstOrDefault(p => 
                            p.Name.Equals(metadata.PackageName, StringComparison.OrdinalIgnoreCase));
                        
                        if (existingPackage != null)
                        {
                            existingPackage.Status = "Loaded";
                            existingPackage.FileSize = metadata.FileSize;
                    existingPackage.ModifiedDate = metadata.ModifiedDate;
                    existingPackage.IsDuplicate = metadata.IsDuplicate;
                            existingPackage.DuplicateLocationCount = metadata.DuplicateLocationCount;
                            existingPackage.DependencyCount = metadata.Dependencies?.Length ?? 0;
                            existingPackage.DependentsCount = 0; // Will be calculated on full refresh
                        }
                        else
                        {
                            var newPackage = new PackageItem
                            {
                                MetadataKey = metadata.PackageName,
                                Name = metadata.PackageName,
                                Status = "Loaded",
                                Creator = metadata.CreatorName ?? "Unknown",
                                DependencyCount = metadata.Dependencies?.Length ?? 0,
                                DependentsCount = 0, // Will be calculated on full refresh
                                FileSize = metadata.FileSize,
                                ModifiedDate = metadata.ModifiedDate,
                                IsLatestVersion = true,
                                IsDuplicate = metadata.IsDuplicate,
                                DuplicateLocationCount = metadata.DuplicateLocationCount
                            };
                            
                            Packages.Add(newPackage);
                        }
                        
                        // Refresh filter lists to include the new package
                        RefreshFilterLists();
                        
                        // Refresh the view so the package appears in the DataGrid
                        PackagesView?.Refresh();
                        
                        // Restore package selection after all UI updates
                        await Dispatcher.InvokeAsync(() =>
                        {
                            try
                            {
                                RestoreDataGridSelections(selectedPackageNames);
                                RefreshDependenciesDisplay();
                                RestoreDependenciesDataGridSelections(selectedDeps);
                            }
                            finally
                            {
                                _suppressSelectionEvents = false;
                            }
                        }, System.Windows.Threading.DispatcherPriority.Background);
                        
                        // Load preview images for the newly downloaded package
                        if (_packageManager != null && _imageManager != null && _imageManager.PreviewImageIndex.Count > 0)
                        {
                            // The preview images were indexed during ParseVarMetadataComplete
                            // Now load them into the ImageManager
                            await Task.Run(() => _imageManager.LoadExternalImageIndex(_imageManager.PreviewImageIndex.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)));
                        }
                        
                        // Recalculate update count after successful download
                        await RecalculateUpdateCountAsync();
                    }
                    catch { }
                });
            }
            catch { }
        }
        
        /// <summary>
        /// Updates the database and waits for completion
        /// </summary>
        /// <returns>True if update was successful, false otherwise</returns>
        private async Task<bool> UpdateDatabaseAndWait()
        {
            try
            {
                // Check if package downloader is initialized
                if (_packageDownloader == null)
                {
                    return false;
                }

                // Show progress message
                SetStatus(UiText.Get("UpdatingPackageDatabase"));
                
                // Load package list (this will trigger network permission check if needed)
                bool success = await LoadPackageDownloadListAsync();
                
                if (!success)
                {
                    SetStatus(UiText.Get("DatabaseUpdateFailed"));
                    return false;
                }
                
                // Check if packages were loaded
                int countAfter = _packageDownloader.GetPackageCount();
                if (countAfter > 0)
                {
                    SetStatus($"Database updated - {countAfter:N0} packages available");
                    return true;
                }
                else
                {
                    SetStatus(UiText.Get("DatabaseUpdateFailedNoPackagesLoaded"));
                    return false;
                }
            }
            catch
            {
                SetStatus(UiText.Get("DatabaseUpdateFailed"));
                return false;
            }
        }

        private async void DownloadMissingToolbar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Check if package downloader is initialized and database is loaded
                if (_packageDownloader == null || _packageDownloader.GetPackageCount() == 0)
                {
                    // Try to load offline database first if not already loaded
                    if (_packageDownloader != null && _packageDownloader.GetPackageCount() == 0)
                    {
                        await LoadPackageDownloadListAsync();
                    }
                    
                    // If still empty after offline load attempt, offer database update
                    if (_packageDownloader.GetPackageCount() == 0)
                    {
                        // Always grant network access and update database
                        bool updateDatabase = true;
                        
                        if (updateDatabase)
                        {
                            // Update database first
                            bool updateSuccess = await UpdateDatabaseAndWait();
                            
                            if (!updateSuccess || _packageDownloader.GetPackageCount() == 0)
                            {
                                CustomMessageBox.Show("Database update failed or no packages available. Please try again.",
                                    "Update Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                                return;
                            }
                        }
                        else if (_packageDownloader.GetPackageCount() == 0)
                        {
                            CustomMessageBox.Show("The package database is empty. Please update the database first.",
                                "Database Empty", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                    }
                }
                
                // Get all missing dependencies from the Dependencies table
                var missingDeps = Dependencies
                    .Where(d => d.Status == "Missing" || d.Status == "Unknown")
                    .Select(d => d.DisplayName)
                    .ToList();
                
                if (missingDeps.Count == 0)
                {
                    CustomMessageBox.Show(UiText.Get("NoMissingDependenciesFoundInTheCurrentView"),
                        UiText.Get("DownloadMissing"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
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
                
                // Append missing dependencies and auto-trigger search
                _packageDownloadsWindow.AppendPackageNames(missingDeps, autoSearch: true);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error downloading packages: {ex.Message}", 
                    UiText.Get("DownloadError"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Handles the Package Downloads toolbar button click
        /// Opens the unified Package Downloads window for searching and downloading missing packages
        /// This replaces both the old "下载缺失项" and "资源包搜索" functionality
        /// </summary>
        private async void PackageDownloadsToolbar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Check if a folder has been selected
                if (string.IsNullOrEmpty(_selectedFolder))
                {
                    CustomMessageBox.Show(
                        "Please select a VAM root folder first.\n\n" +
                        "Go to File -> Select Root Folder to choose your VAM installation directory.",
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

                // Check if package downloader is initialized and database is loaded
                if (_packageDownloader == null || _packageDownloader.GetPackageCount() == 0)
                {
                    // Try to load offline database first if not already loaded
                    if (_packageDownloader != null && _packageDownloader.GetPackageCount() == 0)
                    {
                        await LoadPackageDownloadListAsync();
                    }
                    
                    // If still empty after offline load attempt, offer database update
                    if (_packageDownloader.GetPackageCount() == 0)
                    {
                        // Always grant network access and update database
                        bool updateDatabase = true;
                        
                        if (updateDatabase)
                        {
                            // Update database first
                            bool updateSuccess = await UpdateDatabaseAndWait();
                            
                            if (!updateSuccess || _packageDownloader.GetPackageCount() == 0)
                            {
                                CustomMessageBox.Show("Database update failed or no packages available. Please try again.",
                                    "Update Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                                return;
                            }
                        }
                        else if (_packageDownloader.GetPackageCount() == 0)
                        {
                            CustomMessageBox.Show("The package database is empty. Please update the database first.",
                                "Database Empty", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                    }
                }

                // Get the AddonPackages folder path
                string addonPackagesFolder = System.IO.Path.Combine(_selectedFolder, "AddonPackages");
                
                if (!System.IO.Directory.Exists(addonPackagesFolder))
                {
                    CustomMessageBox.Show(
                        $"AddonPackages folder not found at:\n{addonPackagesFolder}\n\n" +
                        "Please ensure you have selected the correct VAM root folder.",
                        "Folder Not Found",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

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
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error opening Package Downloads window: {ex.Message}", 
                    UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Handles the Downloads toolbar button click
        /// Shows the download progress window
        /// </summary>
        private void ShowDownloadsToolbar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ShowDownloadWindow();
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error showing downloads window: {ex.Message}", 
                    UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Opens the Play VAM dropdown menu
        /// </summary>
        private void PlayVAMButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.ContextMenu != null)
            {
                button.ContextMenu.IsOpen = true;
            }
        }
        
        /// <summary>
        /// Opens the VaM Hub Browser window
        /// </summary>
        private void VamHubButton_Click(object sender, RoutedEventArgs e)
        {
            HubBrowser_Click(sender, e);
        }

        public void OpenVpbPatcher()
        {
            if (string.IsNullOrEmpty(_selectedFolder))
            {
                CustomMessageBox.Show(UiText.Get("PleaseSelectAVAMRootFolderFirst"),
                    UiText.Get("NoFolderSelected"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var window = new Windows.VpbManagerWindow(_selectedFolder, _settingsManager)
                {
                    Owner = this
                };

                window.ShowDialog();

                SetStatus(window.ChangedInstall ? "VPB updated" : "VPB window closed");
            }
            catch (Exception ex)
            {
                SetStatus($"VPB failed: {ex.Message}");
                CustomMessageBox.Show(
                    $"Could not open the VPB window:\n\n{ex.Message}",
                    "VPB Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                RefreshVpbToolbarChrome();
            }
        }

        private void VpbPatchButton_Click(object sender, RoutedEventArgs e)
        {
            OpenVpbPatcher();
        }

        private void SupportButton_Click(object sender, RoutedEventArgs e)
        {
            var supportWindow = new SupportWindow
            {
                Owner = this
            };
            supportWindow.ShowDialog();
        }
        
        /// <summary>
        /// Launches VirtAMate in Desktop mode
        /// </summary>
        private void LaunchDesktop_Click(object sender, RoutedEventArgs e)
        {
            LaunchVirtAMate(UiText.Get("Desktop2"), "-vrmode None");
        }
        
        /// <summary>
        /// Launches VirtAMate in VR mode
        /// </summary>
        private void LaunchVR_Click(object sender, RoutedEventArgs e)
        {
            LaunchVirtAMate("VR", "-vrmode OpenVR");
        }
        
        /// <summary>
        /// Launches VirtAMate with screen selector (Config mode)
        /// </summary>
        private void LaunchConfig_Click(object sender, RoutedEventArgs e)
        {
            LaunchVirtAMate("Config", "-show-screen-selector");
        }

        private void LaunchLogModeDesktop_Click(object sender, RoutedEventArgs e)
        {
            LaunchVirtAMate("Log Mode (Desktop)", "-vrmode None -logFile log.txt");
        }

        private void LaunchLogModeVR_Click(object sender, RoutedEventArgs e)
        {
            LaunchVirtAMate("Log Mode (VR)", "-vrmode OpenVR -logFile log.txt");
        }

        private void LaunchLogModeCustom_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(_selectedFolder))
                {
                    CustomMessageBox.Show(UiText.Get("PleaseSelectAVAMRootFolderFirst"),
                        UiText.Get("NoFolderSelected"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var batPath = Path.Combine(_selectedFolder, "VaM (Log Mode).bat");
                if (!File.Exists(batPath))
                {
                    CustomMessageBox.Show($"VaM (Log Mode).bat not found in:\n{_selectedFolder}\n\nExpected file:\n{batPath}",
                        "Log Mode Launcher Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var startInfo = new ProcessStartInfo
                {
                    FileName = batPath,
                    WorkingDirectory = _selectedFolder,
                    UseShellExecute = true,
                    CreateNoWindow = false
                };

                Process.Start(startInfo);
                SetStatus("Launched VirtAMate in Log Mode (Custom)");
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error launching VirtAMate (Log Mode - Custom):\n\n{ex.Message}",
                    "Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LaunchLogMode_Click(object sender, RoutedEventArgs e)
        {
            LaunchLogModeCustom_Click(sender, e);
        }
        
        /// <summary>
        /// Launches VirtAMate in a separate process with specified arguments
        /// </summary>
        private void LaunchVirtAMate(string modeName, string arguments)
        {
            try
            {
                if (string.IsNullOrEmpty(_selectedFolder))
                {
                    CustomMessageBox.Show(UiText.Get("PleaseSelectAVAMRootFolderFirst"),
                        UiText.Get("NoFolderSelected"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                // Look for VaM.exe in the selected folder
                string vamExePath = System.IO.Path.Combine(_selectedFolder, "VaM.exe");
                
                if (!System.IO.File.Exists(vamExePath))
                {
                    CustomMessageBox.Show($"VaM.exe not found in:\n{_selectedFolder}\n\nPlease ensure you've selected the correct VAM root folder.", 
                        "VaM Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                // Create process start info
                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = vamExePath,
                    Arguments = arguments,
                    WorkingDirectory = _selectedFolder,
                    UseShellExecute = true, // Launch as separate process
                    CreateNoWindow = false
                };
                
                // Launch VaM
                System.Diagnostics.Process.Start(startInfo);
                
                SetStatus($"Launched VirtAMate in {modeName} mode");
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error launching VirtAMate:\n\n{ex.Message}", 
                    "Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Handles the Refresh Packages button click in the filter panel
        /// Hold Shift for full refresh, otherwise uses incremental refresh
        /// </summary>
        private void RefreshPackagesButton_Click(object sender, RoutedEventArgs e)
        {
            // Hold Shift for full refresh, otherwise use incremental
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                SetStatus(UiText.Get("FullRefreshRequested"));
                RefreshPackages();
            }
            else
            {
                RefreshPackages();
            }
        }
        
        private void ScrollHereArea_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (FilterScrollViewer != null)
            {
                double scrollAmount = e.Delta > 0 ? -50 : 50;
                FilterScrollViewer.ScrollToVerticalOffset(FilterScrollViewer.VerticalOffset + scrollAmount);
                e.Handled = true;
            }
        }
        
        #region Scene Filter Event Handlers
        
        /// <summary>
        /// Handles scene type filter list selection changed
        /// </summary>
        private void SceneTypeFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SceneTypeFilterList == null || ScenesView == null)
                return;

            try
            {
                var selectedItems = SceneTypeFilterList.SelectedItems;
                
                if (selectedItems.Count == 0)
                {
                    // No selection - show all scenes
                    ScenesView.Filter = null;
                }
                else
                {
                    // Extract scene types from selected items (remove count suffix)
                    var selectedTypes = new HashSet<string>();
                    foreach (var item in selectedItems)
                    {
                        var text = item.ToString();
                        // Extract type name from "Type (count)" format
                        var typeMatch = System.Text.RegularExpressions.Regex.Match(text, @"^(.+?)\s+\(\d+\)$");
                        if (typeMatch.Success)
                        {
                            selectedTypes.Add(typeMatch.Groups[1].Value);
                        }
                    }
                    
                    // Apply filter
                    ScenesView.Filter = obj =>
                    {
                        if (obj is SceneItem scene)
                        {
                            return selectedTypes.Contains(scene.SceneType);
                        }
                        return true;
                    };
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error filtering by scene type: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Handles scene creator filter list selection changed
        /// </summary>
        private void SceneCreatorFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SceneCreatorFilterList == null || ScenesView == null)
                return;

            try
            {
                var selectedItems = SceneCreatorFilterList.SelectedItems;
                
                if (selectedItems.Count == 0)
                {
                    // No selection - show all scenes
                    ScenesView.Filter = null;
                }
                else
                {
                    // Extract creators from selected items (remove count suffix)
                    var selectedCreators = new HashSet<string>();
                    foreach (var item in selectedItems)
                    {
                        var text = item.ToString();
                        // Extract creator name from "Creator (count)" format
                        var creatorMatch = System.Text.RegularExpressions.Regex.Match(text, @"^(.+?)\s+\(\d+\)$");
                        if (creatorMatch.Success)
                        {
                            selectedCreators.Add(creatorMatch.Groups[1].Value);
                        }
                    }
                    
                    // Apply filter
                    ScenesView.Filter = obj =>
                    {
                        if (obj is SceneItem scene)
                        {
                            return selectedCreators.Contains(scene.Creator);
                        }
                        return true;
                    };
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error filtering by scene creator: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Handles scene source filter list selection changed
        /// </summary>
        private void SceneSourceFilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SceneSourceFilterList == null || ScenesView == null)
                return;

            try
            {
                var selectedItems = SceneSourceFilterList.SelectedItems;
                
                if (selectedItems.Count == 0)
                {
                    // No selection - show all scenes
                    ScenesView.Filter = null;
                }
                else
                {
                    // Extract sources from selected items (remove count suffix and emoji)
                    var selectedSources = new HashSet<string>();
                    foreach (var item in selectedItems)
                    {
                        var text = item.ToString();
                        // Extract source from "✗ Local (count)" or "📦 VAR (count)" format
                        var sourceMatch = System.Text.RegularExpressions.Regex.Match(text, @"[🁰Ÿ“¦]\s+(\w+)\s+\(\d+\)");
                        if (sourceMatch.Success)
                        {
                            selectedSources.Add(sourceMatch.Groups[1].Value);
                        }
                    }
                    
                    // Apply filter
                    ScenesView.Filter = obj =>
                    {
                        if (obj is SceneItem scene)
                        {
                            return selectedSources.Contains(scene.Source);
                        }
                        return true;
                    };
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error filtering by scene source: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Handles scene type sort button click
        /// </summary>
        private void SceneTypeSortButton_Click(object sender, RoutedEventArgs e)
        {
            if (SceneTypeFilterList == null)
                return;

            try
            {
                // Get current items
                var items = SceneTypeFilterList.Items.Cast<string>().ToList();
                
                // Toggle sort order (ascending/descending)
                // For simplicity, we'll just reverse the list
                items.Reverse();
                
                // Repopulate the list
                SceneTypeFilterList.Items.Clear();
                foreach (var item in items)
                {
                    SceneTypeFilterList.Items.Add(item);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error sorting scene type filter: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Handles scene creator sort button click
        /// </summary>
        private void SceneCreatorSortButton_Click(object sender, RoutedEventArgs e)
        {
            if (SceneCreatorFilterList == null)
                return;

            try
            {
                // Get current items
                var items = SceneCreatorFilterList.Items.Cast<string>().ToList();
                
                // Toggle sort order (ascending/descending)
                // For simplicity, we'll just reverse the list
                items.Reverse();
                
                // Repopulate the list
                SceneCreatorFilterList.Items.Clear();
                foreach (var item in items)
                {
                    SceneCreatorFilterList.Items.Add(item);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error sorting scene creator filter: {ex.Message}");
            }
        }
        
        #endregion
        
        #endregion
        
        #region Package Context Menu
        
        private void ShowDependencyGraph_Click(object sender, RoutedEventArgs e)
        {
            var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>().ToList();
            if (selectedPackages == null || selectedPackages.Count == 0)
            {
                DarkMessageBox.Show(UiText.Get("PleaseSelectAPackageToViewItsDependency"), UiText.Get("NoPackageSelected"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            
            // Use the first selected package
            var packageItem = selectedPackages[0];
            _packageManager.PackageMetadata.TryGetValue(packageItem.MetadataKey, out var metadata);
            
            if (metadata == null)
            {
                DarkMessageBox.Show("Could not load package metadata.", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            
            var graphWindow = new Windows.DependencyGraphWindow(_packageManager, _packageFileManager, _imageManager, metadata)
            {
                Owner = this
            };
            graphWindow.Show();
        }
        
        private void OpenInExplorer_Click(object sender, RoutedEventArgs e)
        {
            var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>().ToList();
            if (selectedPackages == null || selectedPackages.Count == 0)
                return;
            
            var packageItem = selectedPackages[0];
            _packageManager.PackageMetadata.TryGetValue(packageItem.MetadataKey, out var metadata);
            
            if (metadata != null && !string.IsNullOrEmpty(metadata.FilePath) && File.Exists(metadata.FilePath))
            {
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{metadata.FilePath}\"");
            }
        }
        
        private void CopyPackageName_Click(object sender, RoutedEventArgs e)
        {
            var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>().ToList();
            if (selectedPackages == null || selectedPackages.Count == 0)
                return;
            
            var names = selectedPackages.Select(p => p.DisplayName);
            var text = string.Join(Environment.NewLine, names);
            
            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine((UiText.IsChinese ? $"复制到剪贴板失败 {ex.Message}" : $"Failed to copy to clipboard: {ex.Message}"));
            }
        }
        
        private void ShowDependencyGraphDeps_Click(object sender, RoutedEventArgs e)
        {
            var selectedDeps = DependenciesDataGrid?.SelectedItems?.Cast<DependencyItem>().ToList();
            if (selectedDeps == null || selectedDeps.Count == 0)
                return;
            
            // Only handle single selection
            if (selectedDeps.Count != 1)
            {
                DarkMessageBox.Show("Please select only one dependency to view its dependency graph.", "Multiple Selection",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            
            var depItem = selectedDeps[0];
            
            // Strip .latest if present
            string depName = depItem.Name;
            if (depName.EndsWith(".latest", StringComparison.OrdinalIgnoreCase))
            {
                depName = depName.Substring(0, depName.Length - 7);
            }
            
            // Find the package metadata by searching for matching base name with version
            VarMetadata metadata = null;
            
            // Search for keys that start with depName followed by a dot (for version)
            var matchingKeys = _packageManager?.PackageMetadata?.Keys
                .Where(k => k.StartsWith(depName + ".", StringComparison.OrdinalIgnoreCase))
                .ToList() ?? new List<string>();
            
            if (matchingKeys.Count > 0)
            {
                // Get the first matching key
                var key = matchingKeys.FirstOrDefault();
                if (key != null && _packageManager.PackageMetadata.TryGetValue(key, out metadata))
                {
                    // Found it
                }
            }
            
            if (metadata != null)
            {
                var graphWindow = new Windows.DependencyGraphWindow(_packageManager, _packageFileManager, _imageManager, metadata)
                {
                    Owner = this
                };
                graphWindow.Show();
            }
        }
        
        private void OpenInExplorerDeps_Click(object sender, RoutedEventArgs e)
        {
            var selectedDeps = DependenciesDataGrid?.SelectedItems?.Cast<DependencyItem>().ToList();
            if (selectedDeps == null || selectedDeps.Count == 0)
                return;
            
            // Only handle single selection
            if (selectedDeps.Count != 1)
            {
                DarkMessageBox.Show("Please select only one dependency to open in Explorer.", "Multiple Selection",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            
            var depItem = selectedDeps[0];
            
            // Strip .latest if present
            string depName = depItem.Name;
            if (depName.EndsWith(".latest", StringComparison.OrdinalIgnoreCase))
            {
                depName = depName.Substring(0, depName.Length - 7);
            }
            
            // Find the package metadata by searching for matching base name with version
            VarMetadata metadata = null;
            
            // Search for keys that start with depName followed by a dot (for version)
            var matchingKeys = _packageManager?.PackageMetadata?.Keys
                .Where(k => k.StartsWith(depName + ".", StringComparison.OrdinalIgnoreCase))
                .ToList() ?? new List<string>();
            
            if (matchingKeys.Count > 0)
            {
                // Get the first matching key
                var key = matchingKeys.FirstOrDefault();
                if (key != null && _packageManager.PackageMetadata.TryGetValue(key, out metadata))
                {
                    // Found it
                }
            }
            
            if (metadata != null && !string.IsNullOrEmpty(metadata.FilePath))
            {
                string folderPath = Path.GetDirectoryName(metadata.FilePath);
                if (!string.IsNullOrEmpty(folderPath) && Directory.Exists(folderPath))
                {
                    System.Diagnostics.Process.Start("explorer.exe", $"/select, \"{metadata.FilePath}\"");
                }
            }
        }
        
        private void CopyPackageNameDeps_Click(object sender, RoutedEventArgs e)
        {
            var selectedDeps = DependenciesDataGrid?.SelectedItems?.Cast<DependencyItem>().ToList();
            if (selectedDeps == null || selectedDeps.Count == 0)
                return;
            
            var names = new List<string>();
            
            foreach (var depItem in selectedDeps)
            {
                // Strip .latest if present
                string depName = depItem.Name;
                if (depName.EndsWith(".latest", StringComparison.OrdinalIgnoreCase))
                {
                    depName = depName.Substring(0, depName.Length - 7);
                }
                
                // Find the package metadata to get the version
                VarMetadata metadata = null;
                
                // Search for keys that start with depName followed by a dot (for version)
                var matchingKeys = _packageManager?.PackageMetadata?.Keys
                    .Where(k => k.StartsWith(depName + ".", StringComparison.OrdinalIgnoreCase))
                    .ToList() ?? new List<string>();
                
                if (matchingKeys.Count > 0)
                {
                    // Get the first matching key
                    var key = matchingKeys.FirstOrDefault();
                    if (key != null && _packageManager.PackageMetadata.TryGetValue(key, out metadata))
                    {
                        // Found it - use the metadata to get the version
                        if (metadata != null && metadata.Version > 0)
                        {
                            names.Add($"{depName}.{metadata.Version}");
                        }
                        else
                        {
                            // Fallback if version is not available
                            names.Add(depName);
                        }
                    }
                    else
                    {
                        // Couldn't get metadata, use base name
                        names.Add(depName);
                    }
                }
                else
                {
                    // No matching metadata found, use base name
                    names.Add(depName);
                }
            }
            
            var text = string.Join(Environment.NewLine, names);
            
            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine((UiText.IsChinese ? $"复制到剪贴板失败 {ex.Message}" : $"Failed to copy to clipboard: {ex.Message}"));
            }
        }

        private async void DiscardSelectedScenes_Click(object sender, RoutedEventArgs e)
        {
            var selectedScenes = ScenesDataGrid?.SelectedItems?.Cast<SceneItem>().ToList();
            if (selectedScenes == null || selectedScenes.Count == 0)
                return;

            try
            {
                string gameRoot = _settingsManager?.Settings?.SelectedFolder;
                if (string.IsNullOrEmpty(gameRoot))
                {
                    DarkMessageBox.Show("No game folder selected.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string discardedFolder = DiscardPaths.EnsureDiscardFolder(gameRoot, DiscardKind.Scene);
                if (string.IsNullOrEmpty(discardedFolder))
                {
                    DarkMessageBox.Show($"Could not create the {DiscardPaths.DeletedScenes} folder.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                int successCount = 0;
                int failureCount = 0;
                var failedScenes = new List<string>();
                
                foreach (var sceneItem in selectedScenes)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(sceneItem.FilePath) && File.Exists(sceneItem.FilePath))
                        {
                            string originalPath = sceneItem.FilePath;
                            string fileName = Path.GetFileName(sceneItem.FilePath);
                            string destinationPath = DiscardPaths.PickUniqueDestinationPath(discardedFolder, fileName);
                            
                            var (fileMoved, moveError) = await TryDiscardFileMoveAsync(sceneItem.FilePath, destinationPath);
                            
                            if (fileMoved)
                            {
                                successCount++;
                            }
                            else
                            {
                                failureCount++;
                                failedScenes.Add(string.IsNullOrEmpty(moveError)
                                    ? sceneItem.DisplayName
                                    : $"{sceneItem.DisplayName}: {moveError}");
                            }
                        }
                        else
                        {
                            failureCount++;
                            failedScenes.Add($"{sceneItem.DisplayName}: Source file not found");
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error discarding scene {sceneItem.DisplayName}: {ex.Message}");
                        failureCount++;
                        failedScenes.Add($"{sceneItem.DisplayName}: {ex.Message}");
                    }
                }
                
                // Show error message only if there were failures
                if (failureCount > 0)
                {
                    DarkMessageBox.Show($"Failed to discard {failureCount} scene(s):\n\n{string.Join("\n", failedScenes)}",
                        "Discard Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                
                // Remove successfully discarded scenes from the UI
                if (successCount > 0)
                {
                    var scenesToRemove = selectedScenes.Where(s => 
                        string.IsNullOrEmpty(s.FilePath) || !File.Exists(s.FilePath)
                    ).ToList();
                    
                    foreach (var scene in scenesToRemove)
                    {
                        Scenes.Remove(scene);
                    }

                }
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Error during discard operation: {ex.Message}", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"Discard operation error: {ex}");
            }
        }
        
        private async void DiscardSelectedCustomAtoms_Click(object sender, RoutedEventArgs e)
        {
            var selectedCustomAtoms = CustomAtomDataGrid?.SelectedItems?.Cast<CustomAtomItem>().ToList();
            if (selectedCustomAtoms == null || selectedCustomAtoms.Count == 0)
                return;

            try
            {
                string gameRoot = _settingsManager?.Settings?.SelectedFolder;
                if (string.IsNullOrEmpty(gameRoot))
                {
                    DarkMessageBox.Show("No game folder selected.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string discardedFolder = DiscardPaths.EnsureDiscardFolder(gameRoot, DiscardKind.Preset);
                if (string.IsNullOrEmpty(discardedFolder))
                {
                    DarkMessageBox.Show($"Could not create the {DiscardPaths.DeletedPresets} folder.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                int successCount = 0;
                int failureCount = 0;
                var failedCustomAtoms = new List<string>();
                
                foreach (var customAtomItem in selectedCustomAtoms)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(customAtomItem.FilePath) && File.Exists(customAtomItem.FilePath))
                        {
                            string originalPath = customAtomItem.FilePath;
                            string fileName = Path.GetFileName(customAtomItem.FilePath);
                            string destinationPath = DiscardPaths.PickUniqueDestinationPath(discardedFolder, fileName);
                            
                            var (fileMoved, moveError) = await TryDiscardFileMoveAsync(customAtomItem.FilePath, destinationPath);
                            
                            if (fileMoved)
                            {
                                successCount++;
                            }
                            else
                            {
                                failureCount++;
                                failedCustomAtoms.Add(string.IsNullOrEmpty(moveError)
                                    ? customAtomItem.DisplayName
                                    : $"{customAtomItem.DisplayName}: {moveError}");
                            }
                        }
                        else
                        {
                            failureCount++;
                            failedCustomAtoms.Add($"{customAtomItem.DisplayName}: Source file not found");
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error discarding custom atom {customAtomItem.DisplayName}: {ex.Message}");
                        failureCount++;
                        failedCustomAtoms.Add($"{customAtomItem.DisplayName}: {ex.Message}");
                    }
                }
                
                // Remove successfully discarded custom atoms from the UI
                if (successCount > 0)
                {
                    var customAtomsToRemove = selectedCustomAtoms.Where(c => 
                        string.IsNullOrEmpty(c.FilePath) || !File.Exists(c.FilePath)
                    ).ToList();
                    
                    foreach (var customAtom in customAtomsToRemove)
                    {
                        CustomAtomItems.Remove(customAtom);
                    }

                }
                
                // Show error message only if there were failures
                if (failureCount > 0)
                {
                    DarkMessageBox.Show($"Failed to discard {failureCount} custom atom(s):\n\n{string.Join("\n", failedCustomAtoms)}",
                        "Discard Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Error during discard operation: {ex.Message}", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"Discard operation error: {ex}");
            }
        }
        
        /// <summary>Discard-folder move with the same handle-release/retry as Move To. Bare File.Move fails in Release when ZipArchive pools still hold the .var open.</summary>
        private async Task<(bool success, string error)> TryDiscardFileMoveAsync(string sourcePath, string destinationPath)
        {
            string lastError = null;
            const int maxAttempts = 5;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    if (_imageManager != null)
                        await _imageManager.CloseFileHandlesAsync(sourcePath);

                    try
                    {
                        FileAccessController.Instance.InvalidateFile(sourcePath);
                    }
                    catch
                    {
                    }

                    SymlinkSafeFileSystem.MoveFileSafe(sourcePath, destinationPath);
                    return (true, null);
                }
                catch (IOException ex) when (attempt < maxAttempts)
                {
                    lastError = ex.Message;
                    System.Diagnostics.Debug.WriteLine($"Discard move locked '{sourcePath}', retry {attempt}/{maxAttempts}: {ex.Message}");
                    await Task.Delay(150 * attempt);
                }
                catch (UnauthorizedAccessException ex) when (attempt < maxAttempts)
                {
                    lastError = ex.Message;
                    await Task.Delay(150 * attempt);
                }
                catch (Exception ex)
                {
                    return (false, DescribeFileOperationError(sourcePath, ex.Message));
                }
            }

            return (false, DescribeFileOperationError(sourcePath, lastError ?? "Move failed"));
        }

        /// <summary>Append locking process names to a failed file-operation message so "used by another process" names the process.</summary>
        private static string DescribeFileOperationError(string filePath, string error)
        {
            try
            {
                var holders = FileLockInspector.DescribeLockingProcesses(filePath);
                if (!string.IsNullOrEmpty(holders))
                    return $"{error} (locked by {holders})";
            }
            catch
            {
            }

            return error;
        }

        private async void DiscardSelected_Click(object sender, RoutedEventArgs e)
        {
            var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>().ToList();
            if (selectedPackages == null || selectedPackages.Count == 0)
                return;

            try
            {
                string gameRoot = _settingsManager?.Settings?.SelectedFolder;
                if (string.IsNullOrEmpty(gameRoot))
                {
                    DarkMessageBox.Show("No game folder selected.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string discardedFolder = DiscardPaths.EnsureDiscardFolder(gameRoot, DiscardKind.Package);
                if (string.IsNullOrEmpty(discardedFolder))
                {
                    DarkMessageBox.Show($"Could not create the {DiscardPaths.DeletedPackages} folder.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Same pre-move release as Move To — required in Release/published where archive pools stay open longer
                _imageLoadingCts?.Cancel();
                _imageLoadingCts = new CancellationTokenSource();
                PreviewImages.Clear();

                var packagesToRelease = selectedPackages
                    .Select(p =>
                    {
                        if (_packageManager?.PackageMetadata?.TryGetValue(p.MetadataKey, out var m) == true
                            && !string.IsNullOrEmpty(m?.FilePath))
                        {
                            return Path.GetFileNameWithoutExtension(m.FilePath);
                        }
                        return p.Name;
                    })
                    .Where(n => !string.IsNullOrEmpty(n))
                    .ToList();

                if (_imageManager != null)
                    await _imageManager.ReleasePackagesAsync(packagesToRelease);
                
                int successCount = 0;
                int failureCount = 0;
                var failedPackages = new List<string>();
                var discardedPackages = new List<PackageItem>();
                
                foreach (var packageItem in selectedPackages)
                {
                    try
                    {
                        VarMetadata metadata = null;
                        _packageManager?.PackageMetadata?.TryGetValue(packageItem.MetadataKey, out metadata);
                        var sourceFilePath = ResolvePackageFilePath(packageItem, metadata);

                        if (!string.IsNullOrEmpty(sourceFilePath) && File.Exists(sourceFilePath))
                        {
                            string fileName = Path.GetFileName(sourceFilePath);
                            string destinationPath = DiscardPaths.PickUniqueDestinationPath(discardedFolder, fileName);

                            var (fileMoved, moveError) = await TryDiscardFileMoveAsync(sourceFilePath, destinationPath);
                            
                            if (fileMoved)
                            {
                                successCount++;
                                discardedPackages.Add(packageItem);
                            }
                            else
                            {
                                failureCount++;
                                failedPackages.Add(string.IsNullOrEmpty(moveError)
                                    ? packageItem.DisplayName
                                    : $"{packageItem.DisplayName}: {moveError}");
                            }
                        }
                        else
                        {
                            failureCount++;
                            failedPackages.Add($"{packageItem.DisplayName}: Source file not found");
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error discarding package {packageItem.DisplayName}: {ex.Message}");
                        failureCount++;
                        failedPackages.Add($"{packageItem.DisplayName}: {ex.Message}");
                    }
                }
                
                // Remove successfully discarded packages from the UI
                foreach (var package in discardedPackages)
                {
                    Packages.Remove(package);
                }

                if (successCount > 0)
                {
                }
                
                // Show error message only if there were failures
                if (failureCount > 0)
                {
                    DarkMessageBox.Show($"Failed to discard {failureCount} package(s):\n\n{string.Join("\n", failedPackages)}",
                        "Discard Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Error during discard operation: {ex.Message}", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"Discard operation error: {ex}");
            }
        }

        /// <summary>Active tab → discard kind: Scenes, Presets/Custom, or Packages.</summary>
        private DiscardKind GetDiscardKindForCurrentMode()
        {
            switch (_currentContentMode)
            {
                case "Scenes":
                    return DiscardKind.Scene;
                case "Presets":
                case "Custom":
                    return DiscardKind.Preset;
                default:
                    return DiscardKind.Package;
            }
        }

        private void OpenDiscardLocation_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string gameRoot = _settingsManager?.Settings?.SelectedFolder;
                if (string.IsNullOrEmpty(gameRoot))
                {
                    DarkMessageBox.Show("No game folder selected.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                string discardedFolder = DiscardPaths.ResolveFolderToOpen(gameRoot, GetDiscardKindForCurrentMode());
                if (string.IsNullOrEmpty(discardedFolder))
                {
                    DarkMessageBox.Show("Could not resolve the discard folder.", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{discardedFolder}\"",
                    UseShellExecute = true
                };
                System.Diagnostics.Process.Start(psi);
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Error opening discard location: {ex.Message}", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"Error opening discard location: {ex}");
            }
        }
        
        #endregion

        #region Move To Operations

        private void ConfigureMoveToDestinations_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Store old destination names before opening the dialog
                var oldDestinations = _settingsManager?.Settings?.MoveToDestinations?
                    .ToDictionary(d => d.Name, d => d, StringComparer.OrdinalIgnoreCase) 
                    ?? new Dictionary<string, MoveToDestination>(StringComparer.OrdinalIgnoreCase);

                var window = new Windows.MoveToDestinationsWindow(_settingsManager)
                {
                    Owner = this
                };
                
                if (window.ShowDialog() == true)
                {
                    // Settings were saved - update external packages live
                    var newDestinations = _settingsManager?.Settings?.MoveToDestinations?
                        .ToDictionary(d => d.Name, d => d, StringComparer.OrdinalIgnoreCase)
                        ?? new Dictionary<string, MoveToDestination>(StringComparer.OrdinalIgnoreCase);
                    
                    UpdateExternalPackagesFromDestinationSettings(oldDestinations, newDestinations);

                    // If the change affects scanning (e.g., new path or new destination), rescan so
                    // existing .var files in external folders are detected immediately.
                    if (HasExternalScanRelevantChanges(oldDestinations, newDestinations) &&
                        !string.IsNullOrEmpty(_selectedFolder) &&
                        Directory.Exists(_selectedFolder))
                    {
                        RefreshPackages();
                    }
                }
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Error opening destinations configuration: {ex.Message}", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"ConfigureMoveToDestinations error: {ex}");
            }
        }

        private static bool HasExternalScanRelevantChanges(
            Dictionary<string, MoveToDestination> oldDestinations,
            Dictionary<string, MoveToDestination> newDestinations)
        {
            oldDestinations ??= new Dictionary<string, MoveToDestination>(StringComparer.OrdinalIgnoreCase);
            newDestinations ??= new Dictionary<string, MoveToDestination>(StringComparer.OrdinalIgnoreCase);

            if (oldDestinations.Count != newDestinations.Count)
                return true;

            // Scanning depends on destination Path + validity; name/color/visibility changes do not require a rescan.
            foreach (var (name, newDest) in newDestinations)
            {
                if (!oldDestinations.TryGetValue(name, out var oldDest))
                    return true;

                var oldPath = oldDest?.Path ?? "";
                var newPath = newDest?.Path ?? "";
                if (!string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase))
                    return true;

                var oldValid = oldDest?.IsValid() == true;
                var newValid = newDest?.IsValid() == true;
                if (oldValid != newValid)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Updates external packages in the UI based on current destination settings.
        /// This handles color changes, ShowInMainTable visibility changes, and destination renames.
        /// </summary>
        private void UpdateExternalPackagesFromDestinationSettings(Dictionary<string, MoveToDestination> oldDestinations = null, Dictionary<string, MoveToDestination> newDestinations = null)
        {
            if (_packageManager?.PackageMetadata == null || _settingsManager?.Settings?.MoveToDestinations == null)
                return;

            var destinations = _settingsManager.Settings.MoveToDestinations;
            var destLookup = destinations.ToDictionary(d => d.Name, d => d, StringComparer.OrdinalIgnoreCase);

            // Detect destination renames by matching paths
            var renamedDestinations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (oldDestinations != null && newDestinations != null)
            {
                // Find old destinations that no longer exist by name but have matching paths
                foreach (var oldDest in oldDestinations.Values)
                {
                    var matchingNewDest = newDestinations.Values.FirstOrDefault(d => 
                        d.Path.Equals(oldDest.Path, StringComparison.OrdinalIgnoreCase) &&
                        !d.Name.Equals(oldDest.Name, StringComparison.OrdinalIgnoreCase));
                    
                    if (matchingNewDest != null)
                    {
                        renamedDestinations[oldDest.Name] = matchingNewDest.Name;
                    }
                }
            }

            // Update metadata for ALL external packages (even hidden ones, so color is ready when shown)
            foreach (var kvp in _packageManager.PackageMetadata)
            {
                var metadata = kvp.Value;
                if (!metadata.IsExternal || string.IsNullOrEmpty(metadata.ExternalDestinationName))
                    continue;

                // Handle destination rename
                if (renamedDestinations.TryGetValue(metadata.ExternalDestinationName, out var newName))
                {
                    metadata.ExternalDestinationName = newName;
                }

                // Update color based on current destination name
                if (destLookup.TryGetValue(metadata.ExternalDestinationName, out var dest))
                {
                    metadata.ExternalDestinationColorHex = dest.StatusColor ?? "#808080";
                }
            }

            // Update colors for currently visible PackageItems
            foreach (var package in Packages)
            {
                if (!package.IsExternal || string.IsNullOrEmpty(package.ExternalDestinationName))
                    continue;

                // Handle destination rename
                if (renamedDestinations.TryGetValue(package.ExternalDestinationName, out var newName))
                {
                    package.ExternalDestinationName = newName;
                }

                // Update color based on current destination name
                if (destLookup.TryGetValue(package.ExternalDestinationName, out var dest))
                {
                    package.ExternalDestinationColorHex = dest.StatusColor ?? "#808080";
                }
            }

            // Clear the package item cache to force recreation with new visibility settings
            _packageItemCache.Clear();
            
            // Trigger a full UI refresh which will apply the ShowInMainTable filter and update filter list
            _ = UpdatePackageListAsync();
        }

        private void PackageContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            // Hide dependency graph and open in explorer when more than 1 package is selected
            // Keep discard location visible for all selections
            var selectedCount = PackageDataGrid?.SelectedItems?.Count ?? 0;
            
            if (sender is ContextMenu contextMenu)
            {
                // Get menu items from the context menu's items collection
                MenuItem showDependencyItem = null;
                MenuItem openInExplorerItem = null;
                MenuItem filterByCreatorItem = null;
                MenuItem launchSceneInVamMenuItem = null;
                MenuItem moveToMenuItem = null;
                MenuItem addToPlaylistMenuItem = null;
                MenuItem loadContextMenuItem = null;
                MenuItem unloadContextMenuItem = null;
                MenuItem fixDuplicatesContextMenuItem = null;
                
                foreach (var item in contextMenu.Items)
                {
                    if (item is MenuItem menuItem)
                    {
                        if (menuItem.Name == "LoadContextMenuItem")
                            loadContextMenuItem = menuItem;
                        else if (menuItem.Name == "UnloadContextMenuItem")
                            unloadContextMenuItem = menuItem;
                        else if (menuItem.Name == "FixDuplicatesContextMenuItem")
                            fixDuplicatesContextMenuItem = menuItem;
                        else if (menuItem.Name == "ShowDependencyGraphAction")
                            showDependencyItem = menuItem;
                        else if (menuItem.Name == "OpenInExplorerAction")
                            openInExplorerItem = menuItem;
                        else if (menuItem.Name == "FilterByCreatorAction")
                            filterByCreatorItem = menuItem;
                        else if (menuItem.Name == "LaunchSceneInVamMenuItem")
                            launchSceneInVamMenuItem = menuItem;
                        else if (menuItem.Name == "MoveToMenuItem")
                            moveToMenuItem = menuItem;
                        else if (menuItem.Name == "AddToPlaylistMenuItem")
                            addToPlaylistMenuItem = menuItem;
                    }
                }
                
                if (showDependencyItem != null)
                    showDependencyItem.Visibility = selectedCount == 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                
                if (openInExplorerItem != null)
                    openInExplorerItem.Visibility = selectedCount == 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

                if (filterByCreatorItem != null)
                    filterByCreatorItem.Visibility = selectedCount == 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

                // Handle Load/Unload/Fix Duplicates context menu items
                if (_currentContentMode == "Scenes" || _currentContentMode == "Presets" || _currentContentMode == "Custom")
                {
                    if (loadContextMenuItem != null) loadContextMenuItem.Visibility = Visibility.Collapsed;
                    if (unloadContextMenuItem != null) unloadContextMenuItem.Visibility = Visibility.Collapsed;
                    if (fixDuplicatesContextMenuItem != null) fixDuplicatesContextMenuItem.Visibility = Visibility.Collapsed;
                }
                else
                {
                    var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>()?.ToList() ?? new List<PackageItem>();
                    if (selectedPackages.Count == 0)
                    {
                        if (loadContextMenuItem != null) loadContextMenuItem.Visibility = Visibility.Collapsed;
                        if (unloadContextMenuItem != null) unloadContextMenuItem.Visibility = Visibility.Collapsed;
                        if (fixDuplicatesContextMenuItem != null) fixDuplicatesContextMenuItem.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        int duplicateCount = selectedPackages.Count(p => p.IsDuplicate);
                        var hasLoaded = selectedPackages.Any(p => p.Status == "Loaded");
                        var hasAvailable = selectedPackages.Any(p => p.Status == "Available");
                        var hasExternal = selectedPackages.Any(p => p.IsExternal);

                        bool baBlocks = (hasAvailable || hasExternal) && IsAnyPackageBaManaged(selectedPackages);

                        if (loadContextMenuItem != null)
                        {
                            loadContextMenuItem.Visibility = Visibility.Visible;
                            if (baBlocks)
                            {
                                loadContextMenuItem.IsEnabled = false;
                                loadContextMenuItem.ToolTip = UiText.Get("DisabledWhileBrowserAssistIsManagingPackages");
                                ToolTipService.SetShowOnDisabled(loadContextMenuItem, true);
                            }
                            else
                            {
                                loadContextMenuItem.IsEnabled = duplicateCount == 0 && (hasAvailable || hasExternal);
                                loadContextMenuItem.ToolTip = null;
                            }
                        }
                        if (unloadContextMenuItem != null)
                        {
                            unloadContextMenuItem.Visibility = Visibility.Visible;
                            unloadContextMenuItem.IsEnabled = duplicateCount == 0 && hasLoaded;
                        }
                        if (fixDuplicatesContextMenuItem != null)
                        {
                            fixDuplicatesContextMenuItem.Visibility = Visibility.Visible;
                            fixDuplicatesContextMenuItem.IsEnabled = duplicateCount > 0;
                        }
                    }
                }

                if (launchSceneInVamMenuItem != null)
                {
                    if (selectedCount == 1)
                    {
                        var hasScenes = PopulateLaunchSceneInVamMenu(launchSceneInVamMenuItem);
                        launchSceneInVamMenuItem.Visibility = hasScenes ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    }
                    else
                    {
                        launchSceneInVamMenuItem.Visibility = System.Windows.Visibility.Collapsed;
                    }
                }

                // Populate Move To submenu with configured destinations
                if (moveToMenuItem != null)
                {
                    var movePkgs = PackageDataGrid?.SelectedItems?.Cast<PackageItem>()?.ToList();
                    if (movePkgs != null && movePkgs.Count > 0 && IsAnyPackageBaManaged(movePkgs))
                    {
                        moveToMenuItem.IsEnabled = false;
                        moveToMenuItem.ToolTip = UiText.Get("DisabledWhileBrowserAssistIsManagingPackages");
                        ToolTipService.SetShowOnDisabled(moveToMenuItem, true);
                    }
                    else
                    {
                        moveToMenuItem.IsEnabled = true;
                        moveToMenuItem.ToolTip = null;
                        PopulateMoveToMenu(moveToMenuItem, isPackageMenu: true);
                    }
                }

                // Populate Add to Playlist submenu with playlists
                if (addToPlaylistMenuItem != null)
                {
                    PopulateAddToPlaylistMenu(addToPlaylistMenuItem);
                }

                PopulateVpbRateMenu(VpbRateMenuItem);
                PopulateVpbTagsMenu(VpbTagsMenuItem);
            }
        }

        private bool PopulateLaunchSceneInVamMenu(MenuItem launchSceneInVamMenuItem)
        {
            if (launchSceneInVamMenuItem == null)
                return false;

            launchSceneInVamMenuItem.Items.Clear();

            var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>().ToList();
            if (selectedPackages == null || selectedPackages.Count != 1)
            {
                launchSceneInVamMenuItem.IsEnabled = false;
                return false;
            }

            if (string.IsNullOrEmpty(_selectedFolder))
            {
                launchSceneInVamMenuItem.IsEnabled = false;
                return false;
            }

            var packageItem = selectedPackages[0];
            string filePath = null;

            // First try metadata (fastest)
            if (_packageManager.PackageMetadata.TryGetValue(packageItem.MetadataKey, out var metadata))
            {
                if (!string.IsNullOrEmpty(metadata.FilePath) && File.Exists(metadata.FilePath))
                {
                    filePath = metadata.FilePath;
                }
            }

            // ROBUSTNESS FIX: Fallback to resolving path via PackageFileManager if metadata is stale
            // This happens when packages are moved (Loaded/Unloaded) and metadata cache isn't fully refreshed yet
            if (string.IsNullOrEmpty(filePath))
            {
                filePath = _packageFileManager.ResolveDependencyToFilePath(packageItem.Name);
            }

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                launchSceneInVamMenuItem.IsEnabled = false;
                return false;
            }

            launchSceneInVamMenuItem.IsEnabled = true;

            // PackageId used by VaM for --vpb.vds.scene is the .var name without extension
            var packageId = Path.GetFileNameWithoutExtension(filePath);

            List<SceneItem> scenes;
            try
            {
                // Scan scenes inside the VAR (Saves/scene/*.json)
                var scanner = _sceneScanner ?? new SceneScanner(_selectedFolder);
                scenes = scanner.ScanVarScenes(filePath)
                    .OrderBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error scanning VAR scenes: {ex.Message}");
                scenes = new List<SceneItem>();
            }

            if (scenes.Count == 0)
            {
                launchSceneInVamMenuItem.IsEnabled = false;
                return false;
            }

            // UX: for small counts, show Scene-first layout; for larger counts, group by mode
            if (scenes.Count <= 4)
            {
                // Scene -> launch options (Desktop/VR/Screen Selector) + Log Mode submenu
                var addedSceneBlocks = 0;
                for (var i = 0; i < scenes.Count; i++)
                {
                    var scene = scenes[i];
                    var internalPath = ExtractInternalVarPath(scene?.FilePath);
                    if (string.IsNullOrEmpty(internalPath))
                        continue;

                    var vdsSceneValue = $"{packageId}:/{internalPath.TrimStart('/')}";

                    // Desktop
                    launchSceneInVamMenuItem.Items.Add(CreateLaunchSceneMenuItem(
                        (UiText.IsChinese ? $"{scene.DisplayName}（桌面模式）" : $"{scene.DisplayName} (Desktop)"),
                        UiText.Get("Desktop2"),
                        $"-vrmode None --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    // VR
                    launchSceneInVamMenuItem.Items.Add(CreateLaunchSceneMenuItem(
                        $"{scene.DisplayName} (VR)",
                        "VR",
                        $"-vrmode OpenVR --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    // Screen selector
                    launchSceneInVamMenuItem.Items.Add(CreateLaunchSceneMenuItem(
                        (UiText.IsChinese ? $"{scene.DisplayName}（选择显示器）" : $"{scene.DisplayName} (Screen Selector)"),
                        UiText.Get("ScreenSelector"),
                        $"-show-screen-selector --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    // Log mode submenu (3 options)
                    var logModeMenu = new MenuItem
                    {
                        Header = (UiText.IsChinese ? $"{scene.DisplayName}（日志模式）" : $"{scene.DisplayName} (Log Mode)"),
                        ToolTip = vdsSceneValue
                    };

                    logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("DesktopLog"),
                        UiText.Get("DesktopLog"),
                        $"-vrmode None -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("VRLog"),
                        UiText.Get("VRLog"),
                        $"-vrmode OpenVR -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("ScreenSelectorLog"),
                        UiText.Get("ScreenSelectorLog"),
                        $"-show-screen-selector -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    launchSceneInVamMenuItem.Items.Add(logModeMenu);

                    addedSceneBlocks++;

                    if (i < scenes.Count - 1)
                    {
                        launchSceneInVamMenuItem.Items.Add(new Separator());
                    }
                }

                if (addedSceneBlocks == 0)
                {
                    launchSceneInVamMenuItem.IsEnabled = false;
                    return false;
                }

                return true;
            }
            else
            {
                // Mode -> list of scenes
                var desktopMenu = new MenuItem { Header = UiText.Get("Desktop2") };
                var vrMenu = new MenuItem { Header = "VR" };
                var screenSelectorMenu = new MenuItem { Header = UiText.Get("ScreenSelector") };
                var logModeMenu = new MenuItem { Header = UiText.Get("LogMode2") };

                var desktopLogMenu = new MenuItem { Header = UiText.Get("DesktopLog") };
                var vrLogMenu = new MenuItem { Header = UiText.Get("VRLog") };
                var screenSelectorLogMenu = new MenuItem { Header = UiText.Get("ScreenSelectorLog") };

                var added = 0;

                foreach (var scene in scenes)
                {
                    var internalPath = ExtractInternalVarPath(scene?.FilePath);
                    if (string.IsNullOrEmpty(internalPath))
                        continue;

                    var vdsSceneValue = $"{packageId}:/{internalPath.TrimStart('/')}";
                    var label = scene.DisplayName;

                    desktopMenu.Items.Add(CreateLaunchSceneMenuItem(
                        label,
                        UiText.Get("Desktop2"),
                        $"-vrmode None --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    vrMenu.Items.Add(CreateLaunchSceneMenuItem(
                        label,
                        "VR",
                        $"-vrmode OpenVR --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    screenSelectorMenu.Items.Add(CreateLaunchSceneMenuItem(
                        label,
                        UiText.Get("ScreenSelector"),
                        $"-show-screen-selector --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    desktopLogMenu.Items.Add(CreateLaunchSceneMenuItem(
                        label,
                        UiText.Get("DesktopLog"),
                        $"-vrmode None -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    vrLogMenu.Items.Add(CreateLaunchSceneMenuItem(
                        label,
                        UiText.Get("VRLog"),
                        $"-vrmode OpenVR -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    screenSelectorLogMenu.Items.Add(CreateLaunchSceneMenuItem(
                        label,
                        UiText.Get("ScreenSelectorLog"),
                        $"-show-screen-selector -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        vdsSceneValue));

                    added++;
                }

                if (added == 0)
                {
                    launchSceneInVamMenuItem.IsEnabled = false;
                    return false;
                }

                logModeMenu.Items.Add(desktopLogMenu);
                logModeMenu.Items.Add(vrLogMenu);
                logModeMenu.Items.Add(screenSelectorLogMenu);

                launchSceneInVamMenuItem.Items.Add(desktopMenu);
                launchSceneInVamMenuItem.Items.Add(vrMenu);
                launchSceneInVamMenuItem.Items.Add(screenSelectorMenu);
                launchSceneInVamMenuItem.Items.Add(logModeMenu);

                return true;
            }
        }

        private void CustomAtomContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            PopulateVpbRateMenu(CustomVpbRateMenuItem);
            PopulateVpbTagsMenu(CustomVpbTagsMenuItem);

            if (sender is not ContextMenu contextMenu)
                return;

            MenuItem launchSceneMenuItem = null;
            foreach (var item in contextMenu.Items)
            {
                if (item is MenuItem menuItem && menuItem.Name == "LaunchCustomSceneMenuItem")
                {
                    launchSceneMenuItem = menuItem;
                    break;
                }
            }

            if (launchSceneMenuItem == null)
                return;

            var selected = CustomAtomDataGrid?.SelectedItems?.Cast<CustomAtomItem>().ToList();
            if (selected == null || selected.Count != 1)
            {
                launchSceneMenuItem.Visibility = Visibility.Collapsed;
                return;
            }

            var sceneItem = selected[0];
            if (!string.Equals(sceneItem.ContentType, "Scene", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(sceneItem.FilePath) || !File.Exists(sceneItem.FilePath) || !sceneItem.FilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                launchSceneMenuItem.Visibility = Visibility.Collapsed;
                return;
            }

            launchSceneMenuItem.Visibility = Visibility.Visible;
            launchSceneMenuItem.Items.Clear();

            string relativePath = sceneItem.FilePath;
            try
            {
                if (!string.IsNullOrEmpty(_selectedFolder))
                    relativePath = Path.GetRelativePath(_selectedFolder, sceneItem.FilePath);
            }
            catch
            {
                relativePath = sceneItem.FilePath;
            }

            var vdsSceneValue = (relativePath ?? sceneItem.FilePath).Replace('\\', '/');
            var toolTip = string.Empty;
            var dependencies = sceneItem.Dependencies;

            void AddModeItems(ItemsControl targetMenu, List<string> deps)
            {
                targetMenu.Items.Add(CreateLaunchSceneMenuItem(
                    UiText.Get("Desktop2"),
                    UiText.Get("Desktop2"),
                    $"-vrmode None --vpb.vds.scene \"{vdsSceneValue}\"",
                    toolTip,
                    deps));

                targetMenu.Items.Add(CreateLaunchSceneMenuItem(
                    "VR",
                    "VR",
                    $"-vrmode OpenVR --vpb.vds.scene \"{vdsSceneValue}\"",
                    toolTip,
                    deps));

                targetMenu.Items.Add(CreateLaunchSceneMenuItem(
                    UiText.Get("ScreenSelector"),
                    UiText.Get("ScreenSelector"),
                    $"-show-screen-selector --vpb.vds.scene \"{vdsSceneValue}\"",
                    toolTip,
                    deps));

                var logModeMenu = new MenuItem
                {
                    Header = UiText.Get("LogMode2"),
                    ToolTip = toolTip
                };

                logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                    UiText.Get("DesktopLog"),
                    UiText.Get("DesktopLog"),
                    $"-vrmode None -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                    toolTip,
                    deps));

                logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                    UiText.Get("VRLog"),
                    UiText.Get("VRLog"),
                    $"-vrmode OpenVR -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                    toolTip,
                    deps));

                logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                    UiText.Get("ScreenSelectorLog"),
                    UiText.Get("ScreenSelectorLog"),
                    $"-show-screen-selector -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                    toolTip,
                    deps));

                targetMenu.Items.Add(logModeMenu);
            }

            AddModeItems(launchSceneMenuItem, dependencies);
        }

        private MenuItem CreateLaunchSceneMenuItem(string header, string modeName, string args, string toolTip, List<string> dependencies = null)
        {
            var item = new MenuItem
            {
                Header = header,
                ToolTip = toolTip,
                Tag = args
            };

            var dependencyList = dependencies?
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Select(d => d.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            item.Click += async (s, e) =>
            {
                try
                {
                    // Automatic Load+Deps for the scene package
                    if (!string.IsNullOrEmpty(toolTip))
                    {
                        var colonIndex = toolTip.IndexOf(':');
                        if (colonIndex > 0)
                        {
                            var packageId = toolTip.Substring(0, colonIndex);
                            var (loadSuccess, missingCount) = await LoadPackagesWithDependenciesAsync(new List<string> { packageId }, interactive: true, suppressEmptyMessage: true);
                            
                            if (!loadSuccess) return;

                            if (missingCount > 0)
                            {
                                var result = CustomMessageBox.Show(
                                    $"{missingCount} dependencies are missing and could cause scene to not load correctly.\n\nWould you like to launch the scene?",
                                    "Missing Dependencies",
                                    MessageBoxButton.YesNo,
                                    MessageBoxImage.Warning);
                                
                                if (result != MessageBoxResult.Yes)
                                    return;
                            }
                        }
                    }

                    if (dependencyList != null && dependencyList.Count > 0)
                    {
                        var resolvedDependencies = dependencyList
                            .Select(dep =>
                            {
                                if (string.IsNullOrWhiteSpace(dep))
                                    return null;

                                if (_packageManager?.PackageMetadata?.ContainsKey(dep) == true)
                                    return dep;

                                var resolvedPath = _packageFileManager?.ResolveDependencyToFilePath(dep);
                                if (!string.IsNullOrEmpty(resolvedPath))
                                {
                                    var resolvedName = Path.GetFileNameWithoutExtension(resolvedPath);
                                    if (!string.IsNullOrEmpty(resolvedName))
                                        return resolvedName;
                                }

                                return dep;
                            })
                            .Where(d => !string.IsNullOrEmpty(d))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();

                        var (depsLoaded, missingDeps) = await LoadPackagesWithDependenciesAsync(resolvedDependencies, interactive: true, suppressEmptyMessage: true);
                        
                        if (!depsLoaded) return;

                        if (missingDeps > 0)
                        {
                            var proceed = CustomMessageBox.Show(
                                $"{missingDeps} dependencies are missing and could cause scene to not load correctly.\n\nWould you like to launch the scene?",
                                "Missing Dependencies",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Warning);
                            
                            if (proceed != MessageBoxResult.Yes)
                                return;
                        }
                    }

                    // Safety: VaM's --vpb.vds.scene must target a scene JSON.
                    // If we accidentally pass a preview image (jpg/png/etc), VaM will launch but not load the scene.
                    var sceneValue = ExtractVdsSceneValue(args);

                    if (!string.IsNullOrEmpty(sceneValue) && !sceneValue.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    {
                        CustomMessageBox.Show(
                            $"Refusing to launch: vpb.vds.scene is not a .json scene file:\n\n{sceneValue}\n\n" +
                            "This usually means the tile points to a preview image instead of the scene JSON.",
                            "Invalid Scene Path",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }

                    if (VpbPresence.IsVaMRunning())
                    {
                        if (!string.IsNullOrEmpty(sceneValue) && VpbCompanionClient.TryLoadScene(sceneValue))
                        {
                            SetStatus("Asked the running VaM to load the scene");
                            return;
                        }

                        var launchAnyway = CustomMessageBox.Show(
                            "VaM is already running and did not accept the scene over VPB's companion pipe.\n\n" +
                            "Scan set changes only apply at launch, so starting a second instance is usually not what you want.\n\n" +
                            "Launch another VaM instance anyway?",
                            "VaM Already Running",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning);

                        if (launchAnyway != MessageBoxResult.Yes)
                            return;
                    }

                    LaunchVirtAMate(modeName, args);
                }
                catch (Exception ex)
                {
                    CustomMessageBox.Show($"Error launching VirtAMate:\n\n{ex.Message}",
                        "Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            return item;
        }

        private void SceneLaunchButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(_selectedFolder))
                {
                    CustomMessageBox.Show(UiText.Get("PleaseSelectAVAMRootFolderFirst"),
                        UiText.Get("NoFolderSelected"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (sender is not Button button)
                    return;

                if (button.DataContext is not ImagePreviewItem item)
                    return;

                if (string.IsNullOrEmpty(item.VarFilePath) && string.IsNullOrEmpty(item.LocalScenePath))
                    return;

                var menu = new ContextMenu();

                void AddModeItems(ItemsControl targetMenu, string vdsSceneValue, bool isVarScene, List<string> dependencies = null)
                {
                    var toolTip = isVarScene ? vdsSceneValue : string.Empty;
                    var deps = dependencies;

                    targetMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("Desktop2"),
                        UiText.Get("Desktop2"),
                        $"-vrmode None --vpb.vds.scene \"{vdsSceneValue}\"",
                        isVarScene ? vdsSceneValue : toolTip,
                        deps));

                    targetMenu.Items.Add(CreateLaunchSceneMenuItem(
                        "VR",
                        "VR",
                        $"-vrmode OpenVR --vpb.vds.scene \"{vdsSceneValue}\"",
                        isVarScene ? vdsSceneValue : toolTip,
                        deps));

                    targetMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("ScreenSelector"),
                        UiText.Get("ScreenSelector"),
                        $"-show-screen-selector --vpb.vds.scene \"{vdsSceneValue}\"",
                        isVarScene ? vdsSceneValue : toolTip,
                        deps));

                    var logModeMenu = new MenuItem
                    {
                        Header = UiText.Get("LogMode2"),
                        ToolTip = isVarScene ? vdsSceneValue : toolTip
                    };

                    logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("DesktopLog"),
                        UiText.Get("DesktopLog"),
                        $"-vrmode None -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        isVarScene ? vdsSceneValue : toolTip,
                        deps));

                    logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("VRLog"),
                        UiText.Get("VRLog"),
                        $"-vrmode OpenVR -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        isVarScene ? vdsSceneValue : toolTip,
                        deps));

                    logModeMenu.Items.Add(CreateLaunchSceneMenuItem(
                        UiText.Get("ScreenSelectorLog"),
                        UiText.Get("ScreenSelectorLog"),
                        $"-show-screen-selector -logFile log.txt --vpb.vds.scene \"{vdsSceneValue}\"",
                        isVarScene ? vdsSceneValue : toolTip,
                        deps));

                    targetMenu.Items.Add(logModeMenu);
                }

                if (!string.IsNullOrEmpty(item.LocalScenePath))
                {
                    var scenePath = item.LocalScenePath;
                    if (!File.Exists(scenePath) || !scenePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                        return;

                    string relative = string.Empty;
                    try
                    {
                        relative = Path.GetRelativePath(_selectedFolder, scenePath).Replace('\\', '/');
                    }
                    catch
                    {
                        relative = scenePath;
                    }

                    if (string.IsNullOrEmpty(relative))
                        relative = scenePath;

                    relative = relative.Replace('\\', '/');

                    var dependencies = item.Dependencies;
                    AddModeItems(menu, relative, isVarScene: false, dependencies: dependencies);
                }
                else
                {
                    if (string.IsNullOrEmpty(item.VarFilePath) || string.IsNullOrEmpty(item.InternalPath))
                        return;

                    var packageId = Path.GetFileNameWithoutExtension(item.VarFilePath);
                    if (string.IsNullOrEmpty(packageId))
                        return;

                    var rawInternalPath = item.InternalPath.Replace('\\', '/').TrimStart('/');

                    var scanner = _sceneScanner ?? new SceneScanner(_selectedFolder);
                    List<SceneItem> scenes;
                    try
                    {
                        scenes = scanner.ScanVarScenes(item.VarFilePath)
                            .OrderBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase)
                            .ToList();
                    }
                    catch (Exception)
                    {
                        scenes = new List<SceneItem>();
                    }

                    var preferredInternalJsonCandidates = new List<string>();
                    try
                    {
                        var ext = Path.GetExtension(rawInternalPath);
                        if (!string.IsNullOrEmpty(ext))
                        {
                            var extLower = ext.ToLowerInvariant();
                            if (extLower == ".jpg" || extLower == ".jpeg" || extLower == ".png" || extLower == ".webp" || extLower == ".gif" || extLower == ".bmp")
                            {
                                var folder = Path.GetDirectoryName(rawInternalPath)?.Replace('\\', '/');
                                var rawName = Path.GetFileNameWithoutExtension(rawInternalPath);

                                if (!string.IsNullOrEmpty(rawName))
                                {
                                    var candidate = string.IsNullOrEmpty(folder)
                                        ? $"{rawName}.json"
                                        : $"{folder.TrimEnd('/')}/{rawName}.json";
                                    preferredInternalJsonCandidates.Add(candidate);
                                }

                                var trimmed = rawName;
                                while (!string.IsNullOrEmpty(trimmed) && trimmed.EndsWith(".", StringComparison.Ordinal))
                                    trimmed = trimmed.Substring(0, trimmed.Length - 1);
                                if (!string.IsNullOrEmpty(trimmed) && !string.Equals(trimmed, rawName, StringComparison.Ordinal))
                                {
                                    var candidate = string.IsNullOrEmpty(folder)
                                        ? $"{trimmed}.json"
                                        : $"{folder.TrimEnd('/')}/{trimmed}.json";
                                    preferredInternalJsonCandidates.Add(candidate);
                                }
                            }
                            else if (extLower == ".json")
                            {
                                preferredInternalJsonCandidates.Add(rawInternalPath);
                            }
                        }
                    }
                    catch
                    {
                        preferredInternalJsonCandidates.Clear();
                    }

                    SceneItem matchedScene = null;
                    if (preferredInternalJsonCandidates.Count > 0 && scenes.Count > 0)
                    {
                        foreach (var candidate in preferredInternalJsonCandidates)
                        {
                            if (string.IsNullOrEmpty(candidate))
                                continue;

                            matchedScene = scenes.FirstOrDefault(s =>
                            {
                                var ip = ExtractInternalVarPath(s?.FilePath);
                                return !string.IsNullOrEmpty(ip) &&
                                       string.Equals(ip.TrimStart('/'), candidate.TrimStart('/'), StringComparison.OrdinalIgnoreCase);
                            });

                            if (matchedScene != null)
                                break;
                        }
                    }

                    void AddVarModes(string vdsSceneValue)
                    {
                        AddModeItems(menu, vdsSceneValue, isVarScene: true);
                    }

                    if (matchedScene != null)
                    {
                        var internalJson = ExtractInternalVarPath(matchedScene.FilePath)?.TrimStart('/');
                        if (string.IsNullOrEmpty(internalJson) || !internalJson.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                        {
                            CustomMessageBox.Show(
                                "Unable to resolve a valid scene .json path from this tile.",
                                "Invalid Scene Path",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                            return;
                        }
                        var vdsSceneValue = $"{packageId}:/{internalJson}";

                        AddVarModes(vdsSceneValue);
                    }
                    else if (scenes.Count == 1)
                    {
                        var internalJson = ExtractInternalVarPath(scenes[0].FilePath)?.TrimStart('/');
                        if (!string.IsNullOrEmpty(internalJson) && internalJson.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                        {
                            var vdsSceneValue = $"{packageId}:/{internalJson}";

                            AddVarModes(vdsSceneValue);
                        }
                        else
                        {
                            CustomMessageBox.Show(
                                "Unable to resolve a valid scene .json path from this package.",
                                "Invalid Scene Path",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                            return;
                        }
                    }
                    else if (scenes.Count > 1)
                    {
                        foreach (var scene in scenes)
                        {
                            var internalJson = ExtractInternalVarPath(scene.FilePath)?.TrimStart('/');
                            if (string.IsNullOrEmpty(internalJson) || !internalJson.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                                continue;

                            var vdsSceneValue = $"{packageId}:/{internalJson}";
                            var sceneMenu = new MenuItem { Header = scene.DisplayName, ToolTip = vdsSceneValue };
                            AddModeItems(sceneMenu, vdsSceneValue, isVarScene: true);
                            menu.Items.Add(sceneMenu);
                        }
                    }
                    else
                    {
                        CustomMessageBox.Show(
                            "No scene JSON files were found in this package under Saves/scene/*.json.\n\n" +
                            "This tile appears to reference a preview image, not a scene file.",
                            "No Scenes Found",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                        return;
                    }
                }

                if (menu.Items.Count == 0)
                    return;

                button.ContextMenu = menu;
                menu.PlacementTarget = button;
                menu.IsOpen = true;
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"Error launching scene menu:\n\n{ex.Message}",
                    UiText.Get("Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string ExtractVdsSceneValue(string args)
        {
            const string marker = "--vpb.vds.scene";
            var idx = args?.IndexOf(marker, StringComparison.OrdinalIgnoreCase) ?? -1;
            if (idx < 0) return null;

            var after = args.Substring(idx + marker.Length).TrimStart();

            if (after.StartsWith("\"", StringComparison.Ordinal))
            {
                var end = after.IndexOf('"', 1);
                return end > 1 ? after.Substring(1, end - 1) : null;
            }

            var space = after.IndexOf(' ');
            return space >= 0 ? after.Substring(0, space) : after;
        }

        private static string ExtractInternalVarPath(string sceneItemFilePath)
        {
            if (string.IsNullOrEmpty(sceneItemFilePath))
                return null;

            // SceneScanner uses "{varPath}::{entry.Key}" for VAR scenes
            var parts = sceneItemFilePath.Split(new[] { "::" }, 2, StringSplitOptions.None);
            if (parts.Length != 2)
                return null;

            var internalPath = parts[1]?.Replace('\\', '/');
            return internalPath;
        }

        private void DependenciesContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            // Hide dependency graph and open in explorer when more than 1 dependency is selected
            var selectedCount = DependenciesDataGrid?.SelectedItems?.Count ?? 0;
            
            if (sender is ContextMenu contextMenu)
            {
                // Get menu items from the context menu's items collection
                MenuItem showDependencyItem = null;
                MenuItem openInExplorerItem = null;
                
                foreach (var item in contextMenu.Items)
                {
                    if (item is MenuItem menuItem)
                    {
                        if (menuItem.Name == "ShowDependencyGraphDepsAction")
                            showDependencyItem = menuItem;
                        else if (menuItem.Name == "OpenInExplorerDepsAction")
                            openInExplorerItem = menuItem;
                    }
                }
                
                if (showDependencyItem != null)
                    showDependencyItem.Visibility = selectedCount == 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                
                if (openInExplorerItem != null)
                    openInExplorerItem.Visibility = selectedCount == 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            }
        }

        private void PopulateMoveToMenu(MenuItem moveToMenuItem, bool isPackageMenu)
        {
            // Unsubscribe from old destination menu items to prevent memory leaks
            // but preserve the Configure item
            var configureItem = moveToMenuItem.Items.Cast<object>()
                .OfType<MenuItem>()
                .FirstOrDefault(m => m.Name == "ConfigureMoveToDestinationsAction");

            foreach (var item in moveToMenuItem.Items.Cast<object>().OfType<MenuItem>().ToList())
            {
                if (item != configureItem)
                {
                    item.Click -= MoveToDestination_Click;
                }
            }

            // Clear existing items except the Configure option
            moveToMenuItem.Items.Clear();

            // Get enabled destinations from settings
            var destinations = _settingsManager?.Settings?.MoveToDestinations?
                .Where(d => d.IsEnabled && d.IsValid())
                .OrderBy(d => d.SortOrder)
                .ToList() ?? new List<Models.MoveToDestination>();

            // Add destination menu items
            foreach (var dest in destinations)
            {
                var menuItem = new MenuItem
                {
                    Header = dest.Name,
                    ToolTip = dest.Path,
                    Tag = new MoveToMenuItemTag { Destination = dest, IsPackageMenu = isPackageMenu }
                };
                menuItem.Click += MoveToDestination_Click;
                moveToMenuItem.Items.Add(menuItem);
            }

            // Add separator if there are destinations
            if (destinations.Count > 0)
            {
                moveToMenuItem.Items.Add(new Separator());
            }

            // Re-add the configure option
            if (configureItem != null)
            {
                moveToMenuItem.Items.Add(configureItem);
            }
            else
            {
                var newConfigItem = new MenuItem { Name = "ConfigureMoveToDestinationsAction" };
                newConfigItem.SetResourceReference(MenuItem.HeaderProperty, "Ui.ConfigureDestinations");
                newConfigItem.Click += ConfigureMoveToDestinations_Click;
                moveToMenuItem.Items.Add(newConfigItem);
            }
        }

        private void PopulateAddToPlaylistMenu(MenuItem addToPlaylistMenuItem)
        {
            var manageItem = addToPlaylistMenuItem.Items.Cast<object>()
                .OfType<MenuItem>()
                .FirstOrDefault(m => m.Name == "ManagePlaylistsAction");

            foreach (var item in addToPlaylistMenuItem.Items.Cast<object>().OfType<MenuItem>().ToList())
            {
                if (item != manageItem)
                {
                    item.Click -= AddPackageToPlaylist_Click;
                }
            }

            addToPlaylistMenuItem.Items.Clear();

            // Put Manage/Configure at the top to improve discoverability and avoid overly tall menus
            if (manageItem != null)
            {
                addToPlaylistMenuItem.Items.Add(manageItem);
            }
            else
            {
                var newManageItem = new MenuItem { Name = "ManagePlaylistsAction" };
                newManageItem.SetResourceReference(MenuItem.HeaderProperty, "Ui.ManagePlaylists");
                newManageItem.Click += ManagePlaylists_Click;
                addToPlaylistMenuItem.Items.Add(newManageItem);
            }

            var playlists = _settingsManager?.Settings?.Playlists?
                .Where(p => p.IsEnabled && p.IsValid())
                .OrderBy(p => p.SortOrder)
                .ToList() ?? new List<Models.Playlist>();

            var maxPlaylistsToShow = 10;
            var playlistsToShow = playlists.Take(maxPlaylistsToShow).ToList();
            var remainingCount = Math.Max(0, playlists.Count - playlistsToShow.Count);

            if (playlistsToShow.Count > 0)
            {
                addToPlaylistMenuItem.Items.Add(new Separator());
            }

            for (int i = 0; i < playlistsToShow.Count; i++)
            {
                var playlist = playlistsToShow[i];
                var playlistNumber = $"P{i + 1}";
                var menuItem = new MenuItem
                {
                    Header = $"{playlistNumber} - {playlist.Name} ({playlist.PackageKeys.Count})",
                    ToolTip = $"{playlist.PackageKeys.Count} packages",
                    Tag = playlist
                };
                menuItem.Click += AddPackageToPlaylist_Click;
                addToPlaylistMenuItem.Items.Add(menuItem);
            }

            if (remainingCount > 0)
            {
                addToPlaylistMenuItem.Items.Add(new Separator());

                var moreMenuItem = new MenuItem
                {
                    Header = (UiText.IsChinese ? $"更多…（{remainingCount}）" : $"More... ({remainingCount})")
                };

                // Put the remaining playlists into a submenu so the top-level menu doesn't get too tall
                for (int i = playlistsToShow.Count; i < playlists.Count; i++)
                {
                    var playlist = playlists[i];
                    var playlistNumber = $"P{i + 1}";
                    var item = new MenuItem
                    {
                        Header = $"{playlistNumber} - {playlist.Name} ({playlist.PackageKeys.Count})",
                        ToolTip = $"{playlist.PackageKeys.Count} packages",
                        Tag = playlist
                    };
                    item.Click += AddPackageToPlaylist_Click;
                    moreMenuItem.Items.Add(item);
                }

                addToPlaylistMenuItem.Items.Add(moreMenuItem);
            }
        }

        private void AddPackageToPlaylist_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menuItem || menuItem.Tag is not Models.Playlist playlist)
                return;

            var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>().ToList();
            if (selectedPackages == null || selectedPackages.Count == 0)
            {
                DarkMessageBox.Show(UiText.Get("NoPackagesSelected2"), UiText.Get("AddToPlaylist2"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int addedCount = 0;
            var packageNames = new List<string>();

            foreach (var package in selectedPackages)
            {
                if (playlist.AddPackage(package.MetadataKey))
                {
                    addedCount++;
                    packageNames.Add(package.DisplayName);
                }
            }

            _settingsManager?.SaveSettingsImmediate();

            if (addedCount > 0)
            {
                // Force update of playlist tags in UI
                UpdatePlaylistTagsCache();
                
                // Refresh the DataGrid to show updated playlist tags
                PackageDataGrid?.Items?.Refresh();

                SetStatus($"Added {addedCount} package(s) to playlist: {playlist.Name}");
            }
            else
            {
                DarkMessageBox.Show(
                    $"No packages were added. They may already be in the playlist: {playlist.Name}",
                    UiText.Get("AddToPlaylist2"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        private void ManagePlaylists_Click(object sender, RoutedEventArgs e)
        {
            var vamRootFolder = _settingsManager?.Settings?.SelectedFolder;
            var playlistWindow = new Windows.PlaylistsManagementWindow(
                _settingsManager, 
                _packageManager,
                _packageManager?.DependencyGraph,
                vamRootFolder,
                _packageFileManager,
                _scanControl);
            playlistWindow.ShowDialog();
            
            EnsureScanControl();
            if (IsWhitelistModeActive())
            {
                ApplyWhitelistStatusesToUi();
            }
            else
            {
                _packageFileManager?.InvalidatePackageIndex();
                RefreshPackages();
            }
        }

        private class MoveToMenuItemTag
        {
            public Models.MoveToDestination Destination { get; set; }
            public bool IsPackageMenu { get; set; }
        }

        private async void MoveToDestination_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menuItem || menuItem.Tag is not MoveToMenuItemTag tag)
                return;

            var destination = tag.Destination;
            if (destination == null || string.IsNullOrEmpty(destination.Path))
            {
                DarkMessageBox.Show("Invalid destination configuration.", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Validate destination path exists or can be created
            try
            {
                if (!Directory.Exists(destination.Path))
                {
                    if (_settingsManager?.Settings?.DisableMoveToConfirmation == true)
                    {
                        Directory.CreateDirectory(destination.Path);
                    }
                    else
                    {
                        var result = DarkMessageBox.Show(
                            $"The destination folder does not exist:\n{destination.Path}\n\nWould you like to create it?",
                            "Create Folder?",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);

                        if (result != MessageBoxResult.Yes)
                            return;

                        Directory.CreateDirectory(destination.Path);
                    }
                }

                // Verify write permissions
                var testFile = Path.Combine(destination.Path, ".vpm_write_test");
                try
                {
                    File.WriteAllText(testFile, "test");
                    File.Delete(testFile);
                }
                catch (Exception ex)
                {
                    DarkMessageBox.Show($"Destination folder is not writable: {ex.Message}", UiText.Get("Error"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show($"Cannot access destination folder: {ex.Message}", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            await MoveSelectedPackagesToDestinationAsync(destination);
        }

        private async Task MoveSelectedPackagesToDestinationAsync(Models.MoveToDestination destination)
        {
            var selectedPackages = PackageDataGrid?.SelectedItems?.Cast<PackageItem>().ToList();
            if (selectedPackages == null || selectedPackages.Count == 0)
            {
                DarkMessageBox.Show(UiText.Get("NoPackagesSelected2"), UiText.Get("MoveTo2"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (IsAnyPackageBaManaged(selectedPackages))
            {
                DarkMessageBox.Show(UiText.Get("DisabledWhileBrowserAssistIsManagingPackages2"), UiText.Get("MoveTo2"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool suppressDialogs = selectedPackages.Count == 1 || (_settingsManager?.Settings?.DisableMoveToConfirmation == true);

            // Build summary of packages to move
            var packageSummary = string.Join("\n", selectedPackages.Take(10).Select(p => $"  • {p.DisplayName}"));
            if (selectedPackages.Count > 10)
                packageSummary += $"\n  ... and {selectedPackages.Count - 10} more";

            if (!suppressDialogs)
            {
                // Confirm the operation
                var confirmResult = DarkMessageBox.Show(
                    (UiText.IsChinese ? $"移动到 {destination.Name}\n{destination.Path}\n\n{packageSummary}" : $"Move to: {destination.Name}\n{destination.Path}\n\n{packageSummary}"),
                    UiText.Get("ConfirmMove"),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (confirmResult != MessageBoxResult.Yes)
                    return;
            }

            await MovePackagesAsync(selectedPackages, destination.Path, suppressDialogs);
        }


        private async Task MovePackagesAsync(List<PackageItem> packages, string destinationPath, bool suppressDialogs)
        {
            int successCount = 0;
            int failureCount = 0;
            int skippedCount = 0;
            var failedPackages = new List<string>();
            var skippedPackages = new List<string>();
            var movedPackages = new List<PackageItem>();

            SetStatus($"Moving {packages.Count} package(s) to {destinationPath}...");

            try
            {
                // Cancel any pending image loading operations to free up file handles
                _imageLoadingCts?.Cancel();
                _imageLoadingCts = new System.Threading.CancellationTokenSource();

                // Clear image preview grid before processing
                PreviewImages.Clear();

                // Get package names/paths to release
                var packagesToRelease = packages
                    .Select(p => Path.GetFileNameWithoutExtension(
                        _packageManager?.PackageMetadata?.TryGetValue(p.MetadataKey, out var m) == true ? m?.FilePath : p.Name))
                    .Where(n => !string.IsNullOrEmpty(n))
                    .ToList();

                // Release file locks before operation
                await _imageManager.ReleasePackagesAsync(packagesToRelease);

                foreach (var packageItem in packages)
                {
                    try
                    {
                        VarMetadata metadata = null;
                        
                        // Try primary lookup using MetadataKey
                        if (!(_packageManager?.PackageMetadata?.TryGetValue(packageItem.MetadataKey, out metadata) == true && metadata != null))
                        {
                            // Fallback 1: Try lookup by package name (for cases where MetadataKey might be stale)
                            foreach (var kvp in _packageManager?.PackageMetadata ?? new Dictionary<string, VarMetadata>())
                            {
                                if (kvp.Value?.Filename != null && 
                                    Path.GetFileNameWithoutExtension(kvp.Value.Filename).Equals(packageItem.Name, StringComparison.OrdinalIgnoreCase))
                                {
                                    metadata = kvp.Value;
                                    break;
                                }
                            }
                        }
                        
                        // Fallback 2: Try lookup by creator.packagename pattern
                        if (metadata == null)
                        {
                            foreach (var kvp in _packageManager?.PackageMetadata ?? new Dictionary<string, VarMetadata>())
                            {
                                var fullName = $"{kvp.Value?.CreatorName}.{kvp.Value?.PackageName}";
                                if (fullName.Equals(packageItem.Name, StringComparison.OrdinalIgnoreCase) ||
                                    kvp.Key.StartsWith(fullName, StringComparison.OrdinalIgnoreCase))
                                {
                                    metadata = kvp.Value;
                                    break;
                                }
                            }
                        }
                        
                        if (metadata == null || string.IsNullOrEmpty(metadata.FilePath))
                        {
                            failureCount++;
                            failedPackages.Add($"{packageItem.DisplayName}: Package metadata not found");
                            continue;
                        }

                        if (!File.Exists(metadata.FilePath))
                        {
                            failureCount++;
                            failedPackages.Add($"{packageItem.DisplayName}: Source file not found");
                            continue;
                        }

                        string fileName = Path.GetFileName(metadata.FilePath);
                        string destFilePath = Path.Combine(destinationPath, fileName);

                        // Check if package is already in the destination folder
                        string sourceDir = Path.GetDirectoryName(metadata.FilePath);
                        if (sourceDir.Equals(destinationPath, StringComparison.OrdinalIgnoreCase))
                        {
                            skippedCount++;
                            skippedPackages.Add(packageItem.DisplayName);
                            continue;
                        }

                        // Handle file name conflicts
                        if (File.Exists(destFilePath))
                        {
                            int counter = 1;
                            string baseFileName = Path.GetFileNameWithoutExtension(fileName);
                            string extension = Path.GetExtension(fileName);
                            while (File.Exists(destFilePath))
                            {
                                destFilePath = Path.Combine(destinationPath, $"{baseFileName}_{counter}{extension}");
                                counter++;
                            }
                        }

                        // Release file handles before moving
                        try
                        {
                            if (_imageManager != null)
                                await _imageManager.CloseFileHandlesAsync(metadata.FilePath);
                            await Task.Delay(50);
                        }
                        catch { }

                        // Perform non-blocking copy then delete
                        bool copySucceeded = false;
                        await Task.Run(async () =>
                        {
                            // Copy file to destination
                            using (var sourceStream = new FileStream(metadata.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
                            using (var destStream = new FileStream(destFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
                            {
                                await sourceStream.CopyToAsync(destStream);
                            }

                            // Verify copy succeeded
                            var sourceInfo = new FileInfo(metadata.FilePath);
                            var destInfo = new FileInfo(destFilePath);
                            
                            if (destInfo.Length != sourceInfo.Length)
                            {
                                throw new IOException("File copy verification failed - size mismatch");
                            }

                            copySucceeded = true;

                            // Delete source file with retry logic
                            int deleteRetries = 3;
                            bool deleteSucceeded = false;
                            while (deleteRetries > 0)
                            {
                                try
                                {
                                    File.Delete(metadata.FilePath);
                                    deleteSucceeded = true;
                                    break;
                                }
                                catch (IOException) when (deleteRetries > 1)
                                {
                                    deleteRetries--;
                                    await Task.Delay(200);
                                }
                            }

                            if (!deleteSucceeded)
                            {
                                throw new IOException("Failed to delete source file after 3 retries");
                            }
                        });

                        if (copySucceeded)
                        {
                            successCount++;
                            movedPackages.Add(packageItem);
                        }
                    }
                    catch (Exception ex)
                    {
                        failureCount++;
                        failedPackages.Add($"{packageItem.DisplayName}: {ex.Message}");
                        System.Diagnostics.Debug.WriteLine($"Error moving package {packageItem.DisplayName}: {ex}");
                    }
                }

                // Update moved packages - check if destination is a configured external destination
                var allDests = _settingsManager?.Settings?.MoveToDestinations ?? new List<MoveToDestination>();
                var configuredDestination = allDests.FirstOrDefault(d => d.Path.Equals(destinationPath, StringComparison.OrdinalIgnoreCase));

                foreach (var package in movedPackages)
                {
                    if (configuredDestination != null && configuredDestination.ShowInMainTable)
                    {
                        
                        // Package moved to a configured external destination - update status and color
                        package.Status = configuredDestination.Name;
                        package.ExternalDestinationName = configuredDestination.Name;
                        package.ExternalDestinationColorHex = configuredDestination.StatusColor ?? "#808080";
                        
                        // Update metadata as well
                        if (_packageManager?.PackageMetadata != null && 
                            _packageManager.PackageMetadata.TryGetValue(package.MetadataKey, out var metadata))
                        {
                            string oldFilePath = metadata.FilePath;
                            string fileName = Path.GetFileName(metadata.FilePath);
                            string newFilePath = Path.Combine(destinationPath, fileName);
                            
                            metadata.Status = configuredDestination.Name;
                            metadata.FilePath = newFilePath;
                            metadata.ExternalDestinationName = configuredDestination.Name;
                            metadata.ExternalDestinationColorHex = configuredDestination.StatusColor ?? "#808080";
                            
                            // Update image index to point to new file path
                            if (_imageManager != null)
                            {
                                var packageBase = Path.GetFileNameWithoutExtension(fileName);
                                if (_imageManager.ImageIndex.TryGetValue(packageBase, out var locations))
                                {
                                    // Update all image locations to point to the new file path
                                    foreach (var location in locations)
                                    {
                                        location.VarFilePath = newFilePath;
                                    }
                                }
                                
                                // Invalidate image cache for this package so previews reload from new location
                                _imageManager.InvalidatePackageCache(package.Name);
                            }
                        }
                        else
                        {
                        }
                    }
                    else
                    {
                        // Package moved to non-configured destination - remove from table
                        package.Status = "Missing";
                        Packages.Remove(package);
                        
                        // Also remove from package metadata
                        if (_packageManager?.PackageMetadata != null && _packageManager.PackageMetadata.ContainsKey(package.MetadataKey))
                        {
                            _packageManager.PackageMetadata.Remove(package.MetadataKey);
                        }
                    }
                }

                // Remove moved packages from dependency/dependent tables without full refresh
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        // Get all tabs to find and selectively remove items from dependency/dependent tables
                        var tabControl = this.FindName("TabControl") as TabControl;
                        if (tabControl != null)
                        {
                            foreach (TabItem tab in tabControl.Items)
                            {
                                if (tab.Content is Grid tabGrid)
                                {
                                    // Look for DataGrids in the tab
                                    foreach (var dataGrid in tabGrid.Children.OfType<DataGrid>())
                                    {
                                        // Get the ItemsSource and remove moved packages
                                        if (dataGrid.ItemsSource is System.Collections.ObjectModel.ObservableCollection<DependencyItemModel> depCollection)
                                        {
                                            // Remove dependencies that belong to moved packages
                                            var itemsToRemove = depCollection
                                                .Where(d => movedPackages.Any(p => 
                                                    d.PackageName?.Equals(p.DisplayName, StringComparison.OrdinalIgnoreCase) == true))
                                                .ToList();
                                            
                                            foreach (var item in itemsToRemove)
                                            {
                                                depCollection.Remove(item);
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        // Remove from dependencies grid if visible
                        if (DependenciesDataGrid?.ItemsSource is System.Collections.ObjectModel.ObservableCollection<DependencyItemModel> depsCollection)
                        {
                            var depsToRemove = depsCollection
                                .Where(d => movedPackages.Any(p => 
                                    d.PackageName?.Equals(p.DisplayName, StringComparison.OrdinalIgnoreCase) == true))
                                .ToList();
                            
                            foreach (var item in depsToRemove)
                            {
                                depsCollection.Remove(item);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error removing moved packages from tables: {ex}");
                    }
                });

                // Show summary message with results
                var summaryParts = new List<string>();
                
                if (successCount > 0)
                    summaryParts.Add($"✓ Successfully moved {successCount} package(s)");
                
                if (skippedCount > 0)
                    summaryParts.Add($"⊘ Skipped {skippedCount} package(s) (already in destination)");
                
                if (failureCount > 0)
                    summaryParts.Add($"✗ Failed to move {failureCount} package(s)");
                
                if (summaryParts.Count > 0)
                {
                    var summaryMessage = string.Join("\n", summaryParts);
                    
                    // Add details if there are skipped or failed packages
                    if (skippedCount > 0 || failureCount > 0)
                    {
                        summaryMessage += "\n\n";
                        
                        if (skippedPackages.Count > 0)
                        {
                            summaryMessage += "Skipped:\n" + string.Join("\n", skippedPackages.Take(5).Select(p => $"  • {p}"));
                            if (skippedPackages.Count > 5)
                                summaryMessage += $"\n  ... and {skippedPackages.Count - 5} more";
                            summaryMessage += "\n\n";
                        }
                        
                        if (failedPackages.Count > 0)
                        {
                            summaryMessage += "Failed:\n" + string.Join("\n", failedPackages.Take(5));
                            if (failedPackages.Count > 5)
                                summaryMessage += $"\n  ... and {failedPackages.Count - 5} more";
                        }
                    }
                    
                    // Dialog rules:
                    // - If only one package was moved: do not show success/summary, only show errors.
                    // - If confirmation dialogs are disabled: do not show success/summary, only show errors.
                    // - Always show an error dialog when at least one move failed.
                    if (failureCount > 0)
                    {
                        DarkMessageBox.Show(summaryMessage, UiText.Get("MoveOperationComplete"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    else if (!suppressDialogs)
                    {
                        DarkMessageBox.Show(summaryMessage, UiText.Get("MoveOperationComplete"), MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                
                SetStatus($"Move complete: {successCount} moved, {skippedCount} skipped, {failureCount} failed");
                
                // Refresh the UI to reflect the moved packages and update filter counts
                if (successCount > 0)
                {
                    // Clear the package item cache to force re-evaluation of visibility filters
                    _packageItemCache.Clear();
                    
                    // Update the external destination filter counts
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        PopulateDestinationsFilterList();
                    });
                    
                    // Refresh the main package list to apply ShowInMainTable filtering
                    _ = UpdatePackageListAsync();
                }
            }
            catch (Exception ex)
            {
                SetStatus($"Error during move operation: {ex.Message}");
                DarkMessageBox.Show($"Error during move operation: {ex.Message}", UiText.Get("Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"Move operation error: {ex}");
            }
        }

        #endregion
    }
}

