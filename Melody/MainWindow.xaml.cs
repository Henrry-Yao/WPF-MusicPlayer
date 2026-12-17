using MaterialDesignThemes.Wpf;
using Melody.Models;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace Melody
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<Song> songs = new ObservableCollection<Song>();
        private readonly Random random = new Random();
        private readonly DispatcherTimer timer = new DispatcherTimer();
        private ICollectionView songView;
        private Song currentSong;
        private bool isPlaying;
        private bool mediaReady;
        private bool updatingProgress;
        private bool initialized;

        public MainWindow() : this(null) { }

        // 独立目录供集成检查使用；正常启动继续使用原音乐库位置。
        public MainWindow(string dataDirectory)
        {
            if (!string.IsNullOrWhiteSpace(dataDirectory)) libraryFile = Path.Combine(Path.GetFullPath(dataDirectory), "library.xml");
            InitializeComponent();
            if (DesignerProperties.GetIsInDesignMode(this)) return;
            songView = CollectionViewSource.GetDefaultView(songs);
            songView.Filter = FilterSong;
            SongGrid.ItemsSource = songView;
            SongGrid.SelectionChanged += (s, e) => RemoveButton.IsEnabled = SongGrid.SelectedItem is Song;
            timer.Interval = TimeSpan.FromMilliseconds(250);
            timer.Tick += Timer_Tick;
            initialized = true;
            ApplyVolume();
            InitializePresentation();
            InitializeDetailView();
            timer.Start();
            string startupMessage = LoadLibrary();
            RefreshNavigation(AllPage);
            StatusText.Text = startupMessage;
            RestoreLastTrack();
        }

        // 1. 导入音乐：多选本地文件，避免重复路径。
        private void Import_Click(object sender, RoutedEventArgs e)
        {
            if (!CanImportToLibrary()) return;
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "一起导入音乐、歌词和封面",
                Filter = "音乐与素材 (*.mp3;*.wav;*.lrc;*.jpg;*.jpeg;*.png)|*.mp3;*.wav;*.lrc;*.jpg;*.jpeg;*.png|音频 (*.mp3;*.wav)|*.mp3;*.wav|歌词 (*.lrc)|*.lrc|封面 (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",
                Multiselect = true,
                CheckFileExists = true
            };
            if (dialog.ShowDialog() != true) return;

            ImportPaths(dialog.FileNames);
        }

        private bool FilterSong(object item)
        {
            Song song = item as Song;
            string keyword = SearchBox.Text.Trim();
            return song != null && InActivePage(song) &&
                (song.Title.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 song.Artist.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 song.Album.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void Search_Changed(object sender, TextChangedEventArgs e)
        {
            if (songView == null) return;
            songView.Refresh();
            UpdateCount();
        }

        private void UpdateCount()
        {
            int visibleCount = songView.Cast<Song>().Count();
            int pageCount = songs.Count(InActivePage);
            LibraryCount.Text = string.IsNullOrWhiteSpace(SearchBox.Text)
                ? pageCount + " 首歌曲"
                : "找到 " + visibleCount + " / " + pageCount + " 首";
            UpdateEmptyState(visibleCount);
        }

        private Song SelectedOrFirstVisible()
        {
            return SongGrid.SelectedItem as Song ?? songView.Cast<Song>().FirstOrDefault();
        }

        private void PlaySelected_Click(object sender, RoutedEventArgs e)
        {
            Song song = SelectedOrFirstVisible();
            if (song == null) { StatusText.Text = "当前列表没有可播放的歌曲。"; return; }
            StartFromPage(song);
        }

        // 快捷按钮沿用原页面队列逻辑，不改变搜索与切歌规则。
        private void PlayAll_Click(object sender, RoutedEventArgs e) { StartPageQuick(false); }
        private void ShufflePage_Click(object sender, RoutedEventArgs e) { StartPageQuick(true); }
        private void StartPageQuick(bool shuffle)
        {
            var scope = songs.Where(InActivePage);
            if (ActivePage == RecentPage) scope = scope.OrderByDescending(s => s.LastPlayedUtc);
            var available = scope.Where(s => File.Exists(s.FilePath)).ToList();
            if (available.Count == 0) { StatusText.Text = "当前页面没有可播放的本地文件。"; return; }
            ModeBox.SelectedIndex = shuffle ? 1 : 0;
            StartFromPage(available[shuffle ? random.Next(available.Count) : 0]);
        }

        private void SongGrid_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            DependencyObject source = e.OriginalSource as DependencyObject;
            // 收藏按钮与双击播放是两个独立操作。
            for (DependencyObject node = source; node != null; )
            {
                if (node is System.Windows.Controls.Primitives.ButtonBase) return;
                if (node == SongGrid) break;
                if (node is System.Windows.Media.Visual || node is System.Windows.Media.Media3D.Visual3D)
                    node = System.Windows.Media.VisualTreeHelper.GetParent(node);
                else if (node is FrameworkContentElement) node = ((FrameworkContentElement)node).Parent;
                else break;
            }
            // 仅双击数据行时播放，避免双击表头等区域触发。
            if (source == null || ItemsControl.ContainerFromElement(SongGrid, source) == null) return;
            Song song = SongGrid.SelectedItem as Song;
            if (song != null) StartFromPage(song);
        }

        // 2. 加载歌曲。MediaOpened 事件发生后，才允许拖动进度条。
        private void LoadAndPlay(Song song, double startSeconds = 0)
        {
            if (!File.Exists(song.FilePath))
            {
                StatusText.Text = "文件不存在，可能已被移动或删除：" + song.Title;
                return;
            }
            try
            {
                mediaReady = false;
                MusicPlayer.Close();
                MusicPlayer.Source = null;
                if (currentSong != null) currentSong.IsCurrent = false;
                currentSong = song;
                currentSong.IsCurrent = true;
                pendingSeekSeconds = Math.Max(0, startSeconds);
                resumeSeconds = pendingSeekSeconds;
                resumeDuration = 0;
                LoadTrackPresentation(song);
                ShowTrackLabels(song);
                UpdateFavoriteButton();
                SongGrid.SelectedItem = song;
                ResetProgress();
                SetPlaying(false, "正在加载");
                MusicPlayer.Source = new Uri(song.FilePath, UriKind.Absolute);
                MusicPlayer.Play();
                SetPlaying(true, "正在加载");
                StatusText.Text = "正在加载：" + song.Title;
            }
            catch (Exception ex)
            {
                mediaReady = false;
                MusicPlayer.Close();
                SetPlaying(false, "播放失败");
                StatusText.Text = "无法播放：" + ex.Message;
            }
        }

        private void Player_Opened(object sender, RoutedEventArgs e)
        {
            if (currentSong == null) return;
            mediaReady = true;
            updatingProgress = true;
            if (MusicPlayer.NaturalDuration.HasTimeSpan)
            {
                TimeSpan duration = MusicPlayer.NaturalDuration.TimeSpan;
                ProgressSlider.Maximum = Math.Max(0.001, duration.TotalSeconds);
                TotalTime.Text = FormatTime(duration);
                ProgressSlider.IsEnabled = duration.TotalSeconds > 0;
            }
            updatingProgress = false;
            if (pendingSeekSeconds > 0 && MusicPlayer.NaturalDuration.HasTimeSpan)
            {
                MusicPlayer.Position = TimeSpan.FromSeconds(Math.Min(pendingSeekSeconds, Math.Max(0, ProgressSlider.Maximum - 0.1)));
                updatingProgress = true; ProgressSlider.Value = MusicPlayer.Position.TotalSeconds;
                CurrentTime.Text = FormatTime(MusicPlayer.Position); updatingProgress = false;
            }
            pendingSeekSeconds = 0;
            PlayStateText.Text = isPlaying ? "正在播放" : "已暂停 / 停止";
            UpdateRecordAnimation();
            UpdateLyrics(MusicPlayer.Position);
            currentSong.LastPlayedUtc = DateTime.UtcNow;
            RefreshPage();
            SaveAndReport("已加载：" + currentSong.Title);
        }

        private void SetPlaying(bool playing, string state)
        {
            isPlaying = playing;
            PlayIcon.Kind = playing ? PackIconKind.Pause : PackIconKind.Play;
            PlayStateText.Text = state;
            UpdateRecordAnimation();
        }

        private void PlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (currentSong != null && MusicPlayer.Source == null)
            {
                LoadAndPlay(currentSong, resumeSeconds);
                return;
            }
            if (currentSong == null)
            {
                PlaySelected_Click(sender, e);
                return;
            }
            try
            {
                if (isPlaying)
                {
                    MusicPlayer.Pause();
                    SetPlaying(false, "已暂停");
                }
                else if (!mediaReady)
                {
                    LoadAndPlay(currentSong);
                }
                else
                {
                    MusicPlayer.Play();
                    SetPlaying(true, "正在播放");
                }
            }
            catch (Exception ex) { StatusText.Text = "播放控制失败：" + ex.Message; }
        }

        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            if (currentSong == null) return;
            resumeSeconds = 0;
            pendingSeekSeconds = 0;
            MusicPlayer.Stop();
            SetPlaying(false, "已停止");
            updatingProgress = true;
            ProgressSlider.Value = 0;
            CurrentTime.Text = "00:00";
            updatingProgress = false;
            UpdateLyrics(TimeSpan.Zero);
        }

        // 3. 上一首、下一首和播放模式。切歌按开始播放时的页面队列，而非搜索结果。
        private void Previous_Click(object sender, RoutedEventArgs e) { ChangeSong(-1, false); }
        private void Next_Click(object sender, RoutedEventArgs e) { ChangeSong(1, false); }

        private void ChangeSong(int direction, bool automatic)
        {
            if (playQueue.Count == 0) { PlaySelected_Click(this, new RoutedEventArgs()); return; }
            int index = playQueue.IndexOf(currentSong);
            if (index < 0) { LoadAndPlay(playQueue[0]); return; }

            int next;
            if (automatic && ModeBox.SelectedIndex == 2)
            {
                next = index; // 单曲循环只影响自动切歌，手动切歌仍然有效。
            }
            else if (ModeBox.SelectedIndex == 1 && playQueue.Count > 1)
            {
                next = (index + random.Next(1, playQueue.Count)) % playQueue.Count;
            }
            else
            {
                next = (index + direction + playQueue.Count) % playQueue.Count;
            }
            LoadAndPlay(playQueue[next]);
        }

        private void Player_Ended(object sender, RoutedEventArgs e)
        {
            if (!isPlaying || currentSong == null) return;
            // 顺序播放到列表末尾时停止；手动下一首可以回到第一首。
            if (ModeBox.SelectedIndex == 0 && playQueue.IndexOf(currentSong) == playQueue.Count - 1)
            {
                Stop_Click(sender, e);
                StatusText.Text = "顺序播放已结束。";
                return;
            }
            if (ModeBox.SelectedIndex == 2)
            {
                MusicPlayer.Position = TimeSpan.Zero;
                UpdateLyrics(TimeSpan.Zero);
                MusicPlayer.Play();
                SetPlaying(true, "正在播放");
                return;
            }
            SetPlaying(false, "播放结束");
            ChangeSong(1, true);
        }

        private void Player_Failed(object sender, ExceptionRoutedEventArgs e)
        {
            mediaReady = false;
            SetPlaying(false, "播放失败");
            ResetProgress();
            StatusText.Text = "音频无法打开，请检查文件格式或 Windows 媒体组件。" +
                (e.ErrorException == null ? "" : " " + e.ErrorException.Message);
        }

        // 4. 定时刷新进度。使用 updatingProgress 区分定时更新和用户拖动。
        private void Timer_Tick(object sender, EventArgs e)
        {
            if (!mediaReady || !MusicPlayer.NaturalDuration.HasTimeSpan || ProgressSlider.IsMouseCaptureWithin) return;
            updatingProgress = true;
            try
            {
                TimeSpan position = MusicPlayer.Position;
                ProgressSlider.Value = Math.Max(0, Math.Min(position.TotalSeconds, ProgressSlider.Maximum));
                CurrentTime.Text = FormatTime(position);
                UpdateLyrics(position);
            }
            finally { updatingProgress = false; }
        }

        private void Progress_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!initialized || !mediaReady || updatingProgress) return;
            try
            {
                MusicPlayer.Position = TimeSpan.FromSeconds(e.NewValue);
                CurrentTime.Text = FormatTime(MusicPlayer.Position);
                UpdateLyrics(TimeSpan.FromSeconds(e.NewValue));
            }
            catch (Exception ex) { StatusText.Text = "此文件暂不支持进度跳转：" + ex.Message; }
        }

        private void ResetProgress()
        {
            updatingProgress = true;
            ProgressSlider.IsEnabled = false;
            ProgressSlider.Value = 0;
            ProgressSlider.Maximum = 1;
            CurrentTime.Text = TotalTime.Text = "00:00";
            updatingProgress = false;
        }

        private static string FormatTime(TimeSpan time)
        {
            return string.Format("{0:00}:{1:00}", (int)Math.Max(0, time.TotalMinutes), Math.Max(0, time.Seconds));
        }

        // 5. 音量与静音：静音不会改变音量滑块的原有值。
        private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (initialized) ApplyVolume(); }
        private void Mute_Changed(object sender, RoutedEventArgs e) { if (initialized) ApplyVolume(); }

        private void ApplyVolume()
        {
            bool muted = MuteButton.IsChecked == true;
            MusicPlayer.Volume = muted ? 0 : VolumeSlider.Value;
            VolumeText.Text = muted ? "已静音" : "音量 " + Math.Round(VolumeSlider.Value * 100) + "%";
        }

        // 6. 移除列表条目，不删除磁盘中的原始音乐。
        private void Remove_Click(object sender, RoutedEventArgs e)
        {
            RequestSongRemoval(SongGrid.SelectedItem as Song, false);
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            timer.Stop();
            ClosePresentation();
            MusicPlayer.Close();
        }
    }
}
