using MaterialDesignThemes.Wpf;
using Melody.Models;
using Melody.Services;
using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Melody
{
    public partial class MainWindow
    {
        private AssetStore Assets { get { return new AssetStore(Path.GetDirectoryName(libraryFile)); } }
        private void InitializeDetailView()
        {
            NowPlayingDetail.CloseRequested += (s,e) => SetDetailVisible(false);
            NowPlayingDetail.CoverRequested += (s,e) => ChooseCover_Click(s,new RoutedEventArgs());
            NowPlayingDetail.LyricsRequested += (s,e) => ChooseLyrics_Click(s,new RoutedEventArgs());
            NowPlayingDetail.SeekRequested += seconds =>
            {
                if(currentSong==null)return;
                if(mediaReady) ProgressSlider.Value=Math.Max(0,Math.Min(ProgressSlider.Maximum,seconds));
                else LoadAndPlay(currentSong,seconds);
            };
        }

        private void OpenDetails_Click(object sender,RoutedEventArgs e)
        {
            if(currentSong==null) {StatusText.Text="先播放或恢复一首歌曲，再展开歌词。";return;}
            SetDetailVisible(true);
        }

        private void SetDetailVisible(bool visible)
        {
            NowPlayingDetail.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            LibraryContent.Visibility=visible?Visibility.Collapsed:Visibility.Visible;
            if(visible)
            {
                ApplyDetailPalette();
                NowPlayingDetail.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220)));
                NowPlayingDetail.UpdateLayout();NowPlayingDetail.ScrollToCurrent();NowPlayingDetail.Focus();
            }
            else ApplyTheme(lightTheme);
        }

        private void Window_PreviewKeyDown(object sender,KeyEventArgs e)
        {
            if(e.Key==Key.Escape && NowPlayingDetail.Visibility==Visibility.Visible) {SetDetailVisible(false);e.Handled=true;}
        }

        private void ApplyDetailPalette()
        {
            if(NowPlayingDetail.Visibility!=Visibility.Visible)return;
            var helper = new MaterialDesignThemes.Wpf.PaletteHelper();
            var materialTheme = helper.GetTheme();
            materialTheme.SetBaseTheme(MaterialDesignThemes.Wpf.Theme.Dark);
            helper.SetTheme(materialTheme);
            var palette=NowPlayingDetail.Palette;
            Application.Current.Resources["PlayerBackground"]=new SolidColorBrush(palette.Background);
            Application.Current.Resources["AccentText"]=new SolidColorBrush(palette.Accent);
            Application.Current.Resources["AccentButton"]=new SolidColorBrush(palette.Accent);
            Application.Current.Resources["DividerBrush"]=new SolidColorBrush(palette.Secondary);
            SetBrush("AccentButtonText","#13252B");SetBrush("MainText","#F1F6FA");SetBrush("MutedText","#BCCDD8");
        }

        private void ReloadCurrentResources()
        {
            if(currentSong==null)return;
            double seconds=mediaReady?MusicPlayer.Position.TotalSeconds:resumeSeconds;
            LoadTrackPresentation(currentSong);UpdateLyrics(TimeSpan.FromSeconds(seconds));UpdateRecordAnimation();
        }

        private string AssignLyrics(Song song,string source)
        {
            if(storageBlocked)return "原音乐库读取失败，暂时无法保存歌词。";
            string before=song.LyricsAsset;
            try
            {
                song.LyricsAsset=Assets.StoreLyrics(song,source);
                string error=SaveLibrary();
                if(error!=null) {song.LyricsAsset=before;return error;}
            }
            catch(Exception ex) {song.LyricsAsset=before;return ex.Message;}
            try {if(song==currentSong)ReloadCurrentResources();}
            catch(Exception ex) {return "歌词已保存，但显示刷新失败，请重新打开歌曲："+ex.Message;}
            return null;
        }

        private string AssignCover(Song song,string source)
        {
            if(storageBlocked)return "原音乐库读取失败，暂时无法保存封面。";
            string before=song.CoverAsset;bool custom=song.CoverIsCustom;
            try
            {
                song.CoverAsset=Assets.StoreCover(song,source);song.CoverIsCustom=true;
                string error=SaveLibrary();
                if(error!=null) {song.CoverAsset=before;song.CoverIsCustom=custom;return error;}
            }
            catch(Exception ex) {song.CoverAsset=before;song.CoverIsCustom=custom;return ex.Message;}
            try {if(song==currentSong)ReloadCurrentResources();}
            catch(Exception ex) {return "封面已保存，但显示刷新失败，请重新打开歌曲："+ex.Message;}
            return null;
        }

        private void ChooseCover_Click(object sender,RoutedEventArgs e) {if(currentSong!=null)ChooseCoverForSong(currentSong,this);}

        private void ChooseCoverForSong(Song song,Window owner)
        {
            var picker=new OpenFileDialog {Title="为“"+song.Title+"”选择封面",Filter="专辑封面 (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",CheckFileExists=true};
            if(picker.ShowDialog(owner)!=true)return;
            try
            {
                BitmapSource image=AssetStore.ReadImage(picker.FileName);
                var dialog=MakeAssetWindow("预览专辑封面",owner,420);
                var panel=new StackPanel {Margin=new Thickness(24)};
                panel.Children.Add(new Image {Source=image,Height=285,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,16)});
                panel.Children.Add(new TextBlock {Text=Path.GetFileName(picker.FileName),TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,0,16)});
                var buttons=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
                var cancel=AssetButton("取消");cancel.IsCancel=true;cancel.Margin=new Thickness(0,0,10,0);
                var apply=AssetButton("使用这张封面");apply.IsDefault=true;apply.Click+=(s,e)=>dialog.DialogResult=true;
                buttons.Children.Add(cancel);buttons.Children.Add(apply);panel.Children.Add(buttons);dialog.Content=panel;
                if(dialog.ShowDialog()==true)ReportAssetResult(AssignCover(song,picker.FileName),"封面已保存："+song.Title,owner);
            }
            catch(Exception ex) {ReportAssetResult(ex.Message,"",owner);}
        }

        private void ChooseLyricsForSong(Song song,Window owner)
        {
            var picker=new OpenFileDialog {Title="为“"+song.Title+"”添加歌词",Filter="LRC 歌词 (*.lrc)|*.lrc",CheckFileExists=true};
            if(picker.ShowDialog(owner)==true)ReportAssetResult(AssignLyrics(song,picker.FileName),"歌词已保存，下次自动恢复："+song.Title,owner);
        }

        private void ReportAssetResult(string error,string success,Window owner)
        {
            StatusText.Text=error==null?success:"资源未保存："+error;
            if(error!=null)MessageBox.Show(owner,error,"资源未保存",MessageBoxButton.OK,MessageBoxImage.Information);
        }

        private Window MakeAssetWindow(string title,Window owner,double width)
        {
            return new Window {Title=title,Owner=owner,Width=width,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,FontFamily=FontFamily,
                Background=(Brush)FindResource("PanelBackground"),Foreground=(Brush)FindResource("MainText")};
        }
        private Button AssetButton(string label) {return new Button {Content=label,Style=(Style)FindResource("RoundedButton")};}

        private void EditSongAssets_Click(object sender,RoutedEventArgs e)
        {
            Song song=SongGrid.SelectedItem as Song;
            if(song==null) {StatusText.Text="请先选中要设置歌词和封面的歌曲。";return;}
            var dialog=MakeAssetWindow("歌曲资料",this,520);
            var panel=new StackPanel {Margin=new Thickness(25)};
            panel.Children.Add(new TextBlock {Text=song.Title,FontSize=22,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(new TextBlock {Text=song.Artist+" · "+song.Album,Margin=new Thickness(0,8,0,20),TextWrapping=TextWrapping.Wrap});
            var preview=new Image {Height=155,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left};panel.Children.Add(preview);
            var status=new TextBlock {Margin=new Thickness(0,15,0,16),TextWrapping=TextWrapping.Wrap};panel.Children.Add(status);
            Action refresh=()=>{preview.Source=Assets.GetCover(song);status.Text=(Assets.GetLyricsPath(song)==null?"歌词：尚未添加":"歌词：已关联，下次自动读取")+"\n"+(song.CoverIsCustom&&Assets.Resolve(song.CoverAsset)!=null?"封面：已保存自选图片":preview.Source==null?"封面：使用默认封面":"封面：自动读取");};
            var buttons=new StackPanel {Orientation=Orientation.Horizontal};
            var cover=AssetButton("选择 / 更换封面");cover.Margin=new Thickness(0,0,10,0);cover.Click+=(s,a)=>{ChooseCoverForSong(song,dialog);refresh();};
            var lyrics=AssetButton("添加 / 更换歌词");lyrics.Click+=(s,a)=>{ChooseLyricsForSong(song,dialog);refresh();};
            buttons.Children.Add(cover);buttons.Children.Add(lyrics);panel.Children.Add(buttons);
            panel.Children.Add(new TextBlock {Text="资源添加成功后立即保存，不需要重复导入。",FontSize=11,Margin=new Thickness(0,18,0,16),TextWrapping=TextWrapping.Wrap});
            var done=AssetButton("完成");done.HorizontalAlignment=HorizontalAlignment.Right;done.IsCancel=true;panel.Children.Add(done);
            refresh();dialog.Content=panel;dialog.ShowDialog();
        }

        private void SongGrid_RightClick(object sender,MouseButtonEventArgs e)
        {
            var source=e.OriginalSource as DependencyObject;
            var row=source==null?null:ItemsControl.ContainerFromElement(SongGrid,source) as DataGridRow;
            SongGrid.SelectedItem=row==null?null:row.Item;
        }

        private int ChooseImportMatch(string title,string[] choices)
        {
            string[] labels=new[]{"暂不关联，保持现有设置"}.Concat(choices.Select((value,index)=>(index+1)+". "+value)).ToArray();
            string selected=AskValue("关联歌词与封面",title,null,labels);
            return selected==null?-1:Array.IndexOf(labels,selected)-1;
        }

        private void ImportPaths(string[] paths)
        {
            if(!CanImportToLibrary())return;
            if(storageBlocked) {StatusText.Text="原音乐库读取失败，暂时无法导入。";return;}
            var result=BundleImporter.Import(paths,songs,Assets,ChooseImportMatch);
            SearchBox.Clear();RefreshNavigation(AllPage);
            if(currentSong!=null && (result.Lyrics>0||result.Covers>0))ReloadCurrentResources();
            SaveAndReport(result.ToString());
            if(result.Issues.Count>0)MessageBox.Show(this,string.Join("\n",result.Issues.Take(8))+ (result.Issues.Count>8?"\n另有 "+(result.Issues.Count-8)+" 项未导入。":""),"部分文件无法导入",MessageBoxButton.OK,MessageBoxImage.Information);
        }

        private sealed class FolderOwner : System.Windows.Forms.IWin32Window
        { public IntPtr Handle {get;private set;} public FolderOwner(IntPtr handle) {Handle=handle;} }
        private void ImportFolder_Click(object sender,RoutedEventArgs e)
        {
            if(!CanImportToLibrary())return;
            using(var picker=new System.Windows.Forms.FolderBrowserDialog {Description="选择音乐文件夹，将同时匹配同名歌词和封面",ShowNewFolderButton=false})
                if(picker.ShowDialog(new FolderOwner(new WindowInteropHelper(this).Handle))==System.Windows.Forms.DialogResult.OK)ImportPaths(new[]{picker.SelectedPath});
        }
        private void Window_DragOver(object sender,DragEventArgs e) {e.Effects=ActivePage==AllPage && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}
        private void Window_Drop(object sender,DragEventArgs e)
        {if(e.Data.GetDataPresent(DataFormats.FileDrop)) {ImportPaths((string[])e.Data.GetData(DataFormats.FileDrop));e.Handled=true;}}
    }
}
