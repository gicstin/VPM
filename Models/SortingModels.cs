using System;
using System.ComponentModel;

namespace VPM.Models
{
    /// <summary>
    /// Sorting options for the main package table
    /// </summary>
    public enum PackageSortOption
    {
        [Description("名称")]
        Name,
        [Description("日期")]
        Date,
        [Description("大小")]
        Size,
        [Description("依赖项")]
        Dependencies,
        [Description("引用方")]
        Dependents,
        [Description("状态")]
        Status,
        [Description("变形")]
        Morphs,
        [Description("毛发")]
        Hair,
        [Description("服装")]
        Clothing,
        [Description("场景")]
        Scenes,
        [Description("外观")]
        Looks,
        [Description("姿势")]
        Poses,
        [Description("资产")]
        Assets,
        [Description("脚本")]
        Scripts,
        [Description("插件")]
        Plugins,
        [Description("子场景")]
        SubScenes,
        [Description("皮肤")]
        Skins
    }

    /// <summary>
    /// Sorting options for the scene table
    /// </summary>
    public enum SceneSortOption
    {
        [Description("名称")]
        Name,
        [Description("日期")]
        Date,
        [Description("大小")]
        Size,
        [Description("依赖项")]
        Dependencies,
        [Description("原子数")]
        Atoms
    }

    /// <summary>
    /// Sorting options for the presets table
    /// </summary>
    public enum PresetSortOption
    {
        [Description("名称")]
        Name,
        [Description("日期")]
        Date,
        [Description("大小")]
        Size,
        [Description("分类")]
        Category,
        [Description("子目录")]
        Subfolder,
        [Description("状态")]
        Status
    }

    /// <summary>
    /// Sorting options for the dependencies table
    /// </summary>
    public enum DependencySortOption
    {
        [Description("名称")]
        Name,
        [Description("状态")]
        Status
    }

    /// <summary>
    /// Sorting options for filter lists
    /// </summary>
    public enum FilterSortOption
    {
        [Description("名称")]
        Name,
        [Description("数量")]
        Count
    }

    /// <summary>
    /// Current sorting state for a table
    /// </summary>
    public class SortingState
    {
        public object CurrentSortOption { get; set; }
        public bool IsAscending { get; set; } = true;
        public DateTime LastSortTime { get; set; } = DateTime.Now;

        public SortingState()
        {
        }

        public SortingState(object sortOption, bool isAscending = true)
        {
            CurrentSortOption = sortOption;
            IsAscending = isAscending;
            LastSortTime = DateTime.Now;
        }
    }

    /// <summary>
    /// Serializable sorting state for persistence
    /// </summary>
    public class SerializableSortingState
    {
        public string SortOptionType { get; set; }
        public string SortOptionValue { get; set; }
        public bool IsAscending { get; set; } = true;

        public SerializableSortingState()
        {
        }

        public SerializableSortingState(string sortOptionType, string sortOptionValue, bool isAscending)
        {
            SortOptionType = sortOptionType;
            SortOptionValue = sortOptionValue;
            IsAscending = isAscending;
        }
    }

    /// <summary>
    /// Extension methods for sorting enums
    /// </summary>
    public static class SortingExtensions
    {
        public static string GetDescription(this Enum value)
        {
            var field = value.GetType().GetField(value.ToString());
            var attribute = (DescriptionAttribute)Attribute.GetCustomAttribute(field, typeof(DescriptionAttribute));
            return attribute?.Description ?? value.ToString();
        }

        public static string GetDisplayText(this Enum value, bool isAscending)
        {
            var baseDescription = value.GetDescription();
            var direction = isAscending ? "↑" : "↓";
            return $"{baseDescription} {direction}";
        }
    }
}

