using IdeasBoard; using Avalonia; using System.IO.Compression;
// The drawer: one place for all boards, for things that get their real place later.
static class T23 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  string file=Path.Combine(Store.Folder,"drawer.json"); void Empty(){ Drawer.Remove(Drawer.All.Select(i=>i.Note.Id).ToList()); Drawer.Save(); Drawer.Saved(); } Empty();
  var root=new Note{Title="Main"}; var a=new Note{Title="Call the landlord",Body="About the heating",X=0,Y=0}; var p=new Note{Title="Trip",X=400,Y=0,W=300,H=300}; root.Add(a); root.Add(p); p.Add(new Note{Title="Tickets"}); root.Link();
  var v=new BoardView(new BoardFile{Root=root}); v.Measure(new Size(1280,800)); v.Arrange(new Rect(0,0,1280,800));
  bool On(string id)=>v.Root.Find(id)!=null; bool In(string id)=>Drawer.Find(id)!=null;
  v.PutInDrawer([a,p]); Ok(!On(a.Id)&&!On(p.Id)&&Drawer.All.Count==2&&Drawer.Find(p.Id)!.Note.Children.Count==1,"things go into the drawer with everything in them");
  v.Undo(); Ok(On(a.Id)&&On(p.Id)&&Drawer.All.Count==0,"undo brings them back, and they are not in both places"); v.Redo(); Ok(!On(a.Id)&&In(a.Id)&&In(p.Id),"and redo puts them in again"); v.Undo(); v.Redo();
  Drawer.Save(); Drawer.Saved(); Drawer.Load(); Ok(Drawer.All.Count==2&&Drawer.Find(p.Id)!.Note.Children[0].Title=="Tickets","the drawer is saved and read back");
  // another board
  var other=new BoardView(new BoardFile{Root=new Note{Title="Work"}}); other.Measure(new Size(1280,800)); other.Arrange(new Rect(0,0,1280,800)); var was=Drawer.Find(p.Id)!.At;
  Ok(other.TakeOut([Drawer.Find(p.Id)!],new Point(640,400))&&other.Root.Find(p.Id) is {Children.Count:1}&&!In(p.Id),"and things come out on another board");
  Drawer.Save(); Ok(File.ReadAllText(file).Contains(p.Id),"what went out stays in the file until the board is saved"); Drawer.Saved(); Ok(!File.ReadAllText(file).Contains(p.Id),"and then leaves it");
  other.Root.Find(p.Id)!.Title="Trip to Porto"; other.Undo(); Ok(other.Root.Find(p.Id)==null&&Drawer.Find(p.Id) is {Note.Title:"Trip to Porto"} back&&back.At==was,"undo puts it back in the drawer, as it was last and with its date"); other.Redo(); Ok(other.Root.Find(p.Id)!=null&&!In(p.Id),"and redo takes it out again");
  // deleting after taking out is a step of its own
  other.Delete([other.Root.Find(p.Id)!]); other.Undo(); other.Redo(); Ok(!In(p.Id)&&other.Root.Find(p.Id)==null,"deleting it afterwards does not bring it back to the drawer"); other.Undo();
  // the same thing twice, after a backup
  Drawer.Put(BoardView.Copy(a)); var twin=new Note{Id=p.Id,Title="Trip"}; Drawer.Put(twin); other.TakeOut([Drawer.Find(p.Id)!],new Point(300,300)); Ok(other.Root.Children.Count(c=>c.Id==p.Id)==1&&other.Root.Children.Count==2,"something that is on the board already comes as a second one"); Empty();
  // the album that is open
  { var r2=new Note(); var al=new Note{Title="Pictures",Album=new AlbumInfo()}; r2.Add(al); al.Add(new Note{Title="x"}); al.Add(new Note{Title="y"}); r2.Link(); var w=new BoardView(new BoardFile{Root=r2}); w.Measure(new Size(1280,800)); w.Arrange(new Rect(0,0,1280,800)); var x=al.Children[0]; w.PutInDrawer([x]); Ok(al.Children.Count==1&&In(x.Id),"out of an album"); w.PutInDrawer([al]); Ok(r2.Children.Count==0&&In(al.Id),"and a whole album"); w.TakeOut([Drawer.Find(al.Id)!],new Point(500,300)); Ok(w.Root.Children.Single().Album!=null,"and back"); Empty(); }
  // order
  { var now=new DateTime(2027,1,2,12,0,0); DrawerItem I(string t,ElementKind k,int days)=>new(){At=new DateTimeOffset(now.AddDays(-days)),Note=new Note{Title=t,Kind=k}}; var all=new[]{I("b",ElementKind.File,0),I("c",ElementKind.Text,1),I("a",ElementKind.Image,3),I("d",ElementKind.Link,20),I("e",ElementKind.Text,0)};
    string S(int by)=>string.Join("|",Drawer.Sorted(all,by,now).Select(g=>g.Name+":"+string.Concat(g.Items.Select(i=>i.Note.Title)))); 
    Ok(S(0)=="Today:be|Yesterday:c|Last seven days:a|Earlier:d"||S(0)=="Today:eb|Yesterday:c|Last seven days:a|Earlier:d","by the day it was put in: "+S(0)); Ok(S(1) is "Notes:ec|Pictures:a|Links:d|Files:b","by type: "+S(1)); Ok(S(2)==":abcde","by name: "+S(2)); }
  // quick notes of earlier versions
  { var r=new Note(); var q=new Note{Title="Quick notes",W=300}; r.Add(q); q.Add(new Note{Title="one",Created=new(2026,12,1,0,0,0,TimeSpan.Zero)}); q.Add(new Note{Title="two"}); r.Link(); var f=new BoardFile{Root=r,Inbox=q.Id}; Ok(Drawer.TakeInbox(f)==2&&r.Children.Count==0&&f.Inbox==null&&Drawer.All.Any(i=>i.Note.Title=="one"&&i.At.Year==2026),"quick notes move into the drawer, with their dates"); Empty();
    var k=new Note{Title="My errands"}; r.Add(k); k.Add(new Note{Title="three"}); f.Inbox=k.Id; Ok(Drawer.TakeInbox(f)==0&&k.Children.Count==1,"a project with another name by now stays as it is"); }
  // room beside it
  { double free=v.Free; v.Left=276; Ok(v.Free==free,"the drawer takes its room at the left"); v.Left=0; }
  // backups
  { Drawer.Put(new Note{Title="Kept"}); Drawer.Save(); Drawer.Saved(); var zip=Path.Combine(Path.GetTempPath(),"drawer-"+Guid.NewGuid()+".zip"); using(var z=ZipFile.Open(zip,ZipArchiveMode.Create)) z.CreateEntryFromFile(file,"drawer.json"); var got=Backups.DrawerOf(zip); Ok(got.Single().Note.Title=="Kept","a backup has the drawer"); File.Delete(zip);
    var r=new Note(); BoardView.AddProject(r,"Drawer",got.Select(i=>i.Note).ToList()); Ok(r.Children.Single() is {Title:"Drawer",Children.Count:1},"and shows it as a project"); Empty(); }
  File.WriteAllText(file,"{ broken"); Drawer.Load(); Ok(Drawer.All.Count==0&&Directory.GetFiles(Store.Folder,"drawer.json.*.unreadable").Length==1,"a damaged drawer is kept beside it"); File.Delete(file); Drawer.Load();
  return bad; }
}
