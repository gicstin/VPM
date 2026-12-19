using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using VPM.Services;

namespace VPM
{
    public partial class ConfirmArchiveWindow : Window
    {
        public bool ArchiveAll { get; private set; } = false;
        private int _selectedCount;
        private int _totalOldCount;

        public ConfirmArchiveWindow(int selectedCount, string destinationPath, int totalOldCount)
        {
            InitializeComponent();
            Loaded += (s, e) => DarkTitleBarHelper.Apply(this);
            
            _selectedCount = selectedCount;
            _totalOldCount = totalOldCount;
            
            var message = (UiText.IsChinese ? $"归档选中的 {selectedCount} 个旧版本包吗？\n\n" : $"Archive {selectedCount} selected old version package(s)?\n\n") +
                         (UiText.IsChinese ? $"这些包将移到以下目录\n" : $"These packages will be moved to:\n") +
                         $"{destinationPath}\n\n" +
                         (UiText.IsChinese ? $"确定继续吗？" : $"Do you want to continue?");
            
            MessageTextBlock.Text = message;
            
            // Update Archive All button text
            if (totalOldCount > selectedCount)
            {
                ArchiveAllButton.Content = (UiText.IsChinese ? $"归档全部旧版 ({totalOldCount})" : $"Archive All Old ({totalOldCount})");
                ArchiveAllButton.ToolTip = (UiText.IsChinese ? $"归档全部 {totalOldCount} 个旧版本包" : $"Archive all {totalOldCount} old version packages");
            }
            else
            {
                ArchiveAllButton.Visibility = Visibility.Collapsed;
            }
        }

        private void ArchiveButton_Click(object sender, RoutedEventArgs e)
        {
            ArchiveAll = false;
            DialogResult = true;
            Close();
        }

        private void ArchiveAllButton_Click(object sender, RoutedEventArgs e)
        {
            ArchiveAll = true;
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - e.Delta);
                e.Handled = true;
            }
        }
    }
}