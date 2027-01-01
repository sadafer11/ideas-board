using Avalonia; using IdeasBoard; using Avalonia.Controls;
public static class T20 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  // saved while typing
  { var root=new Note{Title="Main board"}; var n=new Note{Title="Old",Body="old words"}; var l=new Note{Kind=ElementKind.Checklist,Title="L",Items=[new(){Text="milk",Done=true},new(){Text="bread"}]}; var k=new Note{Kind=ElementKind.Link,Title="P",Url="https://a.example/",Media="p.jpg",MediaW=5}; root.Add(n); root.Add(l); root.Add(k); root.Link(); var f=new BoardFile{Root=root};
    Note Read(Note w)=>Store.Load(out _).Root.Find(w.Id)!;
    Typing.With(n,Typing.Of(n," New ","new words\n",""),()=>Store.Save(f)); Ok(Read(n) is{Title:"New",Body:"new words"}&&n is{Title:"Old",Body:"old words"},"what is being written is in the saved file, and not yet on the board");
    Typing.With(l,Typing.Of(l,"L","eggs\n\nmilk",""),()=>Store.Save(f)); var r=Read(l); Ok(r.Items!.Count==2&&r.Items[1] is{Text:"milk",Done:true}&&!r.Items[0].Done&&l.Items!.Count==2&&l.Items[1].Text=="bread","also lists, with their checks");
    Typing.With(k,Typing.Of(k,"P","","b.example"),()=>Store.Save(f)); r=Read(k); Ok(r.Url!.Contains("b.example")&&r.Media==null&&k.Url=="https://a.example/"&&k.Media=="p.jpg","a new address does not keep the old picture"); Ok(Typing.Of(k,"P","","not an address at all").Url==k.Url,"half an address leaves the old one");
    try{ Typing.With(n,Typing.Of(n,"X","",""),()=>throw new IOException()); }catch(IOException){} Ok(n.Title=="Old","and nothing changes when saving fails");
    var m=new Mark{Text="a"}; string? seen=""; Typing.With(m,"b ",()=>seen=m.Text); Ok(seen=="b"&&m.Text=="a","words on a drawing too"); }
  // files that were moved
  { var t=Path.Combine(Path.GetTempPath(),"lost"+Environment.ProcessId); string P(params string[] p)=>Path.Combine([t,..p]); void W(int size,params string[] p){Directory.CreateDirectory(Path.GetDirectoryName(P(p))!);File.WriteAllBytes(P(p),new byte[size]);}
    W(5000,"c","Trips","x.mp4"); W(9000,"d","x.mp4"); W(2_000_000,"d","newname.mov"); W(10,"c","Trips","y.txt"); W(10,"c","Trips","sub","z.txt"); W(10,"d","Trips","else.txt"); W(7,".hidden","x.mp4");
    var go=TimeSpan.FromSeconds(5); var found=Lost.Search(P("a","Trips","x.mp4"),"MP4 · 5 KB",null,[t],go,default); Ok(found.Count==2&&found[0].Path==P("c","Trips","x.mp4")&&found[0].Exact&&!found[1].Exact,"the file with the same name and size comes first: "+found.Count);
    found=Lost.Search(P("a","old.mov"),"MOV · 2.0 MB",null,[t],go,default); Ok(found.Count==1&&found[0].Renamed&&found[0].Path==P("d","newname.mov"),"one with a new name is offered"); Ok(Lost.Search(P("a","no.pdf"),"PDF · 1 KB",null,[t],go,default).Count==0,"nothing when it is gone");
    found=Lost.Search(P("a","Trips"),null,["x.mp4","y.txt"],[t],go,default); Ok(found.Count==2&&found[0].Path==P("c","Trips")&&found[0].Exact&&!found[1].Exact,"a folder is known by what is in it"); Ok(Lost.Places(P("gone","deep","f.txt"))[0]==t,"it starts where the old place was");
    Ok(Lost.Move("/a/b/Trips/x.mp4","/c/Trips/x.mp4")==("/a/b","/c")&&Lost.Move("/a/Old/x","/c/New/x")==("/a/Old","/c/New")&&Lost.Move("/a/T/x","/a/T/y")==("/a/T","/a/T"),"what moved is worked out"); Ok(Lost.After("/a/b/T/s/z","/a/b","/c")=="/c/T/s/z"&&Lost.After("/a/bc/z","/a/b","/c")==null&&Lost.After("/a/b","/a/b","/c")=="/c","and what moved with it");
    // on the board
    var root=new Note{Title="Main board"}; var one=new Note{Kind=ElementKind.File,Title="x.mp4",FileName="x.mp4",FilePath=P("a","Trips","x.mp4"),Body="MP4 · 5 KB"}; var mine=new Note{Kind=ElementKind.File,Title="My film",FileName="y.txt",FilePath=P("a","Trips","y.txt"),Body="TXT · 1 KB"}; root.Add(one); root.Add(mine); var dir=Sets.FolderNote(P("a","Trips")); root.Add(dir);
    var sub=Sets.FolderNote(P("a","Trips","sub")); sub.Thing=new ThingInfo{Of=Sets.Folder,Id=P("a","Trips","sub"),Fact="Folder"}; dir.Children.Add(sub); dir.Shelf!.Had.Add(sub.Thing.Id); var z=Sets.Card(new Piece{Title="z.txt",Info=new(){Of=Sets.Folder,Id=P("a","Trips","sub","z.txt"),Fact="TXT · 1 KB"}}); sub.Children.Add(z); sub.Shelf!.Had.Add(z.Thing!.Id); root.Link();
    var v=new BoardView(new BoardFile{Root=root}); v.Measure(new Size(1280,800)); v.Arrange(new Rect(0,0,1280,800)); Ok(v.Places().Count==3&&BoardView.PlaceOf(z)!.Value.Path==P("a","Trips"),"cards in a linked folder follow the folder");
    v.Reconnect([(one.Id,P("c","Trips","x.mp4")),(mine.Id,P("d","newname.mov")),(dir.Id,P("c","Trips"))]); Ok(one.FilePath==P("c","Trips","x.mp4")&&one.Title=="x.mp4"&&mine.Title=="My film"&&mine.FileName=="newname.mov"&&mine.Body=="MOV · 2.0 MB","cards open the file in its new place, and keep a name of their own");
    Ok(Sets.FolderOf(dir)==P("c","Trips")&&Sets.FolderOf(sub)==P("c","Trips","sub")&&z.FilePath==P("c","Trips","sub","z.txt")&&z.Thing!.Id==z.FilePath&&dir.Shelf!.Had[0]==P("c","Trips","sub")&&sub.Shelf!.Had[0]==z.FilePath,"a linked folder takes along what is in it");
    v.Undo(); Ok(v.Root.Find(one.Id)!.FilePath==P("a","Trips","x.mp4")&&Sets.FolderOf(v.Root.Find(sub.Id)!)==P("a","Trips","sub"),"and it is one step to undo"); Directory.Delete(t,true); }
  // pulling windows
  { Size S(double dx,double dy,int x,int y,double shape=16/9.0)=>FloatWindow.Pulled(new(640,360),dx,dy,x,y,shape,0,0,new(240,0),new(1200,700)); bool Is(Size a,double w,double h)=>Math.Abs(a.Width-w)<1&&Math.Abs(a.Height-h)<1;
    Ok(Is(S(160,0,1,0),800,450)&&Is(S(-160,0,-1,0),800,450)&&Is(S(0,90,0,1),800,450)&&Is(S(0,-90,0,-1),800,450),"any side can be pulled, and a film keeps its shape"); Ok(Is(S(160,90,1,1),800,450)&&Is(S(-160,-90,-1,-1),800,450),"and any corner"); Ok(S(9000,0,1,0) is var big&&big.Width<=1201&&big.Height<=701&&Math.Abs(S(-9000,0,1,0).Width-240)<1,"never too big or too small"); Ok(Is(S(100,50,1,1,0),740,410)&&Is(S(100,50,1,0,0),740,360),"pages go to any shape");
    var z=new Size(400,300); Ok(Ring.Side(new(2,150),z)==(-1,0)&&Ring.Side(new(398,298),z)==(1,1)&&Ring.Side(new(200,1),z)==(0,-1),"each part of the edge pulls its own side"); }
  // films: their shape is known before they are there, and where a page may be held to move it
  { var f=Path.Combine(Path.GetTempPath(),"shape.mp4"); Playable Of(double w,double h)=>Playable.From(new Note{Kind=ElementKind.File,Title="f",FilePath=f,FileName="shape.mp4",Media="t.jpg",MediaW=w,MediaH=h})!;
    var wide=Of(1920,1080); var tall=Of(1080,1920); Ok(Math.Abs(wide.W-640)<1&&Math.Abs(wide.H-360)<1&&Math.Abs(tall.W-315)<1&&Math.Abs(tall.H-560)<1,"a film opens in its own shape"); Ok(Of(0,0) is{W:640,H:400},"and in the usual one when that is not known");
    var js=Playable.Free(12.4,30.6); Ok(js.Contains("elementFromPoint(12,31)")&&js.Contains("button"),"a page is asked what is under the pointer");
    var pill=new WindowPill(new Border{Width=120,Height=20},true); Ok(pill.HighAt(new(640,360))==WindowPill.Row+WindowPill.Gap&&pill.Wide>=120&&pill.Wide<200,"the small bar above a film is only as wide as its buttons"); }
  return bad; }
}
