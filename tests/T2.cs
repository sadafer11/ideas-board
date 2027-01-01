using IdeasBoard; using Avalonia; using System.Text.Json;
static class T2 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  bool Near(double a,double b,double e=1e-6)=>Math.Abs(a-b)<e;
  bool Inside(Note p)=>p.ContentBounds() is not {} q || (q.x0>=p.IX-1e-6&&q.y0>=p.IY-1e-6&&q.x1<=p.IX+p.Area.Width/p.K+1e-6&&q.y1<=p.IY+p.Area.Height/p.K+1e-6);
  var root=new Note(); root.Link(); var a=new Note{X=100,Y=100}; a.VK=a.K; root.Add(a);
  // becoming a project must not move the view inside
  var cam=new Camera(a,1,50,60); var before=cam.ToParent(); a.Add(new Note{X=200,Y=200}); var after=cam.ToParent();
  Ok(a.IsCircle&&a.W==a.H&&Near(before.TX,after.TX)&&Near(before.TY,after.TY)&&Near(before.S,after.S),"first note inside: turns into a circle, view does not move");
  var o=new Note{X=a.X+a.W-20,Y=a.Y+50}; root.Add(o); a.MakeRoom(); Ok(!o.Box.Intersects(a.Box),"neighbor steps aside for a new circle");
  // nested <-> main keeps contents fitting and the right shape
  var b=new Note{X=900}; b.VK=b.K; root.Add(b); b.Add(new Note{X=0,Y=0}); root.Remove(a); b.Add(a);
  Ok(!a.IsCircle&&a.W>a.H&&Inside(a)&&Inside(b),"circle moved into a project becomes a rectangle, all inside"); b.Remove(a); root.Add(a);
  Ok(a.IsCircle&&Near(a.W,a.H)&&Inside(a),"and a circle again on the main board");
  double w=a.Area.Width/a.K; a.SetBox(new Rect(a.X,a.Y,500,500)); Ok(Near(w,a.Area.Width/a.K),"resizing scales what is inside");
  a.Remove(a.Children[0]); Ok(!a.IsProject&&a.W==Note.DefaultW,"last note taken out: plain note again");
  // random trees from the old version
  var r=new Random(3); bool fit=true,apart=true,count=true; int fails=0;
  for(int t=0;t<300;t++){ var old=new Note(); old.Link(); int n=0;
   void Fill(Note p,int d){int c=r.Next(1,7);for(int i=0;i<c;i++){var k=new Note{X=r.Next(6)*300,Y=r.Next(5)*240,W=r.Next(140,420),H=r.Next(110,300)};k.Parent=p;p.Children.Add(k);n++;if(d<2&&r.Next(3)==0)Fill(k,d+1);} }
   Fill(old,0); old.Link(); old.UpgradeFromBoxes(); int m=0; void Walk(Note p){foreach(var c in p.Children){m++;Walk(c);} if(p.Parent!=null)fit&=Inside(p); for(int i=0;i<p.Children.Count;i++)for(int j=i+1;j<p.Children.Count;j++)if(p.Children[i].Box.Deflate(1).Intersects(p.Children[j].Box.Deflate(1)))fails++;}
   Walk(old); count&=m==n; }
  Ok(count,"300 old boards upgraded: no note lost"); Ok(fit,"everything still fits in its project"); Console.WriteLine("     overlapping pairs left: "+fails);
  return bad; } }
