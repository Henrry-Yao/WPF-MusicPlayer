using Melody.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Melody.Views
{
    public partial class PlaylistSongPicker : Window
    {
        public sealed class SongChoice : INotifyPropertyChanged
        {
            private bool selected;
            public Song Song { get; private set; }
            public bool IsAdded { get; private set; }
            public bool CanSelect { get { return !IsAdded; } }
            public string AddedText { get { return IsAdded ? "已添加" : ""; } }
            public string Description { get { return Song.Artist + " · " + Song.Album; } }
            public bool IsSelected
            {
                get { return selected; }
                set { if (IsAdded || selected == value) return; selected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsSelected")); }
            }
            public event PropertyChangedEventHandler PropertyChanged;
            public SongChoice(Song song, bool added) { Song = song; IsAdded = added; }
        }

        private readonly List<SongChoice> choices;
        private readonly ListCollectionView view;
        public Func<IReadOnlyList<Song>, string> SaveSelection { get; set; }

        public PlaylistSongPicker(IEnumerable<Song> library, Playlist target)
        {
            InitializeComponent();
            PickerTitle.Text = "添加到“" + target.Name + "”";
            choices = library.Select(s => new SongChoice(s, target.Songs.Contains(s))).ToList();
            view = new ListCollectionView(choices);
            view.Filter = item => Matches((SongChoice)item, PickerSearch.Text.Trim());
            SongChoices.ItemsSource = view;
            foreach (SongChoice choice in choices) choice.PropertyChanged += (s, e) => UpdateSelection();
            UpdateSelection(); UpdateEmptyState();
            Loaded += (s, e) => PickerSearch.Focus();
        }

        private static bool Matches(SongChoice item, string keyword)
        {
            return keyword.Length == 0 || new[] { item.Song.Title, item.Song.Artist, item.Song.Album, System.IO.Path.GetFileName(item.Song.FilePath) }
                .Any(value => value.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void Search_Changed(object sender, TextChangedEventArgs e)
        {
            if (view == null) return;
            view.Refresh(); UpdateEmptyState();
        }

        private void UpdateEmptyState()
        {
            PickerEmpty.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PickerEmpty.Text = choices.Count == 0 ? "本地音乐库还没有歌曲。\n请先到“本地音乐”导入，再回来添加。" : "没有找到匹配的歌曲，试试其他关键词。";
        }

        private void UpdateSelection()
        {
            int count = choices.Count(s => s.IsSelected);
            SelectionCount.Text = "已选择 " + count + " 首";
            ConfirmButton.IsEnabled = count > 0;
            PickerError.Visibility = Visibility.Collapsed;
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            var selected = choices.Where(s => s.IsSelected && s.CanSelect).Select(s => s.Song).ToList();
            if (selected.Count == 0) return;
            string error = SaveSelection == null ? "当前无法保存，请关闭选歌窗口后重试。" : SaveSelection(selected);
            if (error != null) { PickerError.Text = error; PickerError.Visibility = Visibility.Visible; return; }
            DialogResult = true;
        }
    }
}
