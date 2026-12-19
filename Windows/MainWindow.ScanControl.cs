using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using VPM.Models;
using VPM.Services;
using VPM.Services.Vpb;

namespace VPM
{
    public partial class MainWindow
    {
        private ScanControlService _scanControl;

        private void EnsureScanControl()
        {
            var root = _settingsManager?.Settings?.SelectedFolder ?? _selectedFolder;
            if (string.IsNullOrEmpty(root) || _packageManager == null)
                return;
            if (_scanControl == null)
                _scanControl = new ScanControlService(root, _settingsManager.Settings, _packageManager, _packageFileManager);
            else
                _scanControl.UpdateVamRoot(root);
        }

        private bool IsWhitelistModeActive()
        {
            EnsureScanControl();
            return _scanControl?.IsWhitelistMode == true;
        }

        private void RefreshScanStatusChrome()
        {
            EnsureScanControl();
            var whitelist = _scanControl?.IsWhitelistMode == true;
            var vamRunning = _scanControl?.IsVaMRunning == true;

            if (StatusScanModeText != null)
            {
                if (!whitelist)
                    StatusScanModeText.Text = "扫描方式为移动文件";
                else if (_scanControl.Whitelist?.Enabled == true)
                    StatusScanModeText.Text = "扫描方式为白名单";
                else
                    StatusScanModeText.Text = "扫描已关闭";
            }

            if (StatusScanApplyText != null)
            {
                StatusScanApplyText.Visibility = whitelist && vamRunning ? Visibility.Visible : Visibility.Collapsed;
                StatusScanApplyText.Text = "下次启动生效";
            }

            if (StatusScanBudgetText != null)
            {
                if (whitelist)
                {
                    var budget = _scanControl.ComputeBudget();
                    StatusScanBudgetText.Text = budget.PackageCount > 0 ? budget.Format() : "";
                    StatusScanBudgetText.Visibility = string.IsNullOrEmpty(StatusScanBudgetText.Text)
                        ? Visibility.Collapsed : Visibility.Visible;
                }
                else
                {
                    StatusScanBudgetText.Text = "";
                    StatusScanBudgetText.Visibility = Visibility.Collapsed;
                }
            }
        }

        private async Task<bool> EnsureWhitelistLibraryAsync()
        {
            EnsureScanControl();
            if (_scanControl == null || !_scanControl.IsWhitelistMode)
                return false;

            _scanControl.EnsureSafeWhitelistFile();

            if (_settingsManager.Settings.WhitelistLibraryConsolidated)
            {
                _scanControl.ApplyStatuses();
                RefreshScanStatusChrome();
                return false;
            }

            var parked = _packageManager.PackageMetadata.Values.Count(m =>
                VarRepository.Contains(RepositoryFolder, m?.FilePath)
                && m.Status != "Archived");
            if (parked == 0)
            {
                _settingsManager.Settings.WhitelistLibraryConsolidated = true;
                _scanControl.ApplyStatuses();
                RefreshScanStatusChrome();
                return false;
            }

            var confirm = DarkMessageBox.Show(
                $"白名单模式将包保存在 AddonPackages 中。\n\n现在将 AllPackages 中的 {parked:N0} 个包移入 AddonPackages 吗？此操作只需执行一次。",
                "合并仓库",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                _settingsManager.Settings.ScanControlMode = ScanControlMode.FileMove;
                RefreshScanStatusChrome();
                return false;
            }

            ShowMainTableLoading("正在将包移入 AddonPackages…", parked);
            try
            {
                var progress = new Progress<(int done, int total, string name)>(p =>
                {
                    UpdateMainTableLoading(p.done, p.total, p.name);
                    SetStatus($"Consolidating {p.done}/{p.total}...");
                });
                await _scanControl.ConsolidateAllPackagesAsync(progress);
                _settingsManager.Settings.WhitelistLibraryConsolidated = true;
                _packageFileManager?.InvalidatePackageIndex();
            }
            finally
            {
                HideMainTableLoading();
            }
            return true;
        }

        private bool TryWhitelistInclude(IEnumerable<PackageItem> packages, bool withDeps, bool exclusive = false)
        {
            EnsureScanControl();
            if (_scanControl?.IsWhitelistMode != true) return false;
            var keys = packages.Select(p => p.MetadataKey).Where(k => !string.IsNullOrEmpty(k)).ToList();
            try
            {
                var report = _scanControl.Include(keys, exclusive, withDeps);
                ApplyWhitelistStatusesToUi();
                SetStatus(withDeps ? "已将包及其依赖加入扫描列表" : "已加入扫描列表");
                ReportWhitelistProblems(report);
                return true;
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show(ex.Message, "扫描列表", MessageBoxButton.OK, MessageBoxImage.Warning);
                return true;
            }
        }

        private async Task<(bool success, int missingCount)> WhitelistIncludeWithDependenciesAsync(List<string> packageNames, bool interactive)
        {
            EnsureScanControl();
            if (_scanControl?.IsWhitelistMode != true)
                return (false, 0);

            var missingCount = _scanControl.CountMissingDependencies(packageNames);

            await CopyExternalPackagesForWhitelistAsync(packageNames);

            try
            {
                var report = _scanControl.Include(packageNames, exclusive: false, withDeps: true);
                ApplyWhitelistStatusesToUi();
                SetStatus("已将包及其依赖加入扫描列表");
                if (interactive)
                    ReportWhitelistProblems(report);
                return (true, missingCount);
            }
            catch (Exception ex)
            {
                if (interactive)
                    DarkMessageBox.Show(ex.Message, "扫描列表", MessageBoxButton.OK, MessageBoxImage.Warning);
                SetStatus("扫描列表更新失败");
                return (false, missingCount);
            }
        }

        private async Task CopyExternalPackagesForWhitelistAsync(List<string> packageNames)
        {
            var metadata = _packageManager?.PackageMetadata;
            if (metadata == null || packageNames == null || _packageFileManager == null) return;

            var externals = new List<(string Name, string Path)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in packageNames)
            {
                if (string.IsNullOrWhiteSpace(name) || !seen.Add(name)) continue;
                if (!metadata.TryGetValue(name, out var meta) || meta == null) continue;
                if (!meta.IsExternal || string.IsNullOrEmpty(meta.FilePath)) continue;
                externals.Add((name, meta.FilePath));
            }

            if (externals.Count == 0) return;

            var copied = new List<string>();
            foreach (var (name, path) in externals)
            {
                try
                {
                    var result = await _packageFileManager.LoadPackageFromExternalPathAsync(name, path, suppressIndexUpdate: true);
                    if (result.success && !string.IsNullOrEmpty(result.filePath))
                        copied.Add(result.filePath);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[ScanControl] external copy failed for {name}: {ex.Message}");
                }
            }

            if (copied.Count > 0)
            {
                await (_imageManager?.BuildImageIndexFromVarsAsync(copied, forceRebuild: false) ?? Task.CompletedTask);
                _packageFileManager.InvalidatePackageIndex();
                SetStatus($"Copied {copied.Count} external package(s) into AddonPackages");
            }
        }

        private void ReportWhitelistProblems(WhitelistCompileReport report)
        {
            if (report == null || report.Unreachable.Count == 0) return;

            var preview = string.Join(Environment.NewLine, report.Unreachable.Take(10));
            if (report.Unreachable.Count > 10)
                preview += $"{Environment.NewLine}… and {report.Unreachable.Count - 10} more";

            DarkMessageBox.Show(
                $"{report.Unreachable.Count} package(s) were added to the scan set but VaM cannot load them: "
                + "their .var file is not in AddonPackages (parked in AllPackages, or in an external folder)."
                + Environment.NewLine + Environment.NewLine
                + preview
                + Environment.NewLine + Environment.NewLine
                + "Move them into AddonPackages first — a whitelist entry alone cannot reach them.",
                "Not in AddonPackages",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        private bool TryWhitelistExclude(IEnumerable<PackageItem> packages)
        {
            EnsureScanControl();
            if (_scanControl?.IsWhitelistMode != true) return false;
            var keys = packages.Select(p => p.MetadataKey).Where(k => !string.IsNullOrEmpty(k)).ToList();
            try
            {
                _scanControl.Exclude(keys);
                ApplyWhitelistStatusesToUi();
                SetStatus("已从扫描列表移除");
                return true;
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show(ex.Message, "扫描列表", MessageBoxButton.OK, MessageBoxImage.Warning);
                return true;
            }
        }

        private void ApplyWhitelistStatusesToUi()
        {
            _scanControl?.ApplyStatuses();
            if (_packageManager?.PackageMetadata == null) return;
            foreach (var pkg in Packages)
            {
                if (pkg == null) continue;
                if (_packageManager.PackageMetadata.TryGetValue(pkg.MetadataKey, out var meta) && meta != null)
                    pkg.Status = meta.Status;
            }
            RefreshDependencyRowStatuses();
            RefreshScanStatusChrome();
            UpdatePackageButtonBar();
            PopulateStatusFilterList();
        }

        private string ResolveDependencyMetadataKey(DependencyItem d)
        {
            if (d == null || string.IsNullOrEmpty(d.Name))
                return null;
            if (string.Equals(d.Name, "No dependencies", StringComparison.OrdinalIgnoreCase)
                || string.Equals(d.Name, "No dependents", StringComparison.OrdinalIgnoreCase))
                return null;
            if (d.Status?.StartsWith("#") == true)
                return null;

            var meta = _packageManager?.PackageMetadata;
            if (meta == null) return null;

            if (!string.IsNullOrEmpty(d.DisplayName) && meta.ContainsKey(d.DisplayName))
                return d.DisplayName;
            if (meta.ContainsKey(d.Name))
                return d.Name;

            return meta
                .Where(kvp =>
                {
                    var uid = $"{kvp.Value.CreatorName}.{kvp.Value.PackageName}";
                    return string.Equals(uid, d.Name, StringComparison.OrdinalIgnoreCase)
                        || kvp.Key.StartsWith(d.Name + ".", StringComparison.OrdinalIgnoreCase);
                })
                .OrderByDescending(kvp => kvp.Value.Version)
                .Select(kvp => kvp.Key)
                .FirstOrDefault();
        }

        private void RefreshDependencyRowStatuses()
        {
            if (Dependencies == null || _packageManager?.PackageMetadata == null) return;
            foreach (var d in Dependencies)
            {
                if (d.Status?.StartsWith("#") == true) continue;
                var lookup = !string.IsNullOrEmpty(d.DisplayName) ? d.DisplayName : d.Name;
                if (_scanControl?.IsWhitelistMode == true)
                {
                    d.Status = _scanControl.ResolveDisplayStatus(lookup);
                    continue;
                }
                var key = ResolveDependencyMetadataKey(d);
                if (key != null && _packageManager.PackageMetadata.TryGetValue(key, out var meta) && meta != null)
                    d.Status = meta.Status;
            }
            UpdateDependenciesButtonBar();
        }

        private bool TryWhitelistDependencies(IEnumerable<DependencyItem> deps, bool include)
        {
            EnsureScanControl();
            if (_scanControl?.IsWhitelistMode != true) return false;
            var keys = deps
                .Select(ResolveDependencyMetadataKey)
                .Where(k => !string.IsNullOrEmpty(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (keys.Count == 0) return false;
            try
            {
                WhitelistCompileReport report = null;
                if (include)
                    report = _scanControl.Include(keys, exclusive: false, withDeps: false);
                else
                    _scanControl.Exclude(keys);
                ApplyWhitelistStatusesToUi();
                ReportWhitelistProblems(report);
                SetStatus(include
                    ? $"Added {keys.Count} package(s) to scan set"
                    : $"Removed {keys.Count} package(s) from scan set");
                return true;
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show(ex.Message, "扫描列表", MessageBoxButton.OK, MessageBoxImage.Warning);
                return true;
            }
        }

        private HashSet<string> LoadVpbProtectedUids()
        {
            var set = VpbLockedPackagesStore.Load(_selectedFolder);
            try
            {
                using var db = new VpbLocalDbReader(_selectedFolder);
                foreach (var uid in db.LoadCleanupExclude())
                    set.Add(uid);
            }
            catch { }
            return set;
        }

        private List<T> FilterProtected<T>(IEnumerable<T> items, Func<T, string> uidOf, out int skipped)
        {
            var protectedUids = LoadVpbProtectedUids();
            skipped = 0;
            var kept = new List<T>();
            foreach (var item in items)
            {
                var uid = uidOf(item);
                if (!string.IsNullOrEmpty(uid) && protectedUids.Contains(uid))
                {
                    skipped++;
                    continue;
                }
                kept.Add(item);
            }
            return kept;
        }

        private void StatusScanModeText_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (StatusScanModeText?.ContextMenu == null) return;
            StatusScanModeText.ContextMenu.PlacementTarget = StatusScanModeText;
            StatusScanModeText.ContextMenu.IsOpen = true;
        }

        private void SetScanControlMode_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem item || item.Tag is not string tag) return;
            if (!Enum.TryParse<ScanControlMode>(tag, out var mode)) return;
            if (mode != ScanControlMode.FileMove && !string.IsNullOrEmpty(_settingsManager.Settings.VarRepositoryFolder))
            {
                MessageBox.Show(this, "自定义仓库使用文件移动模式。使用白名单前，请先恢复默认仓库。", "扫描模式");
                return;
            }
            _settingsManager.Settings.ScanControlMode = mode;
            if (mode != ScanControlMode.FileMove)
                _settingsManager.Settings.WhitelistLibraryConsolidated = false;
            EnsureScanControl();
            RefreshScanStatusChrome();
            _ = EnsureWhitelistLibraryAsync();
            ApplyWhitelistStatusesToUi();
        }

        private void PromoteOnDemandHits_Click(object sender, RoutedEventArgs e)
        {
            EnsureScanControl();
            if (_scanControl?.IsWhitelistMode != true)
            {
                DarkMessageBox.Show("此功能需要安装 VPB 并启用白名单模式。", "加入扫描列表", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Dictionary<string, PackageUsageRow> usage;
            try
            {
                using var db = new VpbLocalDbReader(_selectedFolder);
                usage = db.LoadUsage();
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show("读取 VPB 数据库失败 " + ex.Message, "加入扫描列表", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var hot = usage.Values
                .Where(r => r.OnDemandHits > 0 && !_scanControl.IsInScanSet(r.Uid,
                    _packageManager.PackageMetadata.TryGetValue(r.Uid, out var m) ? m : null))
                .OrderByDescending(r => r.OnDemandHits)
                .Take(80)
                .ToList();

            if (hot.Count == 0)
            {
                DarkMessageBox.Show("扫描列表以外没有按需加载的记录。", "加入扫描列表", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var preview = string.Join("\n", hot.Take(12).Select(r => $"{r.Uid}  ×{r.OnDemandHits}"));
            if (hot.Count > 12) preview += $"\n… and {hot.Count - 12} more";
            var result = DarkMessageBox.Show(
                $"将 {hot.Count} 个经常按需加载的包加入扫描列表吗？\n\n{preview}",
                "加入扫描列表",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            var promoteReport = _scanControl.Include(hot.Select(r => r.Uid), exclusive: false, withDeps: false);
            ApplyWhitelistStatusesToUi();
            ReportWhitelistProblems(promoteReport);
        }

        private void IncludeSceneInScan_Click(object sender, RoutedEventArgs e)
        {
            EnsureScanControl();
            if (_scanControl?.IsWhitelistMode != true)
            {
                DarkMessageBox.Show("加入场景需要安装 VPB 并启用白名单模式。", "扫描列表", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (ScenesDataGrid?.SelectedItem is not SceneItem scene)
            {
                DarkMessageBox.Show("请先选择场景。", "扫描列表", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var key = scene.SourcePackage;
            if (string.IsNullOrWhiteSpace(key))
                key = Path.GetFileNameWithoutExtension(scene.FilePath);
            if (string.IsNullOrWhiteSpace(key))
            {
                DarkMessageBox.Show("Could not resolve the scene's package UID.", "扫描列表", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                var report = _scanControl.Include(new[] { key }, exclusive: false, withDeps: true);
                ApplyWhitelistStatusesToUi();
                SetStatus($"Included scene + deps in scan set ({key})");
                ReportWhitelistProblems(report);
            }
            catch (Exception ex)
            {
                DarkMessageBox.Show(ex.Message, "扫描列表", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void LoadSceneInVaM_Click(object sender, RoutedEventArgs e)
        {
            if (ScenesDataGrid?.SelectedItem is not SceneItem scene)
            {
                DarkMessageBox.Show("请先选择场景。", "在 VaM 中加载", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var root = _settingsManager?.Settings?.SelectedFolder ?? _selectedFolder;
            var path = VpbScenePath.ToSceneValue(root, scene.FilePath) ?? scene.Name;
            if (string.IsNullOrEmpty(path))
            {
                DarkMessageBox.Show("无法解析 VPB 支持的场景路径。", "在 VaM 中加载", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!VpbCompanionClient.TryLoadScene(path))
                DarkMessageBox.Show("未连接 VaM。请先运行已安装 VPB 的 VaM。", "在 VaM 中加载", MessageBoxButton.OK, MessageBoxImage.Information);
            else
                SetStatus("已请求 VaM 加载场景");
        }
    }
}
