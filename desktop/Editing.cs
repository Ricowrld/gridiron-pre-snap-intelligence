using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Gridiron
{
    partial class Room
    {
        Point down;
        Vector startPan;
        Point? dragAnchor;
        bool dragging, panning;

        void Mode(string value)
        {
            Pause(); mode=value; board.Draft.Clear();
            if (mode!="Select" && !board.ShowTags) Clean();
            foreach(var item in modes)
            {
                item.Value.Background=Board.Paint(item.Key==value ? "#344B54" : "#202C38");
                item.Value.Foreground=item.Key=="Select" || item.Key=="LOS" ? Brushes.White : Board.RoleBrush(item.Key);
            }
            board.Cursor=value=="Select" ? Cursors.Arrow : Cursors.Cross;
            Label("Instruction").Text=value=="Select" ?
                "Choose a position to add marks. Drag a tag to adjust it. Select a track below the read to separate a stack." :
                value=="Place" ? "Click the new position for the selected ID. This adds a mark at the current frame." :
                value=="LOS" ? "1 / 3    Click one end of the line of scrimmage. Esc cancels." :
                value=="S" ? "Click each deep safety at the snap. If one is off camera, set Safeties to Deep field cut off." :
                value=="CB" ? "Mark both outside corners at their feet. Set LOS to estimate their depth, or choose Corners." :
                "Click once per "+value+". Even the same spot creates a new ID. Esc to select. Mark a helmet for tracking.";
            board.InvalidateVisual();
        }
        void Clean()
        {
            board.ShowTags=!board.ShowTags;
            if (!board.ShowTags) Mode("Select");
            Btn("Clean").Content=board.ShowTags ? "Hide marks" : "Show marks";
            board.InvalidateVisual();
        }
        void Zoom(double z)
        {
            board.SetZoom(z,new Point(board.ActualWidth/2,board.ActualHeight/2));
            Btn("Fit").Content=board.Zoom==1 ? "Fit" : board.Zoom.ToString("0.#")+"×";
        }
        void Select(int id)
        {
            board.Selected=id;
            if (!board.ShowTags) Clean();
            Mode("Select"); Refresh();
        }
        void JumpKey(int direction)
        {
            if (Selected==null) return;
            Mark key=Selected.Keys.Where(k=>(k.Frame-r.Cursor)*direction>0).OrderBy(k=>Math.Abs(k.Frame-r.Cursor)).FirstOrDefault();
            if (key!=null) Move(key.Frame);
        }
        void Remove()
        {
            if (Selected==null) return;
            Remember(); r.Players.Remove(Selected); Select(0); Status("Track removed. Ctrl+Z restores it.");
        }
        void Occlude()
        {
            if (Selected==null) return;
            Mark key=Selected.At(r.Cursor);
            if (key==null) return;
            Remember();
            Selected.Put(new Mark(r.Cursor,key.X,key.Y,"hidden"));
            Mode("Select"); Refresh(); Status("Hidden until the next mark. Step to a clear frame and use Re-mark.");
        }

        static double Bound(double v) { return Math.Max(0,Math.Min(1,v)); }
        void Anchor(Point at)
        {
            Selected.Put(new Mark(r.Cursor,Bound(at.X),Bound(at.Y),"manual"));
            board.InvalidateVisual();
        }
        void Place(Point at)
        {
            if (mode=="LOS")
            {
                var line=board.Draft;
                if (line.Count==1 && (at-line[0]).Length<0.04)
                { Status("Choose a second point farther along the same line."); return; }
                if (line.Count==2 && Math.Abs(Review.Side(line[0],line[1],at))/(line[1]-line[0]).Length<0.02)
                { Status("Pick a point farther into the defense."); return; }
                line.Add(at); board.InvalidateVisual();
                Label("Instruction").Text=line.Count==1 ? "2 / 3    Click the other end of the line of scrimmage." :
                    "3 / 3    Click a point 10 yards into the defense. This sets scale and direction.";
                if (line.Count==3)
                {
                    Remember();
                    r.Line=line.Select(p=>new Mark(r.Cursor,p.X,p.Y,"manual")).ToList();
                    Mode("Select"); Refresh(); Status("LOS set. Recalibrate if the camera moves.");
                }
                return;
            }
            if (mode=="Place")
            {
                if (Selected!=null) { Remember(); Anchor(at); }
                Mode("Select"); Refresh(); return;
            }
            if (mode=="Select" || !Review.Roles.Contains(mode)) return;
            if (r.Players.Count>=100) { Status("This review has 100 tracks. Remove an unused one first."); return; }
            Remember();
            board.Selected=r.Add(mode,new Mark(r.Cursor,at.X,at.Y,"manual")).Id;
            Refresh();
            Status(Selected.Label()+" placed at frame "+r.Cursor+". Add another or press Esc to select.");
        }

        void WireBoard()
        {
            board.MouseWheel+=(s,e)=>{
                board.SetZoom(board.Zoom*(e.Delta>0 ? 1.28 : 1/1.28),e.GetPosition(board));
                Btn("Fit").Content=board.Zoom==1 ? "Fit" : board.Zoom.ToString("0.#")+"×";
                e.Handled=true;
            };
            board.MouseDown+=(s,e)=>{
                if (board.IsMouseCaptured) return;
                Pause(); board.Focus(); down=e.GetPosition(board);
                if (e.ChangedButton==MouseButton.Right || e.ChangedButton==MouseButton.Middle)
                {
                    panning=true; startPan=board.Pan; board.CaptureMouse(); board.Cursor=Cursors.Hand; return;
                }
                if (e.ChangedButton!=MouseButton.Left) return;
                if (mode=="Select")
                {
                    int id=board.Pick(down);
                    if (id==0) { board.Selected=0; Refresh(); return; }
                    Select(id);
                    dragAnchor=Selected.At(r.Cursor).Position();
                    board.CaptureMouse();
                }
                else if (board.View().Contains(down)) Place(board.Normal(down));
            };
            board.MouseMove+=(s,e)=>{
                Point here=e.GetPosition(board);
                if (panning)
                {
                    board.Pan=startPan+(here-down); board.Restrict(); board.InvalidateVisual();
                }
                else if (dragAnchor.HasValue && Selected!=null && (dragging || (here-down).Length>3))
                {
                    if (!dragging) { Remember(); dragging=true; }
                    Anchor(dragAnchor.Value+(board.Normal(here)-board.Normal(down)));
                }
            };
            board.MouseUp+=(s,e)=>board.ReleaseMouseCapture();
            board.LostMouseCapture+=(s,e)=>{
                if (dragging) Refresh();
                dragAnchor=null; panning=false; dragging=false;
                board.Cursor=mode=="Select" ? Cursors.Arrow : Cursors.Cross;
            };
        }

        void KeyboardInput(object sender, KeyEventArgs e)
        {
            if (busy || e.IsRepeat && e.Key!=Key.Right && e.Key!=Key.Left || board.IsMouseCaptured) return;
            if (Keyboard.Modifiers==ModifierKeys.Control && (e.Key==Key.S || e.Key==Key.O))
            {
                if (e.Key==Key.S) Save(); else Choose(false);
                e.Handled=true; return;
            }
            if (notes.IsKeyboardFocusWithin && e.Key!=Key.Escape) return;
            if (Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.Z) { Undo(); e.Handled=true; return; }
            if (Keyboard.Modifiers==ModifierKeys.Shift && Selected!=null &&
                (e.Key==Key.Up || e.Key==Key.Down || e.Key==Key.Left || e.Key==Key.Right))
            {
                var m=Selected.At(r.Cursor);
                if (m!=null)
                {
                    Remember();
                    Anchor(new Point(m.X+(e.Key==Key.Right ? 1.0 : e.Key==Key.Left ? -1.0 : 0)/frame.W,
                        m.Y+(e.Key==Key.Down ? 1.0 : e.Key==Key.Up ? -1.0 : 0)/frame.H));
                    Refresh();
                }
                e.Handled=true; return;
            }
            if (Keyboard.Modifiers!=ModifierKeys.None) return;
            switch (e.Key)
            {
                case Key.Space: Toggle(); break;
                case Key.Left: Move(r.Cursor-1); break;
                case Key.Right: Move(r.Cursor+1); break;
                case Key.D: Mode("DL"); break;
                case Key.S: Pin(r.Cursor); break;
                case Key.R: if (Selected!=null) Mode("Place"); break;
                case Key.Delete: Remove(); break;
                case Key.H: Clean(); break;
                case Key.Escape: Mode("Select"); board.Focus(); break;
                default: return;
            }
            e.Handled=true;
        }

        void Busy(bool value)
        {
            busy=value;
            ((UIElement)Window.Content).IsEnabled=!value;
            Mouse.OverrideCursor=value ? Cursors.Wait : null;
        }

        async Task Follow(int direction)
        {
            Mode("Select");
            var active=r.Players.Where(p=>group ? p.Role=="DL" : p==Selected)
                .Where(p=>p.At(r.Cursor)!=null && p.At(r.Cursor).Source!="held").ToList();
            if (active.Count==0) { Status("Re-mark the player on a clear frame before following."); return; }
            int count=active.Count, from=r.Cursor;
            int limit=Math.Max(1,(int)Math.Round(r.Fps*0.5));
            Remember(); Busy(true);
            try
            {
                int made=0;
                for (int i=0; i<limit; i++)
                {
                    int next=r.Cursor+direction;
                    if (next<0 || next>=r.Count) break;
                    // Keep the Media Foundation reader on its creating STA.
                    // Only the CPU patch search can run on the thread pool.
                    var decoded=video.Read(next);
                    int kept=await Task.Run(()=>Tracking.Advance(r,active,frame,decoded,r.Cursor,next));
                    if (kept==0) break;
                    made+=kept; r.Cursor=next; board.Film=decoded.Image(); frame=decoded;
                    Status("Following "+kept+" of "+count+"   ·   Frame "+next);
                    UpdateFrame();
                }
                if (made==0) { video.Read(from); Undo(); }
                Status(made+" assisted marks. "+(count!=active.Count ? (count-active.Count)+" stopped at an overlap, uncertain match or existing key. Re-mark to continue." :
                    "Check the results. Ctrl+Z reverses this run."));
            }
            catch (Exception ex) { Status("Tracking paused. "+ex.Message); }
            finally { Busy(false); Refresh(); }
        }
    }
}
