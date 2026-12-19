using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VPM.Models
{
    /// <summary>
    /// Represents a resource from the VaM Hub
    /// </summary>
    public class HubResource : INotifyPropertyChanged
    {
        [JsonPropertyName("resource_id")]
        public string ResourceId { get; set; }

        [JsonPropertyName("discussion_thread_id")]
        public string DiscussionThreadId { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; }

        [JsonPropertyName("tag_line")]
        public string TagLine { get; set; }

        [JsonPropertyName("version_string")]
        public string VersionString { get; set; }

        [JsonPropertyName("category")]
        public string Category { get; set; }  // "Free" or "Paid"

        public string PayTypeNormalized
        {
            get
            {
                var v = Category;
                if (string.IsNullOrWhiteSpace(v))
                    return null;
                return v.Trim();
            }
        }

        public bool IsPayTypeFree => string.Equals(PayTypeNormalized, "Free", StringComparison.OrdinalIgnoreCase);
        public bool IsPayTypePaid => string.Equals(PayTypeNormalized, "Paid", StringComparison.OrdinalIgnoreCase);

        public string PayTypeDisplay
        {
            get
            {
                if (IsPayTypeFree) return "🎁 Free";
                if (IsPayTypePaid) return "💰 Paid";
                return PayTypeNormalized ?? "";
            }
        }

        [JsonPropertyName("type")]
        public string Type { get; set; }  // "Scenes", "Looks", "Assets", etc.

        [JsonPropertyName("username")]
        public string Creator { get; set; }

        [JsonPropertyName("icon_url")]
        public string IconUrl { get; set; }

        [JsonPropertyName("image_url")]
        public string ImageUrl { get; set; }

        [JsonPropertyName("hubDownloadable")]
        [JsonConverter(typeof(FlexibleBoolConverter))]
        public bool HubDownloadable { get; set; }

        [JsonPropertyName("hubHosted")]
        [JsonConverter(typeof(FlexibleBoolConverter))]
        public bool HubHosted { get; set; }

        [JsonPropertyName("dependency_count")]
        [JsonConverter(typeof(FlexibleIntConverter))]
        public int DependencyCount { get; set; }

        [JsonPropertyName("download_count")]
        public string DownloadCountStr { get; set; }

        public int DownloadCount => int.TryParse(DownloadCountStr, out var count) ? count : 0;

        [JsonPropertyName("rating_count")]
        public string RatingCountStr { get; set; }

        public int RatingCount => int.TryParse(RatingCountStr, out var count) ? count : 0;

        [JsonPropertyName("rating_avg")]
        [JsonConverter(typeof(FlexibleFloatConverter))]
        public float RatingAvg { get; set; }

        [JsonPropertyName("last_update")]
        [JsonConverter(typeof(FlexibleLongConverter))]
        public long LastUpdateTimestamp { get; set; }

        public DateTime LastUpdate => LastUpdateTimestamp > 0 
            ? DateTimeOffset.FromUnixTimeSeconds(LastUpdateTimestamp).LocalDateTime 
            : DateTime.MinValue;

        [JsonPropertyName("hubFiles")]
        public List<HubFile> HubFiles { get; set; }

        [JsonPropertyName("tags")]
        [JsonConverter(typeof(FlexibleDictConverter))]
        public Dictionary<string, object> TagsDict { get; set; }

        // UI helper properties
        private bool _inLibrary;
        public bool InLibrary
        {
            get => _inLibrary;
            set
            {
                if (_inLibrary == value) return;
                _inLibrary = value;
                OnPropertyChanged(nameof(InLibrary));
                NotifyCardDownloadVisibilityChanged();
            }
        }

        private bool _updateAvailable;
        public bool UpdateAvailable
        {
            get => _updateAvailable;
            set
            {
                if (_updateAvailable == value) return;
                _updateAvailable = value;
                OnPropertyChanged(nameof(UpdateAvailable));
                NotifyCardDownloadVisibilityChanged();
            }
        }

        private string _updateMessage;
        public string UpdateMessage
        {
            get => _updateMessage;
            set { _updateMessage = value; OnPropertyChanged(nameof(UpdateMessage)); }
        }

        // Computed display properties for cards
        
        /// <summary>
        /// Formatted last update string (e.g., "2 days ago", "3 weeks ago", "Jan 15, 2024")
        /// </summary>
        public string LastUpdateDisplay
        {
            get
            {
                if (LastUpdateTimestamp <= 0) return "";
                var elapsed = DateTime.Now - LastUpdate;
                
                if (elapsed.TotalMinutes < 60)
                    return (UiText.IsChinese ? $"{(int)elapsed.TotalMinutes} 分钟前" : $"{(int)elapsed.TotalMinutes}m ago");
                if (elapsed.TotalHours < 24)
                    return (UiText.IsChinese ? $"{(int)elapsed.TotalHours} 小时前" : $"{(int)elapsed.TotalHours}h ago");
                if (elapsed.TotalDays < 7)
                    return (UiText.IsChinese ? $"{(int)elapsed.TotalDays} 天前" : $"{(int)elapsed.TotalDays}d ago");
                if (elapsed.TotalDays < 30)
                    return (UiText.IsChinese ? $"{(int)(elapsed.TotalDays / 7)} 周前" : $"{(int)(elapsed.TotalDays / 7)}w ago");
                if (elapsed.TotalDays < 365)
                    return LastUpdate.ToString(UiText.Get("MMMD"));
                return LastUpdate.ToString("yyyy-MM-dd");
            }
        }

        /// <summary>
        /// Whether this was updated recently (within 7 days)
        /// </summary>
        public bool IsRecentlyUpdated => LastUpdateTimestamp > 0 && (DateTime.Now - LastUpdate).TotalDays <= 7;

        /// <summary>
        /// Rating display with count (e.g., "4.5 (127)")
        /// </summary>
        public string RatingDisplay => RatingCount > 0 ? $"{RatingAvg:F1} ({RatingCount})" : $"{RatingAvg:F1}";

        /// <summary>
        /// Whether this has dependencies
        /// </summary>
        public bool HasDependencies => DependencyCount > 0;

        /// <summary>
        /// Whether dependency count should be shown on cards (external packages don't expose listable deps).
        /// </summary>
        public bool ShowsDependencyCount => HasDependencies && !IsExternallyHosted;

        private bool _cardDownloadStatusReady;
        /// <summary>
        /// True after library/dep status evaluation — prevents download button flash on page load.
        /// </summary>
        public bool CardDownloadStatusReady
        {
            get => _cardDownloadStatusReady;
            set
            {
                if (_cardDownloadStatusReady == value) return;
                _cardDownloadStatusReady = value;
                OnPropertyChanged(nameof(CardDownloadStatusReady));
                NotifyCardDownloadVisibilityChanged();
            }
        }

        /// <summary>
        /// True when main package missing/outdated, or known missing deps remain.
        /// </summary>
        public bool NeedsCardDownload =>
            !InLibrary || UpdateAvailable || (DependencyStatusResolved && MissingDependencyCount > 0);

        /// <summary>
        /// Idle download icon — Free + Hub downloadable + status ready + something to fetch.
        /// </summary>
        public bool ShowsCardDownloadAll =>
            HubDownloadable && IsPayTypeFree && CardDownloadStatusReady && NeedsCardDownload && !IsCardDownloading;

        /// <summary>
        /// Download icon or in-progress ring container on the card image.
        /// </summary>
        public bool ShowsCardDownloadChrome =>
            HubDownloadable && IsPayTypeFree && (IsCardDownloading || (CardDownloadStatusReady && NeedsCardDownload));

        private bool _isCardDownloading;
        public bool IsCardDownloading
        {
            get => _isCardDownloading;
            set
            {
                if (_isCardDownloading == value) return;
                _isCardDownloading = value;
                OnPropertyChanged(nameof(IsCardDownloading));
                NotifyCardDownloadVisibilityChanged();
            }
        }

        private double _cardDownloadProgress;
        public double CardDownloadProgress
        {
            get => _cardDownloadProgress;
            set
            {
                if (Math.Abs(_cardDownloadProgress - value) < 0.01) return;
                _cardDownloadProgress = value;
                OnPropertyChanged(nameof(CardDownloadProgress));
                OnPropertyChanged(nameof(CardDownloadProgressText));
            }
        }

        public string CardDownloadProgressText =>
            CardDownloadProgress <= 0 ? "…" : $"{Math.Clamp((int)CardDownloadProgress, 0, 100)}";

        private void NotifyCardDownloadVisibilityChanged()
        {
            OnPropertyChanged(nameof(NeedsCardDownload));
            OnPropertyChanged(nameof(ShowsCardDownloadAll));
            OnPropertyChanged(nameof(ShowsCardDownloadChrome));
        }

        /// <summary>
        /// Dependency count display (e.g., "3 deps") — used before install status is resolved.
        /// </summary>
        public string DependencyDisplay => DependencyCount > 0 ? $"{DependencyCount} dep{(DependencyCount > 1 ? "s" : "")}" : "";

        private int _installedDependencyCount;
        public int InstalledDependencyCount
        {
            get => _installedDependencyCount;
            set
            {
                if (_installedDependencyCount == value) return;
                _installedDependencyCount = value;
                OnPropertyChanged(nameof(InstalledDependencyCount));
                NotifyDependencyStatusDisplayChanged();
            }
        }

        private int _missingDependencyCount;
        public int MissingDependencyCount
        {
            get => _missingDependencyCount;
            set
            {
                if (_missingDependencyCount == value) return;
                _missingDependencyCount = value;
                OnPropertyChanged(nameof(MissingDependencyCount));
                NotifyDependencyStatusDisplayChanged();
            }
        }

        private bool _dependencyStatusResolved;
        public bool DependencyStatusResolved
        {
            get => _dependencyStatusResolved;
            set
            {
                if (_dependencyStatusResolved == value) return;
                _dependencyStatusResolved = value;
                OnPropertyChanged(nameof(DependencyStatusResolved));
                NotifyDependencyStatusDisplayChanged();
            }
        }

        public bool DependencyStatusPending => ShowsDependencyCount && !DependencyStatusResolved;
        public bool HasInstalledDependencies => InstalledDependencyCount > 0;
        public bool HasMissingDependencies => MissingDependencyCount > 0;
        public bool AllDependenciesInstalled => DependencyStatusResolved && InstalledDependencyCount > 0 && MissingDependencyCount == 0;
        public bool ShowsSplitDependencyCounts => DependencyStatusResolved && InstalledDependencyCount > 0 && MissingDependencyCount > 0;

        public string DependencyStatusToolTip
        {
            get
            {
                if (!ShowsDependencyCount)
                    return "Number of dependencies required";
                if (!DependencyStatusResolved)
                    return $"{DependencyCount} dependenc{(DependencyCount == 1 ? "y" : "ies")} (checking library…)";
                if (AllDependenciesInstalled)
                    return $"All {InstalledDependencyCount} dependencies installed";
                if (InstalledDependencyCount == 0)
                    return $"{MissingDependencyCount} missing dependenc{(MissingDependencyCount == 1 ? "y" : "ies")}";
                return $"{InstalledDependencyCount} installed, {MissingDependencyCount} missing";
            }
        }

        private void NotifyDependencyStatusDisplayChanged()
        {
            OnPropertyChanged(nameof(DependencyStatusPending));
            OnPropertyChanged(nameof(HasInstalledDependencies));
            OnPropertyChanged(nameof(HasMissingDependencies));
            OnPropertyChanged(nameof(AllDependenciesInstalled));
            OnPropertyChanged(nameof(ShowsSplitDependencyCounts));
            OnPropertyChanged(nameof(DependencyStatusToolTip));
            NotifyCardDownloadVisibilityChanged();
        }

        /// <summary>
        /// Total file size of all hub files in bytes
        /// </summary>
        public long TotalFileSize => HubFiles?.Count > 0 ? HubFiles.Sum(f => f.FileSize) : 0;

        /// <summary>
        /// Formatted total file size (e.g., "45.2 MB")
        /// </summary>
        public string FileSizeDisplay
        {
            get
            {
                var bytes = TotalFileSize;
                if (bytes <= 0) return "";
                
                string[] sizes = { "B", "KB", "MB", "GB" };
                int order = 0;
                double size = bytes;
                while (size >= 1024 && order < sizes.Length - 1)
                {
                    order++;
                    size /= 1024;
                }
                return $"{size:0.#} {sizes[order]}";
            }
        }

        /// <summary>
        /// License type from first hub file
        /// </summary>
        public string LicenseType => HubFiles?.Count > 0 ? HubFiles[0].LicenseType : null;

        /// <summary>
        /// Whether this is externally hosted (not directly downloadable from Hub)
        /// </summary>
        public bool IsExternallyHosted => !HubDownloadable;

        /// <summary>
        /// List of tag names from the resource
        /// </summary>
        public List<string> TagsList
        {
            get
            {
                if (TagsDict == null || TagsDict.Count == 0)
                    return new List<string>();
                
                // Filter out null/empty values and return keys
                return TagsDict
                    .Where(kvp => kvp.Value != null && !string.IsNullOrEmpty(kvp.Value.ToString()))
                    .Select(kvp => kvp.Key)
                    .ToList();
            }
        }

        /// <summary>
        /// Whether this resource has tags
        /// </summary>
        public bool HasTags => TagsList.Count > 0;

        /// <summary>
        /// Package name derived from the first hub file
        /// </summary>
        public string PackageName => HubFiles?.Count > 0 ? HubFiles[0].PackageName : Title;

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>
    /// Represents a file within a Hub resource
    /// </summary>
    public class HubFile
    {
        [JsonPropertyName("filename")]
        public string Filename { get; set; }

        [JsonPropertyName("file_size")]
        public string FileSizeStr { get; set; }

        public long FileSize => long.TryParse(FileSizeStr, out var size) ? size : 0;

        [JsonPropertyName("downloadUrl")]
        public string DownloadUrl { get; set; }

        [JsonPropertyName("urlHosted")]
        public string UrlHosted { get; set; }

        [JsonPropertyName("licenseType")]
        public string LicenseType { get; set; }

        [JsonPropertyName("version")]
        public string Version { get; set; }

        [JsonPropertyName("latest_version")]
        public string LatestVersion { get; set; }

        [JsonPropertyName("latestUrl")]
        public string LatestUrl { get; set; }

        [JsonPropertyName("promotional_link")]
        public string PromotionalLink { get; set; }

        // Computed properties
        public string EffectiveDownloadUrl => !string.IsNullOrEmpty(DownloadUrl) && DownloadUrl != "null" 
            ? DownloadUrl 
            : UrlHosted;

        public string PackageName => Filename?.Replace(".var", "") ?? "";
    }

    /// <summary>
    /// Represents detailed information about a Hub resource
    /// </summary>
    public class HubResourceDetail : HubResource
    {
        [JsonPropertyName("download_url")]
        public string ExternalDownloadUrl { get; set; }

        [JsonPropertyName("promotional_link")]
        public string PromotionalLink { get; set; }

        [JsonPropertyName("dependencies")]
        public Dictionary<string, List<HubFile>> Dependencies { get; set; }

        [JsonPropertyName("review_count")]
        [JsonConverter(typeof(FlexibleIntConverter))]
        public int ReviewCount { get; set; }

        [JsonPropertyName("update_count")]
        [JsonConverter(typeof(FlexibleIntConverter))]
        public int UpdateCount { get; set; }

        // Computed URLs
        public string OverviewUrl => $"https://hub.virtamate.com/resources/{ResourceId}/overview-panel";
        public string UpdatesUrl => $"https://hub.virtamate.com/resources/{ResourceId}/updates-panel";
        public string ReviewsUrl => $"https://hub.virtamate.com/resources/{ResourceId}/review-panel";
        public string HistoryUrl => $"https://hub.virtamate.com/resources/{ResourceId}/history-panel";
        public string DiscussionUrl => !string.IsNullOrEmpty(DiscussionThreadId) 
            ? $"https://hub.virtamate.com/threads/{DiscussionThreadId}/discussion-panel" 
            : null;
    }

    /// <summary>
    /// Direct and indirect dependency resolution results.
    /// </summary>
    public sealed class HubDependencyResolution
    {
        public Dictionary<string, List<HubFile>> DirectDependencies { get; set; }
        public Dictionary<string, List<HubFile>> IndirectDependencies { get; set; }
    }

    /// <summary>
    /// Search parameters for Hub API
    /// </summary>
    public class HubSearchParams
    {
        public int Page { get; set; } = 1;
        public int PerPage { get; set; } = 24;
        public string Search { get; set; } = "";
        public string Location { get; set; } = "All";  // "All", "Hub Only", "Hub And Dependencies", etc.
        public string PayType { get; set; } = "Free";  // "All", "Free", "Paid"
        public string Category { get; set; } = "All";  // "All", "Scenes", "Looks", "Assets", etc.
        public string Creator { get; set; } = "All";
        public string Tags { get; set; } = "All";
        public string Sort { get; set; } = "Latest Update";
        public string SortSecondary { get; set; } = "None";  // Secondary sort option
        public bool OnlyDownloadable { get; set; } = true;
    }

    /// <summary>
    /// Response from Hub search API
    /// </summary>
    public class HubSearchResponse
    {
        [JsonPropertyName("status")]
        public string Status { get; set; }

        [JsonPropertyName("error")]
        public string Error { get; set; }

        [JsonPropertyName("pagination")]
        public HubPagination Pagination { get; set; }

        [JsonPropertyName("resources")]
        public List<HubResource> Resources { get; set; }

        public bool IsSuccess => Status == "success";
    }

    /// <summary>
    /// Pagination info from Hub API
    /// </summary>
    public class HubPagination
    {
        [JsonPropertyName("total_found")]
        [JsonConverter(typeof(FlexibleIntConverter))]
        public int TotalFound { get; set; }

        [JsonPropertyName("total_pages")]
        [JsonConverter(typeof(FlexibleIntConverter))]
        public int TotalPages { get; set; }
    }

    /// <summary>
    /// Response from Hub resource detail API
    /// </summary>
    public class HubResourceDetailResponse
    {
        [JsonPropertyName("status")]
        public string Status { get; set; }

        [JsonPropertyName("error")]
        public string Error { get; set; }

        // The detail fields are at root level, not nested
        public HubResourceDetail Resource { get; set; }

        public bool IsSuccess => Status == "success";
    }

    /// <summary>
    /// Hub filter options (categories, types, sort options, etc.)
    /// </summary>
    public class HubFilterOptions
    {
        [JsonPropertyName("location")]
        public List<string> Locations { get; set; }

        [JsonPropertyName("category")]
        public List<string> Categories { get; set; }

        [JsonPropertyName("type")]
        public List<string> Types { get; set; }

        [JsonPropertyName("sort")]
        public List<string> SortOptions { get; set; }

        [JsonPropertyName("users")]
        public Dictionary<string, object> Users { get; set; }

        [JsonPropertyName("tags")]
        public Dictionary<string, object> Tags { get; set; }

        [JsonPropertyName("last_update")]
        public string LastUpdate { get; set; }
    }

    /// <summary>
    /// Response from Hub findPackages API
    /// </summary>
    public class HubFindPackagesResponse
    {
        [JsonPropertyName("status")]
        public string Status { get; set; }

        [JsonPropertyName("error")]
        public string Error { get; set; }

        [JsonPropertyName("packages")]
        public Dictionary<string, HubFile> Packages { get; set; }

        public bool IsSuccess => Status == "success";
    }

    /// <summary>
    /// Information about a package available for download from Hub
    /// </summary>
    public class HubPackageInfo
    {
        public string PackageName { get; set; }
        public string DownloadUrl { get; set; }
        public string LatestUrl { get; set; }
        public long FileSize { get; set; }
        public string LicenseType { get; set; }
        public string ResourceId { get; set; }
        public bool IsDependency { get; set; }
        public bool NotOnHub { get; set; }
        public int Version { get; set; }
        public int LatestVersion { get; set; }
    }

    /// <summary>
    /// Download progress for Hub packages
    /// </summary>
    public class HubDownloadProgress
    {
        public string PackageName { get; set; }
        public float Progress { get; set; }
        public long DownloadedBytes { get; set; }
        public long TotalBytes { get; set; }
        public bool IsQueued { get; set; }
        public bool IsDownloading { get; set; }
        public bool IsCompleted { get; set; }
        public bool HasError { get; set; }
        public string ErrorMessage { get; set; }
    }

    /// <summary>
    /// JSON converter that handles int values that may come as strings or numbers
    /// </summary>
    public class FlexibleIntConverter : JsonConverter<int>
    {
        public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            try
            {
                if (reader.TokenType == JsonTokenType.Number)
                {
                    return reader.GetInt32();
                }
                else if (reader.TokenType == JsonTokenType.String)
                {
                    var str = reader.GetString();
                    if (int.TryParse(str, out var result))
                    {
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"FlexibleIntConverter error: {ex.Message}");
            }
            return 0;
        }

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
        {
            writer.WriteNumberValue(value);
        }
    }

    /// <summary>
    /// JSON converter that handles boolean values that may come as strings ("true"/"false", "1"/"0", "Y"/"N")
    /// </summary>
    public class FlexibleBoolConverter : JsonConverter<bool>
    {
        public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            try
            {
                if (reader.TokenType == JsonTokenType.True)
                    return true;
                if (reader.TokenType == JsonTokenType.False)
                    return false;
                if (reader.TokenType == JsonTokenType.Number)
                    return reader.GetInt32() != 0;
                if (reader.TokenType == JsonTokenType.String)
                {
                    var str = reader.GetString()?.ToLowerInvariant();
                    return str == "true" || str == "1" || str == "y" || str == "yes";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"FlexibleBoolConverter error: {ex.Message}");
            }
            return false;
        }

        public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options)
        {
            writer.WriteBooleanValue(value);
        }
    }

    /// <summary>
    /// JSON converter that handles long values that may come as strings or numbers
    /// </summary>
    public class FlexibleLongConverter : JsonConverter<long>
    {
        public override long Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            try
            {
                if (reader.TokenType == JsonTokenType.Number)
                {
                    return reader.GetInt64();
                }
                else if (reader.TokenType == JsonTokenType.String)
                {
                    var str = reader.GetString();
                    if (long.TryParse(str, out var result))
                    {
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"FlexibleLongConverter error: {ex.Message}");
            }
            return 0L;
        }

        public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options)
        {
            writer.WriteNumberValue(value);
        }
    }

    /// <summary>
    /// JSON converter that handles float values that may come as strings or numbers
    /// </summary>
    public class FlexibleFloatConverter : JsonConverter<float>
    {
        public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            try
            {
                if (reader.TokenType == JsonTokenType.Number)
                {
                    return reader.GetSingle();
                }
                else if (reader.TokenType == JsonTokenType.String)
                {
                    var str = reader.GetString();
                    if (float.TryParse(str, out var result))
                    {
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"FlexibleFloatConverter error: {ex.Message}");
            }
            return 0f;
        }

        public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
        {
            writer.WriteNumberValue(value);
        }
    }

    /// <summary>
    /// JSON converter that handles Dictionary values that may come in various formats.
    /// Used for Hub resource tags which can be an object, array, or comma-separated string.
    /// </summary>
    public class FlexibleDictConverter : JsonConverter<Dictionary<string, object>>
    {
        public override Dictionary<string, object> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            try
            {
                // Explicit JSON null
                if (reader.TokenType == JsonTokenType.Null)
                {
                    return null;
                }

                // Parse the full value so we reliably consume all tokens
                using var doc = JsonDocument.ParseValue(ref reader);
                var root = doc.RootElement;
                var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

                switch (root.ValueKind)
                {
                    case JsonValueKind.Object:
                        // Typical Hub format for tag dictionaries: { "Tag1": 123, "Tag2": 45, ... }
                        foreach (var prop in root.EnumerateObject())
                        {
                            if (!string.IsNullOrWhiteSpace(prop.Name))
                            {
                                dict[prop.Name] = true;
                            }
                        }
                        break;

                    case JsonValueKind.Array:
                        // Handle ["Tag1", "Tag2", ...] or array of objects with a name field
                        foreach (var element in root.EnumerateArray())
                        {
                            if (element.ValueKind == JsonValueKind.String)
                            {
                                var tag = element.GetString();
                                if (!string.IsNullOrWhiteSpace(tag))
                                    dict[tag.Trim()] = true;
                            }
                            else if (element.ValueKind == JsonValueKind.Object)
                            {
                                // Fallback: try common fields like "name" or "tag"
                                if (element.TryGetProperty("name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
                                {
                                    var tag = nameProp.GetString();
                                    if (!string.IsNullOrWhiteSpace(tag))
                                        dict[tag.Trim()] = true;
                                }
                                else if (element.TryGetProperty("tag", out var tagProp) && tagProp.ValueKind == JsonValueKind.String)
                                {
                                    var tag = tagProp.GetString();
                                    if (!string.IsNullOrWhiteSpace(tag))
                                        dict[tag.Trim()] = true;
                                }
                            }
                        }
                        break;

                    case JsonValueKind.String:
                        // Handle "Tag1, Tag2, Tag3"
                        var str = root.GetString();
                        if (!string.IsNullOrWhiteSpace(str))
                        {
                            var parts = str.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                            foreach (var part in parts)
                            {
                                var tag = part.Trim();
                                if (!string.IsNullOrWhiteSpace(tag))
                                    dict[tag] = true;
                            }
                        }
                        break;
                }

                return dict;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"FlexibleDictConverter error: {ex.Message}");
                return new Dictionary<string, object>();
            }
        }

        public override void Write(Utf8JsonWriter writer, Dictionary<string, object> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            if (value != null)
            {
                foreach (var kvp in value)
                {
                    writer.WritePropertyName(kvp.Key);
                    writer.WriteNullValue();
                }
            }
            writer.WriteEndObject();
        }
    }
}
