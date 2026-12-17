using Melody.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Melody.Services
{
    public sealed class ImportResult
    {
        public int Added, Lyrics, Covers, Preserved, Unmatched;
        public readonly List<string> Issues = new List<string>();
        public override string ToString() { return string.Format("新增 {0} 首音乐，保存 {1} 份歌词、{2} 张封面；保留 {3} 份已有设置，{4} 个素材未关联。",Added,Lyrics,Covers,Preserved,Unmatched); }
    }

    public static class BundleImporter
    {
        private sealed class Match { public Song Song; public string Path; public bool ExplicitChoice; }
        public static bool IsAudio(string path) { string ext=Path.GetExtension(path).ToLowerInvariant(); return ext==".mp3" || ext==".wav"; }
        public static bool IsCover(string path) { string ext=Path.GetExtension(path).ToLowerInvariant(); return ext==".jpg" || ext==".jpeg" || ext==".png"; }
        private static bool IsLyric(string path) { return string.Equals(Path.GetExtension(path),".lrc",StringComparison.OrdinalIgnoreCase); }
        private static bool Same(string a,string b) { return string.Equals(a,b,StringComparison.OrdinalIgnoreCase); }

        public static List<string> Expand(IEnumerable<string> input, ImportResult result)
        {
            var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase); var directories=new Stack<string>();
            foreach(string path in input) { if(Directory.Exists(path)) directories.Push(path); else if(File.Exists(path)) files.Add(Path.GetFullPath(path)); }
            while(directories.Count>0)
            {
                string dir=directories.Pop();
                try
                {
                    foreach(string file in Directory.GetFiles(dir)) if(IsAudio(file)||IsCover(file)||IsLyric(file)) files.Add(Path.GetFullPath(file));
                    foreach(string child in Directory.GetDirectories(dir)) if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0) directories.Push(child);
                }
                catch(Exception ex) { result.Issues.Add("无法读取文件夹 "+dir+"："+ex.Message); }
            }
            return files.OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToList();
        }

        // choose 返回选项下标；-1 表示保持未关联。无交互时绝不猜测歧义匹配。
        public static ImportResult Import(IEnumerable<string> input, IList<Song> library, AssetStore store, Func<string,string[],int> choose=null)
        {
            var result=new ImportResult(); var files=Expand(input,result);
            var assets=new HashSet<string>(files.Where(p=>IsLyric(p)||IsCover(p)),StringComparer.OrdinalIgnoreCase);
            foreach(string path in files.Where(IsAudio))
            {
                Song song=library.FirstOrDefault(s=>Same(s.FilePath,path));
                if(song==null) { song=new Song(path);library.Add(song);result.Added++; }
                foreach(string ext in new[]{".lrc",".jpg",".jpeg",".png"}) { string beside=Path.ChangeExtension(path,ext);if(File.Exists(beside)) assets.Add(beside); }
            }
            var matches=new List<Match>();
            foreach(string asset in assets)
            {
                string stem=Path.GetFileNameWithoutExtension(asset);
                var candidates=library.Where(s=>Same(Path.GetFileNameWithoutExtension(s.FilePath),stem)).ToArray();
                var nearby=candidates.Where(s=>Same(Path.GetDirectoryName(s.FilePath),Path.GetDirectoryName(asset))).ToArray();
                if(nearby.Length>0) candidates=nearby;
                bool explicitChoice=false; Song target=null;
                if(candidates.Length==1) target=candidates[0];
                else if(choose!=null && library.Count>0)
                {
                    if(candidates.Length==0) candidates=library.ToArray();
                    int selected=choose("为“"+Path.GetFileName(asset)+"”选择歌曲", candidates.Select(s=>s.Title+"  —  "+s.FilePath).ToArray());
                    if(selected>=0 && selected<candidates.Length) {target=candidates[selected];explicitChoice=true;}
                }
                if(target==null) {result.Unmatched++;continue;}
                matches.Add(new Match {Song=target,Path=asset,ExplicitChoice=explicitChoice});
            }
            foreach(var group in matches.GroupBy(m=>m.Song.Id+"|"+(IsLyric(m.Path)?"lyrics":"cover")))
            {
                var options=group.ToArray(); Match match=options[0]; Song song=match.Song; bool lyric=IsLyric(match.Path);
                if(lyric?store.Resolve(song.LyricsAsset)!=null:store.Resolve(song.CoverAsset)!=null) {result.Preserved++;continue;}
                if(options.Length>1)
                {
                    int selected=choose==null?-1:choose("“"+song.Title+"”有多份"+(lyric?"歌词":"封面")+"，请选择",options.Select(m=>m.Path).ToArray());
                    if(selected<0 || selected>=options.Length) {result.Unmatched+=options.Length;continue;}
                    match=options[selected];match.ExplicitChoice=true;
                }
                try
                {
                    if(lyric) {song.LyricsAsset=store.StoreLyrics(song,match.Path);result.Lyrics++;}
                    else {song.CoverAsset=store.StoreCover(song,match.Path);song.CoverIsCustom=match.ExplicitChoice;result.Covers++;}
                }
                catch(Exception ex) {result.Issues.Add(Path.GetFileName(match.Path)+"："+ex.Message);}
            }
            return result;
        }
    }
}
