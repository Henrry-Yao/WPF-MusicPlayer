using Melody.Models;
using Melody.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Melody
{
    public partial class MainWindow
    {
        public static readonly DependencyProperty RowRemoveTextProperty = DependencyProperty.Register(
            "RowRemoveText", typeof(string), typeof(MainWindow), new PropertyMetadata("删除"));
        public static readonly DependencyProperty RemoveActionTextProperty = DependencyProperty.Register(
            "RemoveActionText", typeof(string), typeof(MainWindow), new PropertyMetadata("从音乐库删除"));
        public string RowRemoveText { get { return (string)GetValue(RowRemoveTextProperty); } private set { SetValue(RowRemoveTextProperty, value); } }
        public string RemoveActionText { get { return (string)GetValue(RemoveActionTextProperty); } private set { SetValue(RemoveActionTextProperty, value); } }

        private void UpdateLibraryActions()
        {
            RemoveActionText = ActivePlaylist != null ? "移出歌单" : ActivePage == FavoritesPage ? "取消收藏" :
                ActivePage == RecentPage ? "删除播放记录" : "从音乐库删除";
            RowRemoveText = ActivePage == AllPage ? "删除" : ActivePage == RecentPage ? "删除记录" : RemoveActionText;
            RemoveButton.Content = RemoveActionText;
            RemoveButton.IsEnabled = SongGrid.SelectedItem is Song;
            RemoveButton.ToolTip = RemoveActionText + "（选中的歌曲）";
            PageRemoveMenu.Header = RemoveActionText;
            LibraryRemoveMenu.Visibility = ActivePage == AllPage ? Visibility.Collapsed : Visibility.Visible;
            PlaylistAddButton.Visibility = ActivePlaylist == null ? Visibility.Collapsed : Visibility.Visible;
            AddToPlaylistButton.Visibility = ActivePlaylist == null ? Visibility.Visible : Visibility.Collapsed;
            ImportMusicButton.Visibility = ImportFolderButton.Visibility = ActivePage == AllPage ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool CanImportToLibrary()
        {
            if (ActivePage == AllPage) return true;
            StatusText.Text = "请切换到“本地音乐”导入新文件；歌单内可从已有的本地音乐添加。";
            return false;
        }

        private void PlaylistAdd_Click(object sender, RoutedEventArgs e)
        {
            Playlist target = ActivePlaylist;
            if (target == null) return;
            var picker = CreatePlaylistPicker(target);
            picker.ShowDialog();
        }

        private PlaylistSongPicker CreatePlaylistPicker(Playlist target)
        {
            var picker = new PlaylistSongPicker(songs, target) { Owner = this };
            picker.SaveSelection = selection => AddSongsToPlaylist(target, selection);
            return picker;
        }

        // 返回错误信息时回滚本次添加，选择窗口保持打开。
        private string AddSongsToPlaylist(Playlist target, IEnumerable<Song> selection)
        {
            if (!playlists.Contains(target)) return "这个歌单已不存在，请重新选择。";
            if (storageBlocked) return "音乐库暂时无法保存，请先重新打开播放器。";
            var added = selection.Where(s => songs.Contains(s) && !target.Songs.Contains(s)).Distinct().ToList();
            if (added.Count == 0) return "没有可添加的新歌曲，请选择尚未加入的歌曲。";
            target.Songs.AddRange(added);
            string error = SaveLibrary();
            if (error != null)
            {
                foreach (Song song in added) target.Songs.Remove(song);
                return error;
            }
            SearchBox.Clear();
            RefreshPage();
            StatusText.Text = "已将 " + added.Count + " 首歌曲添加到“" + target.Name + "”。";
            return null;
        }

        private void SongMenu_Opened(object sender, RoutedEventArgs e)
        {
            var menu = (ContextMenu)sender;
            if (!(SongGrid.SelectedItem is Song)) { menu.IsOpen = false; return; }
            UpdateLibraryActions();
        }

        private void RowRemove_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            RequestSongRemoval(button == null ? null : button.DataContext as Song, false);
            e.Handled = true;
        }

        private void LibraryRemove_Click(object sender, RoutedEventArgs e)
        {
            RequestSongRemoval(SongGrid.SelectedItem as Song, true);
        }

        private void RequestSongRemoval(Song song, bool fromLibrary)
        {
            if (song == null) { StatusText.Text = "请选择歌曲，或使用歌曲右侧的操作按钮。"; return; }
            bool global = fromLibrary || ActivePage == AllPage;
            if (global && MessageBox.Show(this, "从音乐库删除“" + song.Title + "”？\n\n这会同步移除收藏、歌单关联和播放记录。电脑里的原音乐文件会保留。",
                "从音乐库删除", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            RemoveSong(song, global);
        }

        // 先保存数据，再改变播放状态；保存失败不丢失歌曲、关联或正在播放的进度。
        private bool RemoveSong(Song song, bool fromLibrary)
        {
            if (!songs.Contains(song)) { StatusText.Text = "这首歌已不在音乐库中。"; return false; }
            if (storageBlocked) { StatusText.Text = "音乐库暂时无法保存，未执行删除。"; return false; }
            bool global = fromLibrary || ActivePage == AllPage;
            Playlist target = ActivePlaylist;
            int index = songs.IndexOf(song);
            bool favorite = song.IsFavorite;
            DateTime played = song.LastPlayedUtc;
            var memberships = playlists.ToDictionary(p => p, p => p.Songs.ToList());
            if (global)
            {
                foreach (Playlist playlist in playlists) playlist.Songs.Remove(song);
                songs.Remove(song);
            }
            else if (target != null) target.Songs.Remove(song);
            else if (ActivePage == FavoritesPage) song.IsFavorite = false;
            else if (ActivePage == RecentPage) song.LastPlayedUtc = default(DateTime);

            string error = SaveLibrary();
            if (error != null)
            {
                if (!songs.Contains(song)) songs.Insert(index, song);
                song.IsFavorite = favorite;
                song.LastPlayedUtc = played;
                foreach (var entry in memberships) { entry.Key.Songs.Clear(); entry.Key.Songs.AddRange(entry.Value); }
                RefreshPage();
                StatusText.Text = "未执行删除：" + error;
                return false;
            }
            if (global)
            {
                playQueue.RemoveAll(s => s == song);
                if (song == currentSong) ClearRemovedTrack();
            }
            RefreshPage();
            StatusText.Text = global ? "已从音乐库删除：" + song.Title + "（保留原文件）" :
                target != null ? "已从“" + target.Name + "”移出：" + song.Title :
                ActivePage == FavoritesPage ? "已取消收藏：" + song.Title : "已删除播放记录：" + song.Title;
            return true;
        }

        private void ClearRemovedTrack()
        {
            mediaReady = false;
            currentSong.IsCurrent = false;
            currentSong = null;
            resumeSeconds = resumeDuration = pendingSeekSeconds = 0;
            MusicPlayer.Close();
            MusicPlayer.Source = null;
            ClearTrackPresentation();
            SetPlaying(false, "等待播放");
            ResetProgress();
            if (NowPlayingDetail.IsVisible) SetDetailVisible(false);
            NowTitle.Text = "尚未播放";
            NowFormat.Text = "本地音乐";
            BottomTitle.Text = "未选择歌曲";
            BottomArtist.Text = "本地音乐";
        }
    }
}
