using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Gridiron
{
    partial class Room
    {
        const string FilmTypes = "Game film|*.mp4;*.mov;*.m4v;*.wmv;*.avi;*.mkv|All files|*.*";
        void Choose(bool review)
        {
            Pause();
            var dialog=new OpenFileDialog { Filter=review ? "Gridiron review|*.json" : FilmTypes };
            if (dialog.ShowDialog(Window)==true) Open(dialog.FileName);
        }

        bool CanLeave()
        {
            Pause();
            if (!dirty) return true;
            var answer=MessageBox.Show(Window,"Save your changes before leaving this rep?","Gridiron",
                MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
            return answer==MessageBoxResult.No || (answer==MessageBoxResult.Yes && Save());
        }

        void Open(string path)
        {
            if (!CanLeave()) return;
            try
            {
                Review loaded=null;
                if (String.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase))
                {
                    if (new FileInfo(path).Length>16000000) throw new InvalidDataException("Review exceeds 16 MB.");
                    loaded=Review.Parse(File.ReadAllText(path));
                    if (loaded.FileName=="")
                    {
                        Reset(new Example(),loaded,""); Status("Practice review restored."); return;
                    }
                    path=Path.Combine(Path.GetDirectoryName(path),loaded.FileName);
                    if (!File.Exists(path))
                    {
                        var dialog=new OpenFileDialog { Title="Locate the original film — "+loaded.FileName, Filter=FilmTypes };
                        if (dialog.ShowDialog(Window)!=true) return;
                        path=dialog.FileName;
                    }
                }
                var film=new Video(path);
                try
                {
                    var first=film.Read(0);
                    if (loaded==null)
                        loaded=new Review { Width=first.W,Height=first.H,Fps=film.Fps,Count=film.Count };
                    else if (loaded.Width!=first.W || loaded.Height!=first.H || loaded.Count!=film.Count || Math.Abs(loaded.Fps-film.Fps)>0.001)
                        throw new InvalidDataException("Film dimensions, duration or frame rate differ from this review.");
                    loaded.FileName=Path.GetFileName(path);
                    Reset(film,loaded,path);
                }
                catch { film.Dispose(); throw; }
                Status("Local film  ·  "+r.Width+" × "+r.Height+"  ·  "+r.Fps.ToString("0.##")+" fps. Set the snap, then tag the defense.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(Window,ex.GetBaseException().Message+"\n\nUse a Gridiron review or try an H.264 MP4 with a constant frame rate.",
                    "Could not open film",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }

        string BaseName() { return file=="" ? "Practice" : Path.GetFileNameWithoutExtension(file); }
        bool Save()
        {
            Pause();
            var dialog=new SaveFileDialog { FileName=BaseName()+".gridiron.json",Filter="Gridiron review|*.json",DefaultExt="json" };
            if (dialog.ShowDialog(Window)!=true) return false;
            try
            {
                if (!dialog.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase)) throw new IOException("Save the review as JSON.");
                string data=r.Json();
                Review.Parse(data);
                string tmp=dialog.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    File.WriteAllText(tmp,data,new UTF8Encoding(false));
                    if (File.Exists(dialog.FileName)) File.Replace(tmp,dialog.FileName,null);
                    else File.Move(tmp,dialog.FileName);
                }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
                dirty=false; Status("Review saved. Keep the original film with the JSON."); return true;
            }
            catch (Exception ex) { MessageBox.Show(Window,ex.Message,"Could not save review"); return false; }
        }

        static void Snapshot(FrameworkElement view, string path, double scale)
        {
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth*scale),(int)Math.Ceiling(view.ActualHeight*scale),
                96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
            bmp.Render(view);
            var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var output=File.Create(path)) encoder.Save(output);
        }

        void Export()
        {
            Pause();
            var dialog=new SaveFileDialog { FileName=BaseName()+"-frame-"+r.Cursor+".png",Filter="Marked frame|*.png",DefaultExt="png" };
            if (dialog.ShowDialog(Window)!=true) return;
            try
            {
                if (!dialog.FileName.EndsWith(".png",StringComparison.OrdinalIgnoreCase)) throw new IOException("Use a PNG extension.");
                Snapshot(board,dialog.FileName,Math.Max(1,Math.Min(2,1920/board.ActualWidth)));
                Status("Current view exported to "+Path.GetFileName(dialog.FileName));
            }
            catch (Exception ex) { MessageBox.Show(Window,ex.Message,"Could not export frame"); }
        }

        public class Sample
        {
            public int track_id {get;set;}
            public int frame {get;set;}
            public double x {get;set;}
            public double y {get;set;}
        }
        public class Formation { public string label {get;set;} }
        public class MotionEvent { public string motion_type {get;set;} }
        public class Report
        {
            public Formation formation {get;set;}
            public MotionEvent motion_event {get;set;}
            public List<Sample> player_samples {get;set;}
        }

        void Import(Report report)
        {
            if (report == null || report.player_samples==null || report.player_samples.Count==0)
            {
                Status("No tracks returned. Check the local model and server version. Manual tagging is ready."); return;
            }
            Remember();
            int added=0;
            foreach (var track in report.player_samples.OrderBy(k=>k.frame).GroupBy(k=>k.track_id).OrderByDescending(g=>g.Count()))
            {
                var p=r.Players.FirstOrDefault(t=>t.DetectorId==track.Key);
                if (p==null && r.Players.Count>=100) break;
                foreach (var item in track)
                {
                    var k=new Mark(item.frame,item.x,item.y,"detector");
                    if (!k.Valid(r.Count)) continue;
                    if (p==null) { p=r.Add("P",k); p.DetectorId=track.Key; added++; }
                    if (!p.Keys.Any(old=>old.Frame==item.frame && old.Source!="detector")) p.Put(k);
                }
            }
            r.PipelineSummary="Detector   ·   "+(report.formation==null ? "unknown" : report.formation.label)+
                "   /   "+(report.motion_event==null ? "unknown" : report.motion_event.motion_type);
            Refresh();
            Status(added+" new tracks. Select P tags and change their roles. Verify IDs before using the read.");
        }

        async Task Detect()
        {
            Pause();
            if (file=="") return;
            if (MessageBox.Show(Window,"Send this clip to the optional Gridiron server on this PC? It stores the video and report locally. "+
                "This requires the Python backend and YOLO weights. Manual marks work without them.","Run local detector",
                MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK) return;
            Busy(true); Status("Running local detector…");
            try
            {
                using(var handler=new HttpClientHandler { UseProxy=false,AllowAutoRedirect=false })
                using(var http=new HttpClient(handler) { Timeout=TimeSpan.FromMinutes(4),MaxResponseContentBufferSize=8000000 })
                using(var data=new MultipartFormDataContent())
                {
                    data.Add(new StreamContent(File.OpenRead(file)), "video", "clip"+Path.GetExtension(file));
                    if (r.Snap.HasValue) data.Add(new StringContent(r.Snap.Value.ToString(CultureInfo.InvariantCulture)), "snap_frame");
                    using(var response=await http.PostAsync("http://127.0.0.1:8000/api/plays/analyse",data))
                    {
                        response.EnsureSuccessStatusCode();
                        var serializer=new JavaScriptSerializer { MaxJsonLength=8000000 };
                        Import(serializer.Deserialize<Report>(await response.Content.ReadAsStringAsync()));
                    }
                }
            }
            catch (Exception ex) { Status("Local detector unavailable. Continue tagging manually. "+ex.GetBaseException().Message); }
            finally { Busy(false); }
        }
    }
}
