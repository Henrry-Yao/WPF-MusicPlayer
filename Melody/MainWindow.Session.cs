using Melody.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Xml.Linq;

namespace Melody
{
    public partial class MainWindow
    {
        private string restoredSongId;
        private double resumeSeconds;
        private double resumeDuration;
        private double pendingSeekSeconds;
        private readonly List<string> restoredQueueIds = new List<string>();

        private static double SafeNumber(string text, double fallback, double maximum)
        {
            double value;
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value)
                ? Math.Max(0, Math.Min(maximum, value)) : fallback;
        }

        private XElement CreatePlaybackState()
        {
            Song savedSong = currentSong != null && songs.Contains(currentSong) ? currentSong : null;
            double position = savedSong == null ? 0 : mediaReady ? MusicPlayer.Position.TotalSeconds : resumeSeconds;
            double duration = savedSong == null ? 0 : mediaReady && MusicPlayer.NaturalDuration.HasTimeSpan ? MusicPlayer.NaturalDuration.TimeSpan.TotalSeconds : resumeDuration;
            return new XElement("Playback", new XAttribute("songId", savedSong == null ? "" : savedSong.Id),
                new XAttribute("position", position.ToString("R", CultureInfo.InvariantCulture)),
                new XAttribute("duration", duration.ToString("R", CultureInfo.InvariantCulture)),
                new XAttribute("mode", ModeBox.SelectedIndex), new XAttribute("volume", VolumeSlider.Value.ToString("R", CultureInfo.InvariantCulture)),
                new XAttribute("muted", MuteButton.IsChecked == true),
                playQueue.Where(s => songs.Contains(s)).Select(s => new XElement("Track", new XAttribute("id", s.Id))));
        }

        private void ReadPlaybackState(XElement node)
        {
            if (node == null) return;
            restoredSongId = (string)node.Attribute("songId");
            resumeSeconds = SafeNumber((string)node.Attribute("position"), 0, 7*24*3600);
            resumeDuration = SafeNumber((string)node.Attribute("duration"), 0, 7*24*3600);
            ModeBox.SelectedIndex = (int)SafeNumber((string)node.Attribute("mode"), 0, 2);
            VolumeSlider.Value = SafeNumber((string)node.Attribute("volume"), 0.65, 1);
            bool muted; bool.TryParse((string)node.Attribute("muted"), out muted); MuteButton.IsChecked = muted;
            restoredQueueIds.Clear(); restoredQueueIds.AddRange(node.Elements("Track").Select(e => (string)e.Attribute("id")));
        }

        private void RestoreLastTrack()
        {
            Song song = songs.FirstOrDefault(s => s.Id == restoredSongId);
            if (song == null) return;
            currentSong = song; song.IsCurrent = true;
            LoadTrackPresentation(song); ShowTrackLabels(song); UpdateFavoriteButton();
            playQueue = restoredQueueIds.Select(id => songs.FirstOrDefault(s => s.Id == id)).Where(s => s != null).Distinct().ToList();
            if (!playQueue.Contains(song)) playQueue = songs.ToList();
            SongGrid.SelectedItem = song;
            updatingProgress = true;
            ProgressSlider.Maximum = Math.Max(1, Math.Max(resumeSeconds, resumeDuration));
            ProgressSlider.Value = resumeSeconds; ProgressSlider.IsEnabled = false;
            CurrentTime.Text = FormatTime(TimeSpan.FromSeconds(resumeSeconds));
            TotalTime.Text = FormatTime(TimeSpan.FromSeconds(resumeDuration));
            updatingProgress = false;
            UpdateLyrics(TimeSpan.FromSeconds(resumeSeconds)); SetPlaying(false, "已恢复 · 点击继续播放");
        }

        private void ShowTrackLabels(Song song)
        {
            NowTitle.Text = BottomTitle.Text = song.Title;
            NowFormat.Text = song.Artist + " · " + song.Format;
            BottomArtist.Text = song.Artist;
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!initialized || storageBlocked) return;
            string error = SaveLibrary();
            if (error != null && MessageBox.Show(this, error + "\n仍然退出吗？本次未保存的更改将无法恢复。", "保存未完成", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) e.Cancel = true;
        }
    }
}
