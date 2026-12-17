using Melody.Models;
using MaterialDesignThemes.Wpf;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

namespace Melody
{
    // partial：与 MainWindow.xaml.cs 属于同一个类，单独放置音乐管理功能。
    public partial class MainWindow
    {
        private const string AllPage = "本地音乐";
        private const string FavoritesPage = "我的收藏";
        private const string RecentPage = "最近播放";
        private readonly List<Playlist> playlists = new List<Playlist>();
        private List<Song> playQueue = new List<Song>();
        private bool rebuildingNavigation;
        private bool storageBlocked;
        private string loadedLibraryHash;
        private string loadedLibraryVersion = "3";
        private readonly string libraryFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Melody", "library.xml");

        private string ActivePage { get { return NavigationList.SelectedItem as string ?? AllPage; } }
        private Playlist ActivePlaylist { get { return playlists.FirstOrDefault(p => p.Name == ActivePage); } }

        private void RefreshNavigation(string page)
        {
            rebuildingNavigation = true;
            NavigationList.Items.Clear();
            NavigationList.Items.Add(AllPage);
            NavigationList.Items.Add(RecentPage);
            NavigationList.Items.Add(FavoritesPage);
            NavigationList.Items.Add(new ListBoxItem { Content = "我的歌单", IsEnabled = false,
                Focusable = false, ContentTemplate = (DataTemplate)FindResource("NavHeaderTemplate") });
            foreach (Playlist p in playlists) NavigationList.Items.Add(p.Name);
            NavigationList.SelectedItem = NavigationList.Items.Contains(page) ? page : AllPage;
            rebuildingNavigation = false;
            RefreshPage();
        }

        private void Navigation_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!initialized || rebuildingNavigation) return;
            SearchBox.Clear();
            RefreshPage();
        }

        private bool InActivePage(Song song)
        {
            if (ActivePage == FavoritesPage) return song.IsFavorite;
            if (ActivePage == RecentPage) return song.LastPlayedUtc != default(DateTime);
            Playlist p = ActivePlaylist;
            return p == null || p.Songs.Contains(song);
        }

        private void RefreshPage()
        {
            if (songView == null) return;
            Song selected = SongGrid.SelectedItem as Song;
            PageTitle.Text = ActivePage;
            UpdateLibraryActions();
            using (songView.DeferRefresh())
            {
                songView.SortDescriptions.Clear();
                if (ActivePage == RecentPage)
                    songView.SortDescriptions.Add(new SortDescription("LastPlayedUtc", ListSortDirection.Descending));
            }
            songView.Refresh();
            if (selected != null && songView.Contains(selected)) SongGrid.SelectedItem = selected;
            UpdateCount();
            UpdateFavoriteButton();
        }

        private void StartFromPage(Song song)
        {
            if (!File.Exists(song.FilePath)) { StatusText.Text = "文件不存在，可能已被移动或删除：" + song.Title; return; }
            // 搜索只用于定位歌曲；播放队列按所在页面建立，切换页面不会打断播放。
            IEnumerable<Song> scope = songs.Where(InActivePage);
            if (ActivePage == RecentPage) scope = scope.OrderByDescending(s => s.LastPlayedUtc);
            playQueue = scope.ToList();
            LoadAndPlay(song);
        }

        private void UpdateFavoriteButton()
        {
            NowFavoriteButton.IsEnabled = currentSong != null;
            BottomFavoriteButton.IsEnabled = currentSong != null;
            bool favorite = currentSong != null && currentSong.IsFavorite;
            NowFavoriteIcon.Kind = BottomFavoriteIcon.Kind = favorite ? PackIconKind.Heart : PackIconKind.HeartOutline;
            NowFavoriteButton.ToolTip = BottomFavoriteButton.ToolTip = favorite ? "取消收藏" : "收藏当前歌曲";
            CoverButton.IsEnabled = currentSong != null;
        }

        private void ToggleFavorite(Song song)
        {
            if (song == null) { StatusText.Text = "请先选择歌曲。"; return; }
            song.IsFavorite = !song.IsFavorite;
            RefreshPage();
            SaveAndReport(song.IsFavorite ? "已收藏：" + song.Title : "已取消收藏：" + song.Title);
        }
        private void Favorite_Click(object sender, RoutedEventArgs e) { ToggleFavorite(SongGrid.SelectedItem as Song); }
        private void RowFavorite_Click(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            if (button != null) ToggleFavorite(button.DataContext as Song);
            e.Handled = true;
        }
        private void NowFavorite_Click(object sender, RoutedEventArgs e) { ToggleFavorite(currentSong); }

        // 简单的 WPF 模态窗口：复用 TextBox / ComboBox / Button，不引入复杂框架。
        private string AskValue(string title, string label, string initial, IEnumerable<string> choices = null)
        {
            Window dialog = new Window
            {
                Title = title, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 380, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                Background = (System.Windows.Media.Brush)FindResource("PanelBackground"),
                Foreground = (System.Windows.Media.Brush)FindResource("MainText"),
                FontFamily = FontFamily, ShowInTaskbar = false
            };
            StackPanel panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap });
            TextBox text = new TextBox { Text = initial ?? "", MaxLength = 40 };
            ComboBox combo = new ComboBox();
            if (choices == null) panel.Children.Add(text);
            else { combo.ItemsSource = choices.ToList(); combo.SelectedIndex = 0; panel.Children.Add(combo); }
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            Button cancel = new Button { Content = "取消", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
            Button ok = new Button { Content = "确定", IsDefault = true };
            ok.Click += (s, e) => { dialog.DialogResult = true; };
            buttons.Children.Add(cancel); buttons.Children.Add(ok); panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.Loaded += (s, e) => { if (choices == null) { text.Focus(); text.SelectAll(); } else combo.Focus(); };
            if (dialog.ShowDialog() != true) return null;
            return choices == null ? text.Text.Trim() : combo.SelectedItem as string;
        }

        private bool ValidName(string name, Playlist ignore = null)
        {
            return !string.IsNullOrWhiteSpace(name) && name.Length <= 40 &&
                name != AllPage && name != FavoritesPage && name != RecentPage &&
                !playlists.Any(p => p != ignore && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private void CreatePlaylist_Click(object sender, RoutedEventArgs e)
        {
            string name = AskValue("新建歌单", "请输入歌单名称（最多 40 字）", "");
            if (name == null) return;
            if (!ValidName(name)) { StatusText.Text = "歌单名称不能为空、重复或使用系统页面名称。"; return; }
            playlists.Add(new Playlist(name));
            SearchBox.Clear(); RefreshNavigation(name);
            SaveAndReport("已创建歌单：" + name);
        }

        private void RenamePlaylist_Click(object sender, RoutedEventArgs e)
        {
            Playlist p = ActivePlaylist;
            if (p == null) { StatusText.Text = "请先在左侧选择自定义歌单。"; return; }
            string name = AskValue("重命名歌单", "请输入新的名称", p.Name);
            if (name == null) return;
            if (!ValidName(name, p)) { StatusText.Text = "歌单名称无效或已存在。"; return; }
            p.Name = name; RefreshNavigation(name); SaveAndReport("已重命名歌单：" + name);
        }

        private void DeletePlaylist_Click(object sender, RoutedEventArgs e)
        {
            Playlist p = ActivePlaylist;
            if (p == null) { StatusText.Text = "请先在左侧选择自定义歌单。"; return; }
            if (MessageBox.Show(this, "删除歌单“" + p.Name + "”？音乐库与原文件不会被删除。", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            playlists.Remove(p); SearchBox.Clear(); RefreshNavigation(AllPage);
            SaveAndReport("已删除歌单：" + p.Name);
        }

        private void AddToPlaylist_Click(object sender, RoutedEventArgs e)
        {
            Song song = SongGrid.SelectedItem as Song;
            if (song == null) { StatusText.Text = "请先选择歌曲。"; return; }
            if (playlists.Count == 0) { StatusText.Text = "请先新建一个歌单。"; return; }
            string name = AskValue("加入歌单", "请选择目标歌单", null, playlists.Select(p => p.Name));
            if (name == null) return;
            Playlist target = playlists.FirstOrDefault(p => p.Name == name);
            if (target == null) return;
            if (target.Songs.Contains(song)) { StatusText.Text = "该歌曲已在此歌单中。"; return; }
            string error = AddSongsToPlaylist(target, new[] { song });
            if (error != null) StatusText.Text = error;
        }

        private void SaveAndReport(string message)
        {
            string error = SaveLibrary();
            StatusText.Text = message + (error == null ? "" : " | " + error);
        }

        // 使用 XML 持久化路径、收藏、最近播放与歌单关联；不保存音频本体。
        private string SaveLibrary()
        {
            if (storageBlocked) return "原数据读取失败，为保护原文件，本次运行已禁用保存。";
            string temp = libraryFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(libraryFile));
                if (LibraryHash() != loadedLibraryHash) return "音乐库已被另一个窗口修改，请关闭本窗口并重新打开后再保存。";
                XElement songNodes = new XElement("Songs");
                foreach (Song song in songs)
                {
                    songNodes.Add(new XElement("Song", new XAttribute("path", song.FilePath),
                        new XAttribute("id", song.Id), new XAttribute("lyricsAsset", song.LyricsAsset),
                        new XAttribute("coverAsset", song.CoverAsset), new XAttribute("customCover", song.CoverIsCustom),
                        new XAttribute("favorite", song.IsFavorite),
                        new XAttribute("lastPlayedUtc", song.LastPlayedUtc.ToString("o", System.Globalization.CultureInfo.InvariantCulture))));
                }
                XElement playlistNodes = new XElement("Playlists");
                foreach (Playlist playlist in playlists)
                {
                    XElement node = new XElement("Playlist", new XAttribute("name", playlist.Name));
                    foreach (Song song in playlist.Songs) node.Add(new XElement("Track", new XAttribute("path", song.FilePath)));
                    playlistNodes.Add(node);
                }
                XDocument doc = new XDocument(new XElement("MelodyLibrary", new XAttribute("version", 3), songNodes, playlistNodes, CreatePlaybackState()));
                doc.Save(temp);
                if (LibraryHash() != loadedLibraryHash) return "音乐库在保存期间发生变化，本次未覆盖，请重新打开播放器。";
                if (loadedLibraryVersion == "2" && File.Exists(libraryFile))
                {
                    string backup = Path.Combine(Path.GetDirectoryName(libraryFile), "library.v2-backup.xml");
                    if (!File.Exists(backup)) File.Copy(libraryFile, backup);
                }
                if (File.Exists(libraryFile)) File.Replace(temp, libraryFile, null);
                else File.Move(temp, libraryFile);
                loadedLibraryHash = LibraryHash();
                loadedLibraryVersion = "3";
                return null;
            }
            catch (Exception ex) { return "保存失败：" + ex.Message; }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { } }
        }

        private string LoadLibrary()
        {
            if (!File.Exists(libraryFile)) return "导入 MP3 或 WAV 文件开始播放。";
            try
            {
                byte[] snapshot = File.ReadAllBytes(libraryFile);
                XDocument doc;
                using (var stream = new MemoryStream(snapshot)) doc = XDocument.Load(stream);
                using (var hash = System.Security.Cryptography.SHA256.Create()) loadedLibraryHash = Convert.ToBase64String(hash.ComputeHash(snapshot));
                XElement root = doc.Root;
                if (root == null || root.Name != "MelodyLibrary" || ((string)root.Attribute("version") != "2" && (string)root.Attribute("version") != "3") || root.Element("Songs") == null || root.Element("Playlists") == null)
                    throw new InvalidDataException("音乐库格式不正确。");
                loadedLibraryVersion = (string)root.Attribute("version");
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var byPath = new Dictionary<string, Song>(StringComparer.OrdinalIgnoreCase);
                foreach (XElement node in root.Element("Songs").Elements("Song"))
                {
                    string path = (string)node.Attribute("path");
                    if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || byPath.ContainsKey(path)) continue;
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext != ".mp3" && ext != ".wav") continue;
                    Song song = new Song(path); // 文件已移动时仍保留条目，便于手动移除。
                    Guid id;
                    if (Guid.TryParse((string)node.Attribute("id"), out id) && ids.Add(id.ToString("N"))) song.Id = id.ToString("N");
                    else ids.Add(song.Id);
                    song.LyricsAsset = (string)node.Attribute("lyricsAsset") ?? "";
                    song.CoverAsset = (string)node.Attribute("coverAsset") ?? "";
                    bool custom; bool.TryParse((string)node.Attribute("customCover"), out custom); song.CoverIsCustom = custom;
                    bool favorite; DateTime last;
                    bool.TryParse((string)node.Attribute("favorite"), out favorite);
                    if (!DateTime.TryParse((string)node.Attribute("lastPlayedUtc"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out last)) last = default(DateTime);
                    song.IsFavorite = favorite; song.LastPlayedUtc = last;
                    byPath.Add(path, song); songs.Add(song);
                }
                foreach (XElement node in root.Element("Playlists").Elements("Playlist"))
                {
                    string name = (string)node.Attribute("name");
                    if (!ValidName(name)) continue;
                    Playlist p = new Playlist(name);
                    foreach (XElement track in node.Elements("Track"))
                    {
                        string path = (string)track.Attribute("path"); Song song;
                        if (path != null && byPath.TryGetValue(path, out song) && !p.Songs.Contains(song)) p.Songs.Add(song);
                    }
                    playlists.Add(p);
                }
                ReadPlaybackState(root.Element("Playback"));
                return "已恢复 " + songs.Count + " 首音乐、" + playlists.Count + " 个歌单。";
            }
            catch (Exception ex)
            {
                songs.Clear(); playlists.Clear(); storageBlocked = true;
                return "读取音乐库失败，原 XML 保留且本次运行不保存。" + ex.Message;
            }
        }

        private string LibraryHash()
        {
            if (!File.Exists(libraryFile)) return null;
            using (var hash = System.Security.Cryptography.SHA256.Create())
            using (var stream = File.OpenRead(libraryFile)) return Convert.ToBase64String(hash.ComputeHash(stream));
        }
    }
}
