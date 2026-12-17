using MaterialDesignThemes.Wpf;
using System;
using System.Windows;
using System.Windows.Controls;

namespace Melody
{
    public partial class MainWindow
    {
        private void Minimize_Click(object sender, RoutedEventArgs e) { SystemCommands.MinimizeWindow(this); }
        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }
        private void Close_Click(object sender, RoutedEventArgs e) { Close(); }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowFrame == null) return;
            bool maximized = WindowState == WindowState.Maximized;
            // WindowChrome 最大化时系统在工作区外保留缩放边框，给内容留出空间。
            WindowFrame.Margin = maximized ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
            MaximizeIcon.Kind = maximized ? PackIconKind.WindowRestore : PackIconKind.WindowMaximize;
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (AlbumColumn == null || HeroCard == null || ArtworkFrame == null) return;
            bool compact = ActualWidth < 1230;
            SidebarColumn.Width = new GridLength(compact ? 180 : 204);
            NowPlayingColumn.Width = new GridLength(compact ? 272 : 302);
            bool shortWindow = ActualHeight < 790;
            HeroCard.Height = shortWindow ? 128 : 160;
            HeroCard.Margin = new Thickness(0, shortWindow ? 16 : 23, 0, shortWindow ? 16 : 23);
            ArtworkFrame.Height = shortWindow ? 184 : 226;
        }

        private void SongGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (SongGrid == null || AlbumColumn == null || SongGrid.ActualWidth <= 0) return;
            bool compact = ActualWidth < 1230;
            AlbumColumn.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            // 预留滚动条及行边框的宽度。显式分配可避免 WPF 在隐藏列时
            // 将星号列错误压缩至 MinWidth，且不影响右侧时长和收藏按钮。
            double flexible = Math.Max(220, SongGrid.ActualWidth - 14 - 61 - 42 - 78);
            SongGrid.Columns[0].Width = new DataGridLength(flexible * (compact ? 0.62 : 0.5));
            SongGrid.Columns[1].Width = new DataGridLength(flexible * (compact ? 0.38 : 0.25));
            if (!compact) AlbumColumn.Width = new DataGridLength(flexible * 0.25);
        }

        private void UpdateEmptyState(int visibleCount)
        {
            if (EmptyState == null) return;
            EmptyState.Visibility = visibleCount == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (visibleCount != 0) return;
            bool searching = !string.IsNullOrWhiteSpace(SearchBox.Text);
            bool firstImport = !searching && ActivePage == AllPage && songs.Count == 0;
            EmptyImportButton.Visibility = firstImport ? Visibility.Visible : Visibility.Collapsed;
            EmptyPlaylistAddButton.Visibility = !searching && ActivePlaylist != null ? Visibility.Visible : Visibility.Collapsed;
            if (searching)
            {
                EmptyTitle.Text = "没有找到这首歌";
                EmptyHint.Text = "试试其他关键词，或清空搜索查看当前列表。";
            }
            else if (ActivePage == FavoritesPage)
            {
                EmptyTitle.Text = "把心动的旋律留在这里";
                EmptyHint.Text = "点击歌曲旁的爱心，就能在这里找到它。";
            }
            else if (ActivePage == RecentPage)
            {
                EmptyTitle.Text = "最近听过的歌，会在这里相遇";
                EmptyHint.Text = "从本地音乐中播放一首，开始记录你的聆听。";
            }
            else if (ActivePlaylist != null)
            {
                EmptyTitle.Text = "为这个歌单添一首歌";
                EmptyHint.Text = "点击下方按钮，从已有的本地音乐中选择歌曲。";
            }
            else
            {
                EmptyTitle.Text = "你的音乐故事，从这里开始";
                EmptyHint.Text = "导入电脑里的 MP3 或 WAV，开始一段只属于你的旋律。";
            }
        }
    }
}
