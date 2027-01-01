using IdeasBoard; using Avalonia;
static class T8 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  Note F(string t,int y,string? on,double? r)=>new Note{Title=t,Kind=ElementKind.Link,W=180,Film=new FilmInfo{Year=y,Watched=true,WatchedOn=on==null?null:DateOnly.Parse(on),MyRating=r}};
  var root=new Note{Title="Main board"}; root.Link(); var p=new Note{Title="Films",Shelf=new ShelfInfo{Of=Films.Group}}; root.Add(p);
  var w=new Note{Title="Watched",Shelf=new ShelfInfo{Of=Films.Watched}}; p.Add(w); foreach(var f in new[]{F("Old",1954,"2024-02-03",5),F("New",2019,"2026-05-01",2.5),F("Mid",1994,"2024-08-01",null),F("None",1999,null,4)}) w.Add(f);
  var other=new Note{Title="Loose"}; p.Add(other);
  var view=new BoardView(new BoardFile{Root=root}); view.AlbumsOfFilms();
  Ok(w.Album?.By=="year"&&w.Children.Count==4&&w.W==AlbumInfo.PileW&&!w.IsCircle,"a shelf from before turns into an album");
  var g=BoardView.AlbumGroups(w); Ok(string.Join(",",g.Select(x=>x.Name+x.Items.Count))=="20261,20242,No date1"&&g[1].Items[0].Title=="Mid","films stand by year, newest first");
  view.OrderAlbum(w,"rating"); Ok(string.Join(",",BoardView.AlbumGroups(w).Select(x=>x.Name))=="Loved it,Liked it,It was fine,Not rated","by rating"); view.OrderAlbum(w,"decade"); Ok(BoardView.AlbumGroups(w)[0].Name=="2010s","by decade");
  var own=new Note{Title="Mine"}; BoardView.MakeAlbum(own,""); p.Add(own); own.X=900;
  Ok(!BoardView.CanHold(w,[other])&&BoardView.CanHold(own,[other])&&!BoardView.CanHold(own,[w]),"what may go into which album");
  view.SendTo([w.Children[0]],own); Ok(w.Children.Count==4&&own.Children.Count==1&&own.Children[0].Id!=w.Children[0].Id&&own.Children[0].Film!=null,"a film in your own album stays in Watched too");
  view.SendTo([other],own); Ok(own.Children.Count==2&&other.Parent==own&&!p.Children.Contains(other),"anything else moves");
  view.SendTo([own.Children[0]],w); Ok(own.Children.Count==2&&w.Children.Count==4,"nothing can be put into Watched by hand");
  view.Undo(); view.Undo(); Ok(view.Root.Find(own.Id)!.Children.Count==0&&view.Root.Find(other.Id)!.Parent!.Title=="Films","both can be undone");
  root=view.Root; p=root.Children[0]; own=root.Find(own.Id)!; w=root.Find(w.Id)!;
  // laying out
  for(int i=0;i<30;i++) w.Children.Add(F("F"+i,1980,"2025-01-01",null)); w.Link(); w.Album!.By="year"; Note.CountVersion++; w.Album.Sorted=null; BoardView.Lay(w); var r=w.Album.Rows.First(x=>x.Name=="2025");
  Ok(r.Items.Count==30&&r.Most>0&&r.Items.All(c=>c.Y==r.Items[0].Y)&&r.Items[1].X-r.Items[0].X>=r.Items[0].W,"a long row slides"); Ok(w.Album.Rows.Zip(w.Album.Rows.Skip(1)).All(z=>z.First.Top+z.First.High<z.Second.Label),"rows do not overlap");
  double high=w.Album.Panel.Height; w.Album.Wide.Add("2025"); BoardView.Lay(w); r=w.Album.Rows.First(x=>x.Name=="2025"); Ok(w.Album.Panel.Height>=high&&w.Album.Tall>w.Album.Panel.Height/0.6&&r.Items.Max(c=>c.X+c.W)<1540&&!r.Items.SelectMany((c,i)=>r.Items.Skip(i+1).Select(d=>c.Box.Intersects(d.Box))).Any(x=>x),"show all wraps it without overlaps");
  var pic=new Note{Kind=ElementKind.Image,MediaW=1000,MediaH=2000,W=800,H=1600}; own.Add(pic); BoardView.Lay(own); Ok(pic.H<=341&&Math.Abs(pic.H/pic.W-2)<0.01,"a large picture fits on a shelf");
  var box=own.Box; view.AsBoard(own); Ok(own.Album==null&&own.Children.Count==1&&own.IsProject,"an album can be a project again"); view.AsAlbum(own); Ok(own.Album!=null&&own.W==AlbumInfo.PileW,"and an album again");
  Store.Save(new BoardFile{Root=root}); var b=Store.Load(out _).Root; Ok(b.Find(w.Id)!.Album!.By=="year"&&!b.Find(w.Id)!.Album!.Open,"albums are saved, closed"); Ok(!System.IO.File.ReadAllText(Path.Combine(Store.Folder,"board.json")).Contains("Panel"),"without where they lay open");
  // tidy
  var t=new Note{Title="T"}; root.Add(t); var rnd=new Random(3); for(int i=0;i<25;i++) t.Add(new Note{Title="n"+(char)('a'+i),X=rnd.Next(2000),Y=rnd.Next(2000),Color=i%3}); foreach(var way in Enumerable.Range(0,5)){ view.Tidy(t,way); view.EndSlide(); bool over=false; for(int i=0;i<25;i++)for(int j=i+1;j<25;j++)over|=t.Children[i].Box.Intersects(t.Children[j].Box); if(over) Ok(false,"tidy way "+way+" overlaps "+string.Join(" ",t.Children.Take(9).Select(c=>(int)c.X+","+(int)c.Y+","+(int)c.W+","+(int)c.H))); }
  Ok(true,"tidying five ways"); view.SendToNew([t.Children[0],t.Children[1]],"Both"); Ok(t.Children.Count==24&&t.Children.Any(c=>c.Title=="Both"&&c.Children.Count==2),"sent to a new project");
  // outlines
  bool fits=true, inside=true, steady=true; var sh=new Note{Title="S",W=300}; root.Add(sh); for(int i=0;i<7;i++) sh.Add(new Note{X=rnd.Next(1500),Y=rnd.Next(1500)}); double w0=sh.W; var mid0=sh.Box.Center;
  foreach(var f in new[]{Shape.Hexagon,Shape.Pill,Shape.Square,Shape.Rectangle,Shape.Hexagon,Shape.Rectangle,Shape.Pill,Shape.Circle}){ sh.Shape=f; sh.Reshape(); var q=sh.ContentBounds()!.Value; var ar=sh.Area; fits&=q.x0>=sh.IX&&q.y0>=sh.IY&&q.x1<=sh.IX+ar.Width/sh.K&&q.y1<=sh.IY+ar.Height/sh.K;
    foreach(var c in new[]{ar.TopLeft,ar.TopRight,ar.BottomLeft,ar.BottomRight}) inside&=Shapes.Contains(f,sh.Box,c); var z=Shapes.Fit(f,sh.W,sh.H,true); steady&=Math.Abs(z.Width-sh.W)+Math.Abs(z.Height-sh.H)<0.01; }
  Ok(fits&&inside,"what a project holds fits in every shape"); Ok(steady&&Math.Abs(sh.W-w0)<1&&Math.Abs(sh.Box.Center.X-mid0.X)<0.01,"going through the shapes ends where it began: "+w0+" "+sh.W);
  sh.Shape=null; Settings.Now.Shape=Shape.Hexagon; var hf=new BoardFile{Root=root,Shape=Shape.Circle}; var hv=new BoardView(hf); Ok(Math.Abs(sh.H-sh.W*0.87)<1&&hf.Shape==Shape.Hexagon,"another board takes over the usual shape"); Settings.Now.Shape=Shape.Circle; hf.Shape=Shape.Hexagon; hv=new BoardView(hf); Ok(sh.IsCircle&&sh.W==sh.H,"and back");
  // boards
  int n=root.Children.Count; Boards.Load(); Store.Save(new BoardFile{Root=root}); var e=Boards.Add("Work"); Boards.Send(e,[new Note{Title="Hello"}]); Ok(Store.Read(e)!.Root.Children.Single().Title=="Hello","a note is sent to another board");
  Boards.Choose(e); Ok(Store.Load(out _).Root.Children.Count==1,"and is there when it is opened"); Boards.Choose(Boards.All[0]); Ok(Store.Load(out _).Root.Children.Count==n,"the main board is as it was"); Boards.Remove(e); Ok(Boards.All.Count==1&&Directory.GetDirectories(Path.Combine(Store.Folder,"boards")).Single().Contains("removed-"),"a removed board keeps its files");
  return bad; } }
