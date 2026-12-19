using System;
using System.Globalization;
using System.Windows.Data;

namespace VPM
{
    // Keep the original filter keys for selection, sorting and persisted settings.
    public sealed class LocalizedLabelConverter : IMultiValueConverter, IValueConverter
    {
        public static string Label(string key) => !UiText.IsChinese ? key : key switch
        {
            "Packages" => "资源包", "Custom" => "自定义", "Presets" => "预设",
            "Loaded" => "已加载", "Available" => "可用", "Archived" => "已归档",
            "Latest" => "最新版本", "Old" => "旧版本", "Missing" => "缺失",
            "Whitelisted" => "白名单", "On-demand" => "按需加载",
            "Duplicates" or "Duplicate" => "重复包", "External" => "外部", "Local" => "本地",
            "Favorites" or "Favorite" => "收藏", "Hidden" => "已隐藏",
            "No Dependencies" => "无依赖", "No Dependents" => "无引用方",
            "Dependents (Custom)" => "自定义内容引用", "Outdated" => "过期",
            "In Playlists" => "已加入播放列表", "Not in Playlists" => "未加入播放列表",
            "All Time" => "全部时间", "Today" => "今天", "Past Week" => "最近一周",
            "Past Month" => "最近一个月", "Past 3 Months" => "最近三个月", "Past Year" => "最近一年",
            "Custom Range..." => "自定义范围…", "Tiny" => "微型", "Small" => "小型",
            "Medium" => "中型", "Large" => "大型", "All Packages" => "全部包",
            "⚠️ Damaged" => "⚠️ 损坏", "✓ Valid" => "✓ 正常", "Unrated" => "未评分",
            "Morphs" or "Morph" => "变形", "Hair" => "毛发", "Clothing" => "服装",
            "Scenes" or "Scene" => "场景", "Looks" or "Look" => "外观", "Poses" or "Pose" => "姿势",
            "Assets" or "Asset" => "资产", "Scripts" => "脚本", "Plugins" or "Plugin" => "插件",
            "SubScenes" or "SubScene" => "子场景", "Skins" or "Skin" => "皮肤",
            "Textures" => "贴图", "Animations" => "动画", "Appearance" or "Appearances" => "人物外观",
            "Audio" => "音频", "Other" or "Others" => "其他", "Unknown" => "未知",
            "General" => "通用", "Lighting" => "灯光", "Environment" => "环境",
            "Uncategorized" => "未分类", "Multiple" => "多种类型",
            "All" => "全部", "Hub And Dependencies" => "Hub 及其依赖", "Hub Only" => "仅 Hub",
            "Free" => "免费", "Paid" => "付费", "None" => "无", "Latest Update" => "最近更新",
            "Latest Release" or "Newest" => "最新发布", "Most Downloaded" or "Downloads" => "下载量",
            "Most Viewed" or "Views" => "浏览量", "Highest Rated" or "Rating" => "评分",
            "Most Loved" or "Most Liked" => "最受欢迎", "Title" => "标题", "Creator" => "作者",
            "Untagged" => "无标签", "No hub category" => "无 Hub 分类", "No hub tags" => "无 Hub 标签",
            "Unmatched" => "未匹配",
            "Name" => "名称", "Date" => "日期", "Size" => "大小", "Dependencies" => "依赖项",
            "Dependents" => "引用方", "Status" => "状态", "Count" => "数量", "Atoms" => "原子数",
            "Category" => "分类", "Subfolder" => "子目录",
            _ => key
        };

        public object Convert(object value, Type type, object parameter, CultureInfo culture)
            => value is string text ? Label(text) : value;

        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture)
            => throw new NotSupportedException();

        public object Convert(object[] values, Type type, object parameter, CultureInfo culture)
        {
            if (values[0] is Models.PackageItem package) return package.MetadataLine;
            if (!UiText.IsChinese || values[0] is not string text) return values[0];
            if (parameter is "Hub") return Label(text);
            if (values[1] is "VpbLookFilterList" or "VpbTagFilterList" or "VpbHubTagFilterList" or "VpbHubCategoryFilterList")
            {
                var index = text.LastIndexOf(" (", StringComparison.Ordinal);
                if (index < 0 || text[..index] is not ("Untagged" or "Unmatched" or "No hub tags" or "No hub category")) return text;
                return Label(text[..index]) + text[index..];
            }
            if (values[1] is not ("StatusFilterList" or "DateFilterList" or "ContentTypesList"
                or "FileSizeFilterList" or "DamagedFilterList" or "PlaylistsFilterList"
                or "VpbRatingFilterList" or "SceneStatusFilterList" or "SceneSourceFilterList"
                or "SceneTypeFilterList" or "SceneDateFilterList" or "SceneFileSizeFilterList"
                or "PresetCategoryFilterList" or "PresetStatusFilterList" or "PresetDateFilterList"
                or "PresetFileSizeFilterList")) return text;
            int i = text.LastIndexOf(" (", StringComparison.Ordinal);
            if (i < 0 || i + 2 >= text.Length || !char.IsDigit(text[i + 2])) return Label(text);
            return Label(text[..i]) + text[i..];
        }

        public object[] ConvertBack(object value, Type[] types, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
