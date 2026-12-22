using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Gridiron Pre-Snap Intelligence")]
[assembly: AssemblyProduct("Gridiron Film Room")]
[assembly: AssemblyVersion("0.2.0.0")]

namespace Gridiron
{
    partial class Room
    {
        public readonly Window Window;
        readonly Board board = new Board { ClipToBounds=true, Focusable=true };
        readonly DispatcherTimer clock = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(15) };
        readonly Stopwatch timer = new Stopwatch();
        readonly Dictionary<string,Button> modes = new Dictionary<string,Button>();
        readonly List<string> undo = new List<string>();
        readonly double[] speeds = { 1, 0.5, 0.25 };
        readonly Slider seek;
        readonly TextBox notes;
        IFilm video;
        Review r;
        Frame frame;
        string file, mode = "Select";
        int start, speed;
        bool dirty, updating, group, busy;
        Player Selected { get { return r.Players.FirstOrDefault(p => p.Id == board.Selected); } }
        T Get<T>(string name) where T:class { return (T)Window.FindName(name); }
        Button Btn(string name) { return Get<Button>(name); }
        TextBlock Label(string name) { return Get<TextBlock>(name); }
        void Status(string message) { Label("Status").Text = message; Label("Status").ToolTip = message; }

        public Room()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Room.xaml"))
                Window = (Window)XamlReader.Load(stream);
            var bounds = SystemParameters.WorkArea;
            Window.Width = Math.Min(Window.Width,bounds.Width-22);
            Window.Height = Math.Min(Window.Height,bounds.Height-18);
            if (bounds.Width < 1300 || bounds.Height < 820) Window.WindowState=WindowState.Maximized;
            Get<Grid>("Field").Children.Add(board);
            seek = Get<Slider>("Seek"); notes = Get<TextBox>("Notes");
            Window.PreviewKeyDown += KeyboardInput;
            Window.Closing += (s,e) => { if (busy || !CanLeave()) e.Cancel = true; };
            Window.Closed += (s,e) => { Pause(); if (video != null) video.Dispose(); };
            Window.DragOver += (s,e) => {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Window.Drop += (s,e) => {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (!busy && files != null && files.Length > 0) Open(files[0]);
            };
            Btn("Help").Click += (s,e) => {
                Pause();
                MessageBox.Show(Window,
                    "1   Pause the film and press S at the snap. Use the arrows to step. Right-click Set snap to unpin.\n\n"+
                    "2   Press D and click each lineman, even in the same spot. Press Esc, then select an ID from Player tracks. Use the wheel to zoom and right-drag to pan. Shift + arrows nudges by one pixel.\n\n"+
                    "3   Mark a distinct helmet or jersey. Use the half-second arrows to follow in either direction. Click Follow one to switch to all DL. If a player disappears, choose Occluded. On the next clear frame, choose Re-mark. Use Ctrl+Z to undo.\n\n"+
                    "4   At the snap, mark deep safeties and both outside corners at their feet. Set LOS across the field and click 10 yards into the defense. You can also choose the shell, corner alignment and motion response directly. Select Deep field cut off for a cropped shot.\n\n"+
                    "5   Check the read after the snap. A ? is a held mark and ~ is interpolated. Ctrl+S saves the review beside your video. Export PNG saves the current view.",
                    "Gridiron   /   Quick guide",MessageBoxButton.OK,MessageBoxImage.Information);
            };
            Btn("Suggest").Click += (s,e) => {
                Pause();
                var guesses=r.Suggestions();
                if (guesses.Count==0) { Status("Set the snap and a full-width LOS. Only unassigned detections at the snap qualify."); return; }
                Remember();
                foreach(var item in guesses) { item.Key.Role=item.Value; item.Key.Suggested=true; }
                Move(r.Snap.Value); Refresh();
                Status("Review the "+guesses.Count+" roles with * marks. Use the role menu to confirm or correct.");
            };
            Btn("Example").Click += (s,e) => { if (CanLeave()) Practice(); };
            Btn("Open").Click += (s,e) => Choose(false);
            Btn("Load").Click += (s,e) => Choose(true);
            Btn("Export").Click += (s,e) => Export();
            Btn("Save").Click += (s,e) => Save();
            Btn("Play").Click += (s,e) => Toggle();
            Btn("Back").Click += (s,e) => Move(r.Cursor-1);
            Btn("Next").Click += (s,e) => Move(r.Cursor+1);
            Btn("Snap").Click += (s,e) => Pin(r.Cursor);
            Btn("Snap").MouseRightButtonUp += (s,e) => Pin(null);
            Btn("GoSnap").MouseRightButtonUp += (s,e) => Pin(null);
            Btn("GoSnap").Click += (s,e) => Move(r.Snap ?? r.Cursor);
            Btn("Speed").Click += (s,e) => {
                Pause(); speed = (speed+1)%speeds.Length; Btn("Speed").Content = speeds[speed]+"×";
            };
            Btn("Undo").Click += (s,e) => Undo();
            Btn("Clean").Click += (s,e) => Clean();
            Btn("Out").Click += (s,e) => Zoom(board.Zoom/1.4);
            Btn("Fit").Click += (s,e) => Zoom(1);
            Btn("In").Click += (s,e) => Zoom(board.Zoom*1.4);
            Btn("Track").Click += async (s,e) => await Follow(1);
            Btn("TrackBack").Click += async (s,e) => await Follow(-1);
            Btn("Group").Click += (s,e) => { group = !group; Refresh(); };
            Btn("Active").Click += (s,e) => Options("Active",Review.Roles, Array.IndexOf(Review.Roles, Selected.Role),
                i => { Selected.Role = Review.Roles[i]; Selected.Suggested = false; });
            Btn("Place").Click += (s,e) => Mode("Place");
            Btn("Hide").Click += (s,e) => Occlude();
            Btn("Delete").Click += (s,e) => Remove();
            Btn("PrevKey").Click += (s,e) => JumpKey(-1);
            Btn("NextKey").Click += (s,e) => JumpKey(1);
            Btn("Shell").Click += (s,e) => Options("Shell",Review.Shells,r.Shell,i => r.Shell=i);
            Btn("Corners").Click += (s,e) => Options("Corners",Review.Cushions,r.Corners,i => r.Corners=i);
            Btn("Motion").Click += (s,e) => Options("Motion",Review.Responses,r.Motion,i => r.Motion=i);
            Btn("Detect").Click += async (s,e) => await Detect();
            foreach (var key in new[] { "Select","DL","S","CB","LB","WR","LOS" })
            {
                var b = new Button { Content = key == "LOS" ? "Set LOS" : key };
                b.ToolTip = new Dictionary<string,string> {
                    {"Select","Esc   Select or drag a player"}, {"DL","D   Add a lineman, even on top of another"},
                    {"S","Mark deep safeties only"}, {"CB","Mark outside corners"}, {"LB","Mark a linebacker"},
                    {"WR","Mark a receiver"}, {"LOS","Calibrate a slanted line and depth with three clicks"}
                }[key];
                b.Click += (s,e) => Mode(key);
                modes[key] = b;
                Get<WrapPanel>("Tools").Children.Add(b);
            }
            notes.TextChanged += (s,e) => { if (!updating) { r.Notes=notes.Text; dirty=true; } };
            seek.ValueChanged += (s,e) => { if (!updating && r!=null) Move((int)Math.Round(seek.Value)); };
            seek.PreviewMouseDown += (s,e) => Pause();
            Get<Canvas>("Ticks").SizeChanged += (s,e) => Timeline();
            clock.Tick += (s,e) => {
                int next = start+(int)(timer.Elapsed.TotalSeconds*r.Fps*speeds[speed]);
                if (next>r.Cursor) Show(Math.Min(next,r.Count-1));
                if (r.Cursor==r.Count-1) Pause();
            };
            WireBoard();
            Practice();
        }

        void Practice()
        {
            Reset(new Example(), Example.Create(), "");
            Select(2);
            Status("Practice rep   ·   Drop your film here or open the ? guide.");
        }

        void Reset(IFilm source, Review review, string path)
        {
            Pause();
            Frame first;
            try { first=source.Read(review.Cursor); }
            catch { source.Dispose(); throw; }
            if (video!=null) video.Dispose();
            video=source; file=path; board.Play=r=review; frame=first;
            board.Selected=0; board.Film=frame.Image(); board.ShowTags=true;
            board.Zoom=1; board.Pan=new Vector(); group=false;
            undo.Clear();
            updating=true;
            seek.Maximum=r.Count-1;
            notes.Text=r.Notes;
            updating=false; dirty=false;
            Label("Kind").Text = path=="" ? "PRACTICE" : "FILM";
            Label("FilmTitle").Text = path=="" ? "Split safeties   /   4–2–5 front" : r.FileName;
            Btn("Detect").IsEnabled=path!="";
            Mode("Select");
            Refresh();
        }

        void Options(string name, string[] options, int selected, Action<int> change)
        {
            Pause();
            ContextMenu menu = new ContextMenu { PlacementTarget=Btn(name),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom };
            for (int i=0; i<options.Length; i++)
            {
                int index=i;
                var entry=new MenuItem { Header=options[i],IsChecked=i==selected,Padding=new Thickness(10,6,16,6) };
                entry.Click += (s,e) => { if (selected!=index || name=="Active") { Remember(); change(index); Refresh(); } };
                menu.Items.Add(entry);
            }
            menu.IsOpen=true;
        }

        void Pause()
        {
            clock.Stop(); timer.Stop(); Btn("Play").Content="\uE768";
        }
        void Toggle()
        {
            if (clock.IsEnabled) { Pause(); return; }
            if (r.Cursor==r.Count-1) Show(0);
            Mode("Select");
            start=r.Cursor; Btn("Play").Content="\uE769"; timer.Restart(); clock.Start();
        }
        void Move(int target) { Pause(); Show(Math.Max(0,Math.Min(r.Count-1,target))); }
        void Show(int target)
        {
            if (target==r.Cursor) return;
            try
            {
                var decoded=video.Read(target);
                frame=decoded; board.Film=decoded.Image(); r.Cursor=target;
            }
            catch (Exception ex) { Pause(); Status("Frame unavailable. "+ex.Message); }
            UpdateFrame();
        }
        void Pin(int? target)
        {
            Remember(); r.Snap=target; Refresh();
            Status(target.HasValue ? "Coverage is pinned to the snap. Right-click Set snap to unpin." : "Coverage follows the playhead.");
        }

        void Remember()
        {
            Pause();
            if (undo.Count>=32) undo.RemoveAt(0);
            undo.Add(r.Json()); dirty=true;
        }

        void Undo()
        {
            Pause();
            if (undo.Count==0) return;
            var restored=Review.Parse(undo.Last());
            undo.RemoveAt(undo.Count-1);
            restored.Cursor=r.Cursor; restored.Notes=r.Notes;
            board.Play=r=restored;
            if (Selected==null) board.Selected=0;
            Mode("Select"); Refresh(); dirty=true; Status("Last change undone.");
        }

        void Timeline()
        {
            var canvas=Get<Canvas>("Ticks");
            canvas.Children.Clear();
            if (r==null || r.Count<2) return;
            Action<int,bool> tick = (index,snap) => {
                var marker=new Border { Width=snap ? 3 : 2, Height=snap ? 20 : 5, Background=Board.Paint(snap ? "#80F3BD" : "#FFBE66") };
                Canvas.SetLeft(marker,canvas.ActualWidth*index/(r.Count-1)); Canvas.SetBottom(marker,1);
                canvas.Children.Add(marker);
            };
            if (Selected!=null) foreach (var key in Selected.Keys.Where(k => k.Source!="assist" && k.Source!="detector")) tick(key.Frame,false);
            if (r.Snap.HasValue) tick(r.Snap.Value,true);
        }

        void Refresh()
        {
            Btn("Undo").IsEnabled=undo.Count>0;
            Btn("GoSnap").IsEnabled=r.Snap.HasValue;
            Btn("GoSnap").Content=r.Snap.HasValue ? "Snap  "+r.Snap : "No snap";
            Btn("Shell").Content=Review.Shells[r.Shell]+"   ▾";
            Btn("Corners").Content=Review.Cushions[r.Corners]+"   ▾";
            Btn("Motion").Content=Review.Responses[r.Motion]+"   ▾";
            Btn("Clean").Content=board.ShowTags ? "Hide marks" : "Show marks";
            Btn("Fit").Content=board.Zoom==1 ? "Fit" : board.Zoom.ToString("0.#")+"×";
            Label("Count").Text=r.Players.Count(p=>p.Role=="DL")+" DL   /   "+r.Players.Count+" total";
            Label("Analysis").Text=r.PipelineSummary;
            Label("Analysis").Visibility=String.IsNullOrEmpty(r.PipelineSummary) ? Visibility.Collapsed : Visibility.Visible;
            Btn("Suggest").Visibility=r.Players.Any(p=>p.DetectorId.HasValue) ? Visibility.Visible : Visibility.Collapsed;
            var roster=Get<WrapPanel>("Roster"); roster.Children.Clear();
            foreach(var p in r.Players.OrderBy(p=>Array.IndexOf(Review.Roles,p.Role)))
            {
                var color=Board.RoleBrush(p.Role);
                var b=new Button { Content=p.Label()+(p.Suggested ? "*" : ""),Background=p==Selected ? color : Board.Paint("#202C38"),
                    Foreground=p==Selected ? Board.Paint("#101820") : color, Padding=new Thickness(9,5,9,5),
                    Margin=new Thickness(0,0,5,6), ToolTip="Select "+p.Label()+" independently of nearby players" };
                b.Click+=(s,e)=>Select(p.Id);
                roster.Children.Add(b);
            }
            foreach (string id in new[]{"Place","Hide","Delete","Active"}) Btn(id).IsEnabled=Selected!=null;
            Btn("Active").Content=Selected==null ? "Pick a mark" : Selected.Label()+"   ▾";
            Btn("Active").Foreground=Selected==null ? Brushes.Silver : Board.RoleBrush(Selected.Role);
            Btn("Group").Content=group ? "Follow all DL" : "Follow one";
            Btn("Group").Foreground=group ? Board.Paint("#80F3BD") : Brushes.White;
            Timeline(); UpdateFrame();
        }

        void UpdateFrame()
        {
            updating=true; seek.Value=r.Cursor; updating=false;
            board.InvalidateVisual();
            Label("Clock").Text=String.Format("{0:mm\\:ss\\.ff}   F {1} / {2}",TimeSpan.FromSeconds(r.Cursor/r.Fps),r.Cursor,r.Count-1);
            var read=r.Read();
            Label("Read").Text=read.Pick; Label("Strength").Text=read.Strength;
            Label("Why").Text=read.Cues; Label("Check").Text=read.Check;
            Label("Alternative").Text="Also possible   ·   "+read.Alternative;
            Label("Alternative").Visibility=read.Alternative=="" ? Visibility.Collapsed : Visibility.Visible;
            Label("ReadFrame").Text=(r.Snap.HasValue ? "Snap" : "Frame")+" "+read.Frame+"   ·   Confirm after the snap.";
            var selected=Selected;
            Mark key=selected==null ? null : selected.At(r.Cursor);
            Btn("PrevKey").IsEnabled=selected!=null && selected.Keys.Any(k=>k.Frame<r.Cursor);
            Btn("NextKey").IsEnabled=selected!=null && selected.Keys.Any(k=>k.Frame>r.Cursor);
            bool canTrack=group ? r.Players.Any(p=>p.Role=="DL" && p.At(r.Cursor)!=null && p.At(r.Cursor).Source!="held")
                                  : key!=null && key.Source!="held";
            Btn("Track").IsEnabled=canTrack && r.Cursor<r.Count-1;
            Btn("TrackBack").IsEnabled=canTrack && r.Cursor>0;
            Btn("Hide").IsEnabled=key!=null;
            Label("Detail").Text=selected==null ? "Pick a tag here to separate overlapping players." :
                selected.Label()+"  ·  "+selected.Keys.Count+" marks  ·  "+(key==null ? "hidden — use Re-mark" :
                key.Source=="held" ? "? held — re-mark to follow" : key.Source=="between" ? "~ interpolated" : key.Source);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                var app = new Application();
                var room = new Room();
                if (args.Length>0 && File.Exists(args[0])) room.Open(Path.GetFullPath(args[0]));
                return app.Run(room.Window);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.GetBaseException().Message,"Gridiron",MessageBoxButton.OK,MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
