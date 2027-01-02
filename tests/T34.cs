using System.Reflection; using Avalonia; using Avalonia.Controls; using IdeasBoard;
// The name of a project has its own strip, and the names on the map stay apart.
static class T34 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;} var keep=Settings.Now; Settings.Now=new Settings{Map=1}; var rnd=new Random(4);
  BoardView View(Note r){ r.Link(); var w=new BoardView(new BoardFile{Root=r,Version=3}); w.Measure(new Size(1280,800)); w.Arrange(new Rect(0,0,1280,800)); return w; }
  Rect Words(Note n)=>(Rect)typeof(BoardView).GetMethod("WordsRect",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,[n,n.Box,1.0])!;
  Rect Inner(Note p,Note k)=>new(p.Area.X+(k.X-p.IX)*p.K,p.Area.Y+(k.Y-p.IY)*p.K,k.W*p.K,k.H*p.K);
  foreach(Shape f in Enum.GetValues<Shape>()) { bool clear=true,within=true;
   for(int t=0;t<150;t++){ var r=new Note(); var p=new Note{Title=string.Join(' ',Enumerable.Repeat("Something",rnd.Next(1,7))),Body=t%2==0?"More about it":"",Shape=f,Due=t%3==0?Dues.Today:null,Tags=t%5==0?["one","two"]:null}; r.Add(p); for(int i=0;i<rnd.Next(1,7);i++) p.Add(new Note{Title="n"+i,X=rnd.Next(-900,900),Y=rnd.Next(-900,900)}); if(t%4==0){ double w=rnd.Next(200,900); p.SetBox(new(0,0,w,f is Shape.Circle or Shape.Square?w:f==Shape.Pill?w*0.5:rnd.Next(114,700))); p.Refit(); }
    r.Link(); var at=Words(p); clear&=p.Children.All(k=>!Inner(p,k).Intersects(at.Deflate(0.5))); within&=p.Box.Inflate(0.5).Contains(at); }
   Ok(clear,f+": the name never lies over what is inside"); Ok(within,f+": and stays in its shape"); }
  { // a board from before: what was inside reached up to the top
   var r=new Note(); var p=new Note{Title="Old",Shape=Shape.Square,X=0,Y=0,W=340,H=340,K=0.3}; p.Children.Add(new Note{X=0,Y=0,W=900,H=1000}); p.IX=-50; p.IY=-40; r.Children.Add(p); r.Link(); var k=p.Children[0]; Ok(!Inner(p,k).Intersects(Words(p))&&p.Box.Contains(Inner(p,k)),"a board of an earlier version makes room for the name"); Ok(k is{X:0,Y:0,W:900,H:1000},"and its notes stay as they lie"); double was=p.K; r.Link(); Ok(p.K==was,"once"); }
  { var r=new Note(); for(int i=0;i<24;i++){ var p=new Note{Title=i%3==0?"A":i%3==1?"Example: learn about the revolution":"New video",X=i%6*350,Y=i/6*350}; r.Add(p); p.Add(new Note{Title="x"}); } var w=View(r); var map=new MiniMap(w); map.Refresh(); void Set(string n,object? v)=>typeof(MiniMap).GetField(n,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(map,v); object Call(string n)=>typeof(MiniMap).GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(map,null)!;
   Set("_grown",1.0); Call("Fix"); var box=new Rect(0,0,map.Width,map.Height); var f=((double,double,double))Call("Fit"); var l=map.Names(f,box,null); Ok(l.Count>12&&l.All(a=>l.All(b=>a==b||!a.At.Intersects(b.At)))&&l.All(a=>box.Contains(a.At)),"no two names on the map touch: "+l.Count+" of 24"); var one=map.Names(f,box,r.Children[1]); Ok(one[^1].N==r.Children[1]&&box.Contains(one[^1].At),"the one under the pointer is said on top"); }
  Settings.Now=keep; return bad; }
}
