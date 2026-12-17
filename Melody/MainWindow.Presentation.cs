using MaterialDesignThemes.Wpf;
using Melody.Models;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Melody
{
    // V3.0 特色功能。独立于音乐库 XML 和 MediaElement 的核心播放逻辑。
    public partial class MainWindow
    {
        private List<LyricLine> lyricLines = new List<LyricLine>();
        private int activeLyric = -1;
        private Storyboard recordStoryboard;
        private bool recordRunning;
        private bool recordStarted;
        private bool lightTheme;
        private string ThemeFile { get { return Path.Combine(Path.GetDirectoryName(libraryFile), "theme.txt"); } }

        private void InitializePresentation()
        {
            // Storyboard 使用可控时钟，暂停/恢复保持同一角度，不重复创建动画。
            var rotation = new DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(12)))
            { RepeatBehavior = RepeatBehavior.Forever };
            Storyboard.SetTarget(rotation, RecordRotation);
            Storyboard.SetTargetProperty(rotation, new PropertyPath(RotateTransform.AngleProperty));
            recordStoryboard = new Storyboard();
            recordStoryboard.Children.Add(rotation);
            ClearTrackPresentation();
            try { if (File.Exists(ThemeFile) && File.ReadAllText(ThemeFile).Trim() == "Light") ApplyTheme(true); }
            catch (Exception) { /* 设置异常时保持默认深色，音乐库不受影响。 */ }
        }

        private void UpdateRecordAnimation()
        {
            if (recordStoryboard == null) return;
            bool shouldRun = currentSong != null && mediaReady && isPlaying;
            if (shouldRun && !recordRunning)
            {
                if (!recordStarted) { recordStoryboard.Begin(this, true); recordStarted = true; }
                else recordStoryboard.Resume(this);
                recordRunning = true;
            }
            else if (!shouldRun && recordRunning)
            {
                recordStoryboard.Pause(this);
                recordRunning = false;
            }
        }

        private void ResetRecord()
        {
            if (recordStoryboard != null && recordStarted) recordStoryboard.Remove(this);
            recordStarted = false;
            recordRunning = false;
            RecordRotation.Angle = 0;
        }

        private void ClosePresentation() { ResetRecord(); }

        private void LoadTrackPresentation(Song song)
        {
            ClearTrackPresentation();
            CoverButton.IsEnabled = true;
            var bitmap = Assets.GetCover(song);
            if (bitmap != null)
            {
                CoverDisc.Fill = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
                CoverDisc.Visibility = Visibility.Visible;
                BottomCover.Fill = CoverDisc.Fill;
                BottomCover.Visibility = Visibility.Visible;
            }
            NowPlayingDetail.SetTrack(song, bitmap);
            ApplyDetailPalette();
            string path = Assets.GetLyricsPath(song);
            if (path != null) LoadLyrics(path, false);
            else ClearLyrics("暂无歌词，添加一次后将自动保存。");
        }
        private void ClearTrackPresentation()
        {
            ResetRecord();
            CoverDisc.Fill = null;
            BottomCover.Fill = null;
            BottomCover.Visibility = Visibility.Collapsed;
            CoverDisc.Visibility = Visibility.Collapsed;
            CoverButton.IsEnabled = false;
            NowPlayingDetail.SetTrack(null, null);
            ClearLyrics("播放音乐后自动匹配同名 LRC 文件。");
        }

        private void ClearLyrics(string message)
        {
            lyricLines.Clear();
            activeLyric = -1;
            LyricsPanel.Children.Clear();
            LyricsScroll.ScrollToTop();
            LyricsHint.Text = message;
            LyricsHint.Visibility = Visibility.Visible;
            NowPlayingDetail.SetLyrics(lyricLines, message);
        }

        private void ChooseLyrics_Click(object sender, RoutedEventArgs e)
        {
            if (currentSong != null) ChooseLyricsForSong(currentSong, this);
        }
        private void LoadLyrics(string path, bool manual)
        {
            try
            {
                var parsed = LrcLyrics.Read(path);
                if (parsed.Count == 0) throw new InvalidDataException("未找到有效时间标签。");
                // 解析成功再替换，错误的手动文件不会清掉已经加载的歌词。
                ClearLyrics("");
                lyricLines = parsed;
                foreach (LyricLine line in lyricLines)
                {
                    var block = new TextBlock { Text = line.Text.Length == 0 ? "♪" : line.Text, TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 5, 4, 5), FontSize = 12 };
                    block.SetResourceReference(TextBlock.ForegroundProperty, "MutedText");
                    LyricsPanel.Children.Add(block);
                }
                LyricsHint.Visibility = Visibility.Collapsed;
                NowPlayingDetail.SetLyrics(lyricLines, null);
                UpdateLyrics(manual && mediaReady ? MusicPlayer.Position : TimeSpan.Zero);
                if (manual) StatusText.Text = "已载入歌词：" + Path.GetFileName(path);
            }
            catch (Exception ex)
            {
                if (lyricLines.Count == 0) ClearLyrics("歌词无法读取：" + ex.Message);
                if (manual) StatusText.Text = "歌词读取失败：" + ex.Message;
            }
        }

        private void UpdateLyrics(TimeSpan position)
        {
            NowPlayingDetail.UpdatePosition(position.TotalSeconds);
            int next = LrcLyrics.FindCurrent(lyricLines, position.TotalSeconds);
            if (next == activeLyric) return;
            if (activeLyric >= 0 && activeLyric < LyricsPanel.Children.Count)
            {
                var previous = (TextBlock)LyricsPanel.Children[activeLyric];
                previous.SetResourceReference(TextBlock.ForegroundProperty, "MutedText");
                previous.FontWeight = FontWeights.Normal;
            }
            activeLyric = next;
            if (next < 0) { LyricsScroll.ScrollToTop(); return; }
            var block = (TextBlock)LyricsPanel.Children[next];
            block.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
            block.FontWeight = FontWeights.Bold;
            block.BringIntoView();
        }

        private void Theme_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ApplyTheme(!lightTheme);
                Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile));
                File.WriteAllText(ThemeFile, lightTheme ? "Light" : "Dark");
                StatusText.Text = lightTheme ? "已切换浅色主题。" : "已切换深色主题。";
            }
            catch (Exception ex) { StatusText.Text = "主题切换或保存失败：" + ex.Message; }
        }

        private void ApplyTheme(bool light)
        {
            var helper = new PaletteHelper();
            ITheme theme = helper.GetTheme();
            theme.SetBaseTheme(light ? MaterialDesignThemes.Wpf.Theme.Light : MaterialDesignThemes.Wpf.Theme.Dark);
            helper.SetTheme(theme);
            SetBrush("AppBackground", light ? "#F3F6F7" : "#10171D");
            SetBrush("PanelBackground", light ? "#FFFFFF" : "#172229");
            SetBrush("MutedText", light ? "#5D7079" : "#97A9B2");
            SetBrush("AccentText", light ? "#00695C" : "#9CE6CA");
            SetBrush("MainText", light ? "#20333B" : "#EFF5F5");
            SetBrush("SidebarBackground", light ? "#E9F0F2" : "#131C23");
            SetBrush("DividerBrush", light ? "#D5E0E4" : "#2A3942");
            SetBrush("SearchBackground", light ? "#E6EEF1" : "#1B2831");
            SetBrush("SelectedBackground", light ? "#D6EBE3" : "#243F3C");
            SetBrush("HoverBackground", light ? "#E2ECEE" : "#23323C");
            SetBrush("StripeBackground", light ? "#EBF1F3" : "#131D25");
            SetBrush("AccentButton", light ? "#00796B" : "#9CE6CA");
            SetBrush("AccentButtonText", light ? "#FFFFFF" : "#143B31");
            SetBrush("PlayerBackground", light ? "#E9F0F2" : "#172129");
            lightTheme = light;
            ThemeButton.Content = light ? "切换深色主题" : "切换浅色主题";
        }

        private static void SetBrush(string key, string color)
        {
            Application.Current.Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }
    }
}
