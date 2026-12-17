using Melody.Models;
using Melody.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Melody.Views
{
    public partial class NowPlayingView : UserControl
    {
        public event EventHandler CloseRequested, CoverRequested, LyricsRequested;
        public event Action<double> SeekRequested;
        public CoverPalette Palette { get; private set; } = CoverPalette.FromImage(null);
        private IList<LyricLine> lines = new List<LyricLine>();
        private int currentLine = -1;
        private bool following = true;
        private static readonly DependencyProperty ScrollPositionProperty = DependencyProperty.Register("ScrollPosition",typeof(double),typeof(NowPlayingView),new PropertyMetadata(0.0,ScrollPositionChanged));

        public NowPlayingView() { InitializeComponent(); }
        private static void ScrollPositionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { ((NowPlayingView)d).LyricsScroller.ScrollToVerticalOffset((double)e.NewValue); }
        private void Collapse_Click(object sender,RoutedEventArgs e) { CloseRequested?.Invoke(this,EventArgs.Empty); }
        private void Cover_Click(object sender,RoutedEventArgs e) { CoverRequested?.Invoke(this,EventArgs.Empty); }
        private void Lyrics_Click(object sender,RoutedEventArgs e) { LyricsRequested?.Invoke(this,EventArgs.Empty); }

        public void SetTrack(Song song,BitmapSource image)
        {
            TrackTitle.Text = song == null ? "选择一首喜欢的歌" : song.Title;
            TrackArtist.Text = song == null ? "" : song.Artist + " · " + song.Album;
            BackdropImage.Source = image;
            DefaultArtwork.Visibility = image == null ? Visibility.Visible : Visibility.Collapsed;
            LargeCover.Fill = image == null ? (Brush)new LinearGradientBrush(Color.FromRgb(53,99,94),Color.FromRgb(18,37,53),45) : new ImageBrush(image) { Stretch=Stretch.UniformToFill };
            Palette = CoverPalette.FromImage(image);
            BackdropColor1.BeginAnimation(GradientStop.ColorProperty,new ColorAnimation(Palette.Secondary,TimeSpan.FromMilliseconds(420)));
            BackdropColor2.BeginAnimation(GradientStop.ColorProperty,new ColorAnimation(Palette.Background,TimeSpan.FromMilliseconds(420)));
        }

        public void SetLyrics(IList<LyricLine> lyrics,string hint)
        {
            BeginAnimation(ScrollPositionProperty,null); currentLine=-1;following=true;
            lines=lyrics ?? new List<LyricLine>();LargeLyrics.Children.Clear();
            MissingLyricsPanel.Visibility = lines.Count==0 ? Visibility.Visible : Visibility.Collapsed;
            MissingLyricsText.Text = string.IsNullOrWhiteSpace(hint) ? "暂无歌词" : hint;
            foreach(LyricLine line in lines)
            {
                var text=new TextBlock { Text=string.IsNullOrEmpty(line.Text)?"♪":line.Text,FontSize=22,TextWrapping=TextWrapping.Wrap,LineHeight=34,Foreground=new SolidColorBrush(Color.FromRgb(181,197,208)),Opacity=0.65 };
                var button=new Button { Content=text,Tag=line.Seconds,Style=(Style)FindResource("LyricButton"),HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,4,0,4),ToolTip="双击或按 Enter 跳到这句" };
                button.MouseDoubleClick+=(s,e)=>{ SeekRequested?.Invoke((double)((Button)s).Tag);e.Handled=true; };
                button.PreviewKeyDown+=(s,e)=>{ if(e.Key==Key.Enter) {SeekRequested?.Invoke((double)((Button)s).Tag);e.Handled=true;} };
                LargeLyrics.Children.Add(button);
            }
            LyricsScroller.ScrollToTop();
        }

        public void UpdatePosition(double seconds)
        {
            int next=LrcLyrics.FindCurrent(lines,seconds);if(next==currentLine)return;
            if(currentLine>=0 && currentLine<LargeLyrics.Children.Count) StyleLine(currentLine,false);
            currentLine=next;
            if(next>=0) StyleLine(next,true);
            if(following && IsVisible) ScrollToCurrent();
        }

        private void StyleLine(int index,bool active)
        {
            var block=(TextBlock)((Button)LargeLyrics.Children[index]).Content;
            block.FontSize=active?27:22; block.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
            block.Foreground=new SolidColorBrush(active?Palette.Accent:Color.FromRgb(181,197,208)); block.Opacity=active?1:0.65;
        }

        public void ScrollToCurrent()
        {
            if(currentLine<0 || currentLine>=LargeLyrics.Children.Count) {LyricsScroller.ScrollToTop();return;}
            LargeLyrics.UpdateLayout();
            var line=(FrameworkElement)LargeLyrics.Children[currentLine];
            double top=line.TranslatePoint(new Point(0,0),LargeLyrics).Y+LargeLyrics.Margin.Top;
            double target=Math.Max(0,Math.Min(LyricsScroller.ScrollableHeight,top-(LyricsScroller.ViewportHeight-line.ActualHeight)/2));
            BeginAnimation(ScrollPositionProperty,null);SetValue(ScrollPositionProperty,LyricsScroller.VerticalOffset);
            BeginAnimation(ScrollPositionProperty,new DoubleAnimation(target,TimeSpan.FromMilliseconds(260)) {EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut }});
        }

        private void Lyrics_MouseWheel(object sender,MouseWheelEventArgs e) { following=false;BeginAnimation(ScrollPositionProperty,null); }
        private void Follow_Click(object sender,RoutedEventArgs e) {following=true;ScrollToCurrent();}
        private void View_SizeChanged(object sender,SizeChangedEventArgs e)
        {
            if(ArtContainer==null)return;
            ArtContainer.Width=ArtContainer.Height=Math.Max(190,Math.Min(310,ActualHeight-235));
            if(following && IsVisible) ScrollToCurrent();
        }
    }
}
