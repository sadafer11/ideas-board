using IdeasBoard; using System.Text.Json; using Avalonia; using Avalonia.Controls;
static class T23 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  bool near(double a,double b)=>Math.Abs(a-b)<0.01; var was=Settings.Now; Settings.Now=new Settings{RoundPictures=true};
  // pictures in a shape
  var root=new Note{Title="Main board"}; root.Link(); Note P(double w,double h,Note to){ var n=new Note{Kind=ElementKind.Image,Media="a.png",MediaW=w,MediaH=h,W=200,H=100}; to.Add(n); return n; }
  var wide=P(900,600,root); var tall=P(500,1000,root); var room=new Note{Title="Trip",W=300}; root.Add(room); room.Add(new Note{Title="x"}); var deep=P(900,600,room);
  Ok(wide.Cut==Shape.Circle&&near(wide.W,wide.H)&&deep.Cut==null&&near(deep.H,deep.W*600/900),"pictures start round on the main board and whole in a project");
  var v=new BoardView(new BoardFile{Root=root}); double area=wide.W*wide.H; var mid=wide.Box.Center;
  foreach(var f in Enum.GetValues<Shape>()){ v.SetShape([wide,tall,deep],f); bool fits=new[]{wide,tall,deep}.All(n=>n.Cut==f&&near(n.H,n.W*n.Tall)); Ok(fits&&near(wide.W*wide.H/area,1)&&near(wide.Box.Center.X,mid.X)&&near(wide.Box.Center.Y,mid.Y),"a picture as a "+f); }
  Ok(tall.Cut==Shape.Hexagon&&tall.Outline==Shape.Hexagon,"the outline follows"); v.SetShape([tall],Shape.Rectangle); Ok(tall.H>tall.W&&tall.Outline==null,"a high picture makes a high rectangle");
  v.SetShape([wide,deep],null); Ok(wide.Cut==null&&wide.Whole&&near(wide.H/wide.W,600/900.0)&&deep.Cut==null,"the whole picture again"); v.SetShape([wide],Shape.Circle); Ok(wide.Shape==null&&!wide.Whole&&wide.Cut==Shape.Circle,"the usual shape is not written down");
  v.SetShape([wide],Shape.Pill); v.Undo(); var back=v.Root.Find(wide.Id)!; Ok(back.Cut==Shape.Circle&&v.CanRedo,"undo"); v.Redo(); Ok(v.Root.Find(wide.Id)!.Cut==Shape.Pill,"redo");
  v.SetShape([v.Root.Find(wide.Id)!],null); var said=JsonSerializer.Serialize(v.Root.Find(wide.Id)!); var read=JsonSerializer.Deserialize<Note>(said)!; Ok(read.Whole&&read.Shape==null&&!said.Contains("Cut")&&!said.Contains("Outline"),"it is kept in the file");
  Ok(BoardView.Shaped(v.Root.Find(wide.Id)!)&&BoardView.Shaped(v.Root.Find(room.Id)!)&&!BoardView.Shaped(v.Root.Find(room.Id)!.Children[0]),"what can have a shape");
  // the size of the app's own things
  Settings.Now.Size=9; Ok(JsonSerializer.Deserialize<Settings>("{}")!.Size==1,"the usual size");
  Settings.Now=new Settings(); var b=new BoardView(new BoardFile{Root=new Note{Title="Main board",Children={new Note{Title="a",W=260,H=100},new Note{Title="b",X=900,Y=500,W=260,H=100}}}}); b.Root.Link(); b.File.View=new SavedView{BoardId=b.Root.Id,Scale=1.7,CenterX=300,CenterY=200};
  void Lay(double w,double h){ b.Measure(new Size(w,h)); b.Arrange(new Rect(0,0,w,h)); } Lay(1200,800); double Seen(){ b.RememberView(); return b.File.View!.Scale; } double s0=Seen(); string pc=b.ZoomPercent; var v0=b.File.View!; b.SetUnit(1.5); Lay(800,533.33); var v1=(Seen(),b.File.View!).Item2; Ok(near(v1.Scale/s0,1)&&Math.Abs(v1.CenterX-v0.CenterX)<1&&Math.Abs(v1.CenterY-v0.CenterY)<1&&pc=="170%"&&b.ZoomPercent==pc,"notes keep their size and place when the app's own things grow"); b.SetUnit(1); Lay(1200,800); Ok(near(Seen()/s0,1),"and back");
  Settings.Now=was; return bad; } }
