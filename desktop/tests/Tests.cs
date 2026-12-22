using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Gridiron
{
    class Tests
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                var app = new Application();
                System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var ui = new Room();
                ui.Test(args[0].Substring(8),args[1].Substring(5));
                GC.KeepAlive(app);
                return 0;
            }
            catch (Exception e) { Console.WriteLine(e); return 1; }
        }
    }

    // A tiny uncompressed AVI with a known, asymmetric moving patch. Exercise
    // the real Windows decoder instead of assuming decoded frames match memory.
    static class Fixture
    {
        const int W=120, H=80, N=24, Bytes=W*H*3;

        static byte[] Chunk(string code, Action<BinaryWriter> fill)
        {
            using (var stream=new MemoryStream())
            using (var w=new BinaryWriter(stream))
            {
                w.Write(code.ToCharArray()); w.Write(0); fill(w);
                int size=(int)stream.Length-8;
                if (size%2!=0) w.Write((byte)0);
                stream.Position=4; w.Write(size);
                return stream.ToArray();
            }
        }

        public static void Write(string path)
        {
            File.WriteAllBytes(path,Chunk("RIFF",avi=>{
                avi.Write("AVI ".ToCharArray());
                avi.Write(Chunk("LIST",hd=>{
                    hd.Write("hdrl".ToCharArray());
                    hd.Write(Chunk("avih",a=>{
                        foreach(int i in new[]{50000,20*Bytes,0,16,N,0,1,Bytes,W,H,0,0,0,0}) a.Write(i);
                    }));
                    hd.Write(Chunk("LIST",st=>{
                        st.Write("strl".ToCharArray());
                        st.Write(Chunk("strh",s=>{
                            s.Write("vidsDIB ".ToCharArray());
                            foreach(int i in new[]{0,0,0,1,20,0,N,Bytes,-1,0,0,W+(H<<16)}) s.Write(i);
                        }));
                        st.Write(Chunk("strf",s=>{
                            foreach(int i in new[]{40,W,H,1+(24<<16),0,Bytes,0,0,0,0}) s.Write(i);
                        }));
                    }));
                }));
                avi.Write(Chunk("LIST",movie=>{
                    movie.Write("movi".ToCharArray());
                    for (int f=0;f<N;f++)
                        movie.Write(Chunk("00db",img=>{
                            var rng=new Random(634);
                            for(int y=H-1;y>=0;y--) for(int x=0;x<W;x++)
                                for(int ch=0;ch<3;ch++)
                                    img.Write((byte)((Math.Abs(x-30-f)<=9 && Math.Abs(y-24)<=9) ? rng.Next(255) : 12));
                        }));
                }));
                avi.Write(Chunk("idx1",index=>{
                    for(int f=0;f<N;f++)
                    {
                        index.Write("00db".ToCharArray()); index.Write(16);
                        index.Write(4+f*(Bytes+8)); index.Write(Bytes);
                    }
                }));
            }));
        }
    }

    partial class Room
    {
        static void Assert(bool test, string name)
        {
            if (!test) throw new Exception("Failed: "+name);
            Console.WriteLine("OK  "+name);
        }

        static Frame Patch(int shift)
        {
            var target=new Frame(100,80);
            var rng=new Random(432);
            for (int y=0;y<80;y++) for (int x=0;x<85;x++)
                for (int ch=0; ch<3; ch++)
                    target.Pixels[((y*target.W+x+shift)*4)+ch]=(byte)rng.Next(255);
            return target;
        }

        void PumpFollow(int direction)
        {
            var context=new DispatcherFrame();
            var task=Follow(direction);
            if (!task.IsCompleted)
            {
                task.GetAwaiter().OnCompleted(()=>context.Continue=false);
                Dispatcher.PushFrame(context);
            }
            task.GetAwaiter().GetResult();
        }

        public void Test(string preview, string clip)
        {
            var root=(FrameworkElement)Window.Content;
            root.Measure(new Size(1400,846)); root.Arrange(new Rect(0,0,1400,846)); root.UpdateLayout();
            if (preview!="") Snapshot(root,preview,1);
            Assert(r.Read().Pick=="Cover 4","demo calibrated read");
            Assert(board.Tags.Count==8,"eight visible labels");
            Assert(board.Tags.Values.All(a=>board.Tags.Values.Count(b=>b.IntersectsWith(a))==1),"distinct labels");
            root.Measure(new Size(1010,637)); root.Arrange(new Rect(0,0,1010,637)); root.UpdateLayout();
            if (preview!="") Snapshot(root,Path.ChangeExtension(preview,"small.png"),1);
            var predicted=Review.Parse(r.Json());
            foreach(var p in predicted.Players) { p.Role="P"; p.DetectorId=p.Id; foreach(var k in p.Keys) k.Source="detector"; }
            var roles=predicted.Suggestions();
            Assert(roles.Count==8 && roles.All(item=>item.Value==r.Players.Single(p=>p.Id==item.Key.Id).Role),"calibrated detector role suggestions");
            predicted.Players[0].Role="WR";
            Assert(!predicted.Suggestions().ContainsKey(predicted.Players[0]),"suggestions leave assigned roles alone");
            predicted.Line.Clear(); Assert(predicted.Suggestions().Count==0,"skip suggestions without LOS");
            var example=Review.Parse(r.Json());
            Assert(example.Players.Count==8 && example.Snap==Example.Snap && example.Coverage.Pick=="Cover 4","review round trip");
            example.Shell=4; Assert(example.Read().Pick=="No read","cropped frame abstains");
            example.Shell=2; Assert(example.Read().Pick=="Cover 3","single high with off corners");
            example.Motion=1; Assert(example.Read().Pick=="Cover 1","single high with trail");
            example.Shell=1; Assert(example.Read().Pick=="Cover 0","confirmed zero with trail");
            example.Shell=3; Assert(example.Read().Pick=="2-Man","two high with trail");
            example.Motion=2; example.Corners=2; Assert(example.Read().Pick=="Cover 2","squat corners");
            example.Corners=4; Assert(example.Read().Pick=="Cover 6","split corners");
            example.Shell=0; example.Players.Clear();
            Assert(example.Read().Pick=="No read","no marks cannot imply zero");
            example.Line=new List<Mark> { new Mark(0,.2,.2,"manual"),new Mark(0,.3,.8,"manual"),new Mark(0,.5,.5,"manual") };
            Assert(Math.Abs(example.Depth(new Mark(0,.375,.5,"manual"))-5)<.001,"angled line depth");
            example.Line.Reverse(0,2);
            Assert(Math.Abs(example.Depth(new Mark(0,.375,.5,"manual"))-5)<.001,"line direction invariant");
            var player=example.Add("S",new Mark(10,.3,.3,"manual"));
            player.Put(new Mark(20,.5,.3,"manual"));
            Assert(Math.Abs(player.At(15).X-.4)<1e-6 && player.At(15).Source=="between","interpolated mark");
            Assert(example.Read().Pick=="No read","held player excluded from read");
            player.Put(new Mark(14,.3,.3,"hidden"));
            Assert(player.At(14)==null && player.At(18)==null && player.At(20)!=null,"occlusion then recovery");
            var src=Patch(0); var dst=Patch(3);
            var seed=new Mark(0,.43,.5,"manual");
            var match=Tracking.Match(src,dst,seed,1);
            Assert(match!=null && Math.Abs(match.X-.46)<1e-6 && match.Y==.5,"forward patch match");
            Assert(Math.Abs(Tracking.Match(dst,src,match,0).X-.43)<1e-6,"reverse patch match");
            Assert(Tracking.Match(src,new Frame(100,80),seed,1)==null,"lost patch stops");
            var crowded=new Review();
            crowded.Add("DL",seed); crowded.Add("DL",new Mark(0,.43,.5,"manual"));
            var active=crowded.Players.ToList();
            Assert(Tracking.Advance(crowded,active,src,dst,0,1)==0 && crowded.Players.All(p=>p.Keys.Count==1),"no merged assisted marks");

            Move(0); Select(1);
            PumpFollow(1);
            Assert(r.Cursor==15 && Selected.At(15).Source=="assist","follow half a second in practice");
            Undo();
            Assert(Selected.At(15).Source=="between","undo restores pre-assist keys");
            Move(90); Mode("DL"); var here=new Point(.48,.55);
            Place(here); int first=Selected.Id; Place(here); int second=Selected.Id;
            root.UpdateLayout();
            if(preview!="") Snapshot(root,Path.ChangeExtension(preview,"stack.png"),1);
            Assert(first!=second && board.Tags.Count==10 && !board.Tags[first].IntersectsWith(board.Tags[second]),"two IDs on one pixel");
            Assert(board.Pick(board.Tags[first].TopLeft+new Vector(2,2))==first &&
                   board.Pick(board.Tags[second].TopLeft+new Vector(2,2))==second,"pick either tag in stack");
            Select(first); Mode("Place"); Place(new Point(.52,.6));
            Assert(Selected.At(90).X==.52 && r.Players.Last().At(90).X==.48,"re-anchor only selected ID");
            Undo(); Assert(Selected.At(90).X==.48,"undo placement");
            Zoom(3); var q=board.Normal(board.Screen(here));
            Assert((q-here).Length<1e-6,"zoom coordinates round trip");
            var sample=new Report { player_samples=new List<Sample> { new Sample{ frame=90,track_id=50,x=.23,y=.24 } } };
            Import(sample); Select(r.Players.Last().Id); Mode("Place"); Place(here); Import(sample);
            Assert(Selected.At(90).Source=="manual" && r.Players.Count==11,"detector rerun protects edits");
            string movie=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".avi");
            try
            {
                Fixture.Write(movie);
                var film=new Video(movie);
                Reset(film,new Review { Width=120, Height=80, Fps=film.Fps, Count=film.Count, Cursor=12, FileName=Path.GetFileName(movie) },movie);
                Assert(r.Count==24 && Math.Abs(r.Fps-20)<0.01,"native AVI timing");
                Mode("DL"); Place(new Point(42.0/120,.3)); PumpFollow(-1);
                Assert(r.Cursor==2 && Math.Abs(Selected.At(2).X*120-32)<.01,"ten reverse tracking steps on moving patch");
                Move(12); PumpFollow(1);
                Assert(r.Cursor==22 && Math.Abs(Selected.At(22).X*120-52)<.01,"ten forward tracking steps on moving patch");
                string json=Path.ChangeExtension(movie,"gridiron.json");
                try
                {
                    File.WriteAllText(json,r.Json());
                    dirty=false; Open(json);
                    Assert(r.Cursor==22 && r.Players.Single().Keys.Count==21,"video and saved marks reopen together");
                }
                finally { File.Delete(json); }
            }
            finally { video.Dispose(); File.Delete(movie); }
            if (clip!="")
            {
                using (var test=new Video(clip))
                {
                    var start=test.Read(0); var end=test.Read(test.Count-1);
                    Assert(start.W>0 && start.H>0 && start.W==end.W,"decodes MP4 start to end");
                    Assert(test.Read(0).Pixels.SequenceEqual(start.Pixels),"reverse seek returns identical frame");
                }
                dirty=false;
                Open(clip);
                Assert(file==clip && r.Players.Count==0 && r.Snap==null && board.Zoom==1,"opening film resets demo");
                Move(Math.Min(24,r.Count-1)); Mode("DL"); Place(new Point(.5,.5));
                PumpFollow(-1);
                Console.WriteLine(Label("Status").Text);
                Assert(!busy && !Label("Status").Text.StartsWith("Tracking paused"),"real video reverse assist on native decoder");
            }
            video.Dispose();
        }
    }
}
