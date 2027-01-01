using IdeasBoard; using Avalonia;
static class T9 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  // quick capture
  var root=new Note{Title="Main board"}; root.Link(); var a=new Note{Title="A",W=300}; root.Add(a); a.Add(new Note{Title="x"}); var b=new Note{Title="Plain",X=600}; root.Add(b); var f=new BoardFile{Root=root}; var v=new BoardView(f);
  var box=a.Box; var q=v.Capture([new Note{Title="one"}],null); v.EndSlide(); Ok(q.Title=="Quick notes"&&q.Children.Count==1&&f.Inbox==q.Id&&a.Box==box&&!q.Box.Intersects(a.Box)&&q.IsProject,"a first capture makes the quick notes, and moves nothing");
  Ok(v.Capture([new Note{Title="two"},new Note{Title="three"}],null)==q&&q.Children.Count==3,"the next ones go there too"); Ok(v.Capture([new Note{Title="p"}],a.Id)==a&&a.Children.Count==2,"into a project");
  Ok(v.Capture([new Note{Title="m"}],"")==root&&root.Children.Any(n=>n.Title=="m"),"on the main board"); Ok(v.Capture([new Note{Title="g"}],"gone")==q,"a project that is gone: quick notes");
  Ok(v.Capture([new Note{Title="in"}],b.Id)==b&&b.IsProject&&b.Children.Count==1,"a plain note becomes a project"); v.EndSlide(); v.Undo(); Ok(v.Root.Find(b.Id)!.Children.Count==0,"undone in one step");
  Store.Save(f); Ok(Store.Load(out _).Inbox==q.Id,"the place is remembered");
  // books
  File.Copy("/tmp/fake/goodreads_library_export.csv",Path.Combine(Store.Folder,"g.csv"),true); Books.Load(); Ok(Task.Run(()=>Books.Import(Path.Combine(Store.Folder,"g.csv"))).Result==null&&Books.Library.Books.Count==7,"an export is read");
  root=new Note{Title="Main board"}; root.Link(); v=new BoardView(new BoardFile{Root=root}); int n=v.FillBooks(); var g=v.ShelfOf(Books.Group)!; var r=v.ShelfOf(Books.Read)!; var w=v.ShelfOf(Books.Want)!;
  Ok(n==7&&g.Children.Count==4&&r.Children.Count==3&&w.Children.Count==2&&g.Children.All(c=>c.Album!=null&&c.IsAuto),"books stand in their albums: "+n);
  Ok(string.Join(",",BoardView.AlbumGroups(r).Select(x=>x.Name))=="2026,2025,No date","read books by year"); Ok(v.FillBooks()==0&&r.Children.Count==3,"a second time adds nothing");
  var inv=Books.Library.Books.First(x=>x.GoodreadsId=="4"); inv.Shelf=BookShelf.Read; inv.MyRating=5; Ok(v.FillBooks()==1&&r.Children.Count==4&&w.Children.Count==1&&r.Children.First(c=>c.Book!.GoodreadsId=="4").Book!.MyRating==5,"a book you finished moves over");
  var gone=r.Children[0]; v.Delete([gone]); Ok(v.FillBooks()==0,"a card you deleted stays away"); Books.Save(); Books.Load(); Ok(Books.Library.Books.Count==7,"books are kept"); Ok(!g.Box.Contains(new Point(1e6,0))&&BoardView.Copy(r.Children[0]).Book!=null,"copies stay books");
  // calendar
  var ics=File.ReadAllText("/tmp/fake/cal.ics"); var ev=CalendarFeed.Read(ics,new DateOnly(2026,12,30),14,TimeZoneInfo.Utc); Ok(ev.Count(e=>e.Title=="Spanish class")==4&&ev.Any(e=>e.AllDay&&Calendars.IsOn(e,new DateOnly(2027,1,1))&&!Calendars.IsOn(e,new DateOnly(2027,1,2))),"repeating and all-day events: "+ev.Count);
  // GitHub card
  var link=new Note{Kind=ElementKind.Link,Url="https://github.com/tester/board"}; root.Add(link); v.SetText(link,"","",null,link.Url,false); link.Title="t"; v.Restyle(); double h=link.H; link.Title=""; Ok(v.RepoCards().Single()==link,"a GitHub link is known"); v.SetRepo(link.Id,link.Url!,new RepoInfo{Name="tester/board",About="x",Goals={new RepoGoal{Title="One",Open=1,Closed=3}}}); Ok(link.Title=="tester/board"&&link.H>h,"its card grows with the milestones");
  Store.Save(new BoardFile{Root=root}); Ok(Store.Load(out _).Root.Find(link.Id)!.Repo!.Goals[0].Closed==3,"and is kept"); v.SetText(link,"other","",null,"https://example.com/",false); Ok(link.Repo==null,"another address: no longer a project");
  // the downloaded export moves into the app's folder, one at a time
  var dl=Path.Combine(Store.Folder,"dl"); Directory.CreateDirectory(dl); string one=Path.Combine(dl,"letterboxd-a.zip"),two=Path.Combine(dl,"letterboxd-b.zip"),other=Path.Combine(dl,"letterboxd-old.zip"); File.WriteAllText(one,"1"); File.WriteAllText(two,"2"); File.WriteAllText(other,"o");
  Ok(Films.KeepExport(one)&&Films.KeepExport(two)&&!File.Exists(one)&&!File.Exists(two)&&File.Exists(other)&&File.ReadAllText(Films.Export)=="2"&&Directory.GetFiles(Path.GetDirectoryName(Films.Export)!).Length==1,"only the latest export is kept, other files stay"); Ok(!Films.KeepExport(Path.Combine(dl,"none.zip"))&&File.ReadAllText(Films.Export)=="2","a missing file changes nothing"); Films.Forget(); Ok(!File.Exists(Films.Export),"disconnecting removes it");
  Ok(new BoardView(new BoardFile{Root=root}).Rolled==null&&!new BoardView(new BoardFile{Root=root}).Nudge(1),"no album open: nothing to scroll");
  // Reddit and Pinterest addresses
  Ok(Covers.Reddit("https://www.reddit.com/r/woodworking/comments/1abc/i_built_a_desk/?utm=1") is ("I built a desk","r/woodworking")&&Covers.Reddit("https://old.reddit.com/r/DIY/") is (null,"r/DIY")&&Covers.Reddit("https://example.com/r/DIY/")==null,"a Reddit address tells its place and title");
  Ok(Covers.Short("https://pin.it/3xYz")&&Covers.Short("https://redd.it/1abc")&&Covers.Short("https://www.reddit.com/r/DIY/s/AbCd")&&!Covers.Short("https://www.reddit.com/r/DIY/comments/1abc/x/")&&!Covers.Short("https://es.pinterest.com/pin/123/"),"short addresses are followed"); Ok(Covers.Knows("https://es.pinterest.com/pin/12/")&&Covers.Knows("https://www.pinterest.es/pin/12/")&&!Covers.Knows("https://notpinterest.es/pin/12/"),"Pinterest in other countries");
  // albums from Steam, YouTube and Spotify
  {
    Piece P(string of,string id,double? h=null,DateOnly? on=null)=>new(){Title="T"+id,Url="https://example.com/"+id,Info=new(){Of=of,Id=id,Hours=h,On=on}};
    var st=new ThingSet{Of=Sets.Steam,Id="library",Title="Steam library",Things=[P(Sets.Steam,"1",3),P(Sets.Steam,"2",150),P(Sets.Steam,"3",0)]}; Sets.Keep(st);
    var vw=new BoardView(new BoardFile()); Ok(vw.FillSet(st,false)==0&&vw.ShelfOf(st.Shelf)==null,"no album without being asked"); Ok(vw.FillSet(st,true)==3&&vw.ShelfOf(st.Shelf) is {IsAuto:true} a0&&a0.Parent!.Title=="Games","games go to an album in Games");
    var al=vw.ShelfOf(st.Shelf)!; var gg=BoardView.AlbumGroups(al); Ok(gg.Count==3&&gg[0].Items[0].Thing!.Id=="2"&&gg[^1].Name=="Not played yet","rows by hours, most played first");
    al.Remove(al.Children.First(c=>c.Thing!.Id=="1")); var st2=new ThingSet{Of=Sets.Steam,Id="library",Title="Steam library",Things=[P(Sets.Steam,"1",3),P(Sets.Steam,"2",151),P(Sets.Steam,"4",1)]}; Sets.Keep(st2);
    Ok(vw.FillSet(st2,false)==1&&al.Children.Select(c=>c.Thing!.Id).Order().SequenceEqual(["2","4"])&&al.Children.First(c=>c.Thing!.Id=="2").Thing!.Hours==151,"a refresh adds new ones, takes off gone ones, renews hours, and a deleted card stays away");
    var y1=new ThingSet{Of=Sets.YouTube,Id="PL1",Title="L",Whole=false,Things=[P(Sets.YouTube,"b"),P(Sets.YouTube,"a")]}; Sets.Keep(y1); vw.FillSet(y1,true); var y2=new ThingSet{Of=Sets.YouTube,Id="PL1",Title="L",Whole=false,Things=[P(Sets.YouTube,"c"),P(Sets.YouTube,"b")]}; Sets.Keep(y2); vw.FillSet(Sets.ByShelf(y2.Shelf)!,false);
    Ok(BoardView.InAlbum(vw.ShelfOf(y2.Shelf)!).Select(c=>c.Thing!.Id).SequenceEqual(["c","b","a"]),"without a key older videos stay, newest first");
    Sets.Save(); Sets.Load(); Ok(Sets.All.Count==2&&Sets.ByShelf(y2.Shelf)!.Things.Count==3&&!Sets.ByShelf(y2.Shelf)!.Whole,"sets are kept");
    Ok(Sets.Long(TimeSpan.FromSeconds(3725))=="1:02:05"&&Sets.Long(TimeSpan.FromSeconds(65))=="1:05","lengths"); Ok(Films.IsSpotify("https://i.scdn.co/image/x")&&!Films.IsSpotify("https://notscdn.co/x"),"Spotify covers are known");
    vw.RemoveSets(Sets.YouTube); Ok(vw.ShelfOf(y2.Shelf)==null&&vw.ShelfOf(Sets.Mark+Sets.YouTube)==null&&vw.ShelfOf(st.Shelf)!=null,"a service can leave the board"); foreach(var x in Sets.All.ToList()) Sets.Drop(x); Sets.Save();
  }
  // Todoist lists
  {
    TodoistTask K(string id,string pr,string text,string? pa=null,bool rep=false,DateOnly? d=null)=>new(id,text,null,pr,pa,d,null,rep,4,false);
    var vt=new BoardView(new BoardFile()); List<TodoistProject> pr=[new("a","Inbox"),new("b","Work")]; List<TodoistTask> ts=[K("1","a","One"),K("2","a","Two",d:new DateOnly(2027,1,5)),K("4","a","Under one","1"),K("3","b","Three")];
    Ok(vt.FillTasks(pr,ts,false)==0&&vt.ShelfOf(BoardView.Todo)==null,"no tasks without being asked"); Ok(vt.FillTasks(pr,ts,true)==2,"a list for every project");
    var inbox=vt.ShelfOf(BoardView.TodoList+"a")!; Ok(inbox.Items!.Select(x=>x.Id).SequenceEqual(["1","4","2"])&&inbox.Items![2].Due==new DateOnly(2027,1,5),"tasks under tasks stay together, with dates");
    (string? Id,bool On) told=default; vt.StepTicked+=(_,st0,on)=>told=(st0.Id,on); vt.SetDone(new Due(inbox,inbox.Items![0],default,false),true); Ok(told==("1",true)&&inbox.Items![0].Done,"checking off is told to Todoist");
    vt.FillTasks(pr,ts.Where(t=>t.Id!="1").Append(K("5","a","Five")).ToList(),false); Ok(inbox.Items!.Select(x=>(x.Id,x.Done)).SequenceEqual([("2",false),("4",false),("5",false),("1",true)]),"new ones come in and finished ones stay below");
    vt.FillTasks(pr,ts,false); Ok(inbox.Items!.Count(x=>x.Id=="1")==1&&!inbox.Items!.First(x=>x.Id=="1").Done,"a repeating task is open again"); vt.PutBack("1",true); Ok(inbox.Items!.First(x=>x.Id=="1").Done&&told==("1",true),"putting back tells nobody");
    Ok(BoardView.Copy(inbox) is {Shelf:null} cp&&cp.Items!.All(x=>x.Id==null),"a copy is a list of its own");
    vt.Delete([vt.ShelfOf(BoardView.TodoList+"b")!]); vt.FillTasks(pr,ts,false); Ok(vt.ShelfOf(BoardView.TodoList+"b")==null,"a deleted list stays away"); vt.FillTasks(pr,ts,true); Ok(vt.ShelfOf(BoardView.TodoList+"b")!=null,"until it is asked for");
    foreach(var of in new[]{Sets.Steam,Sets.YouTube,Sets.Trakt,Sets.Notion,Sets.Spotify}) vt.FillSet(new ThingSet{Of=of,Id="x",Title="X",Things=[new Piece{Title="A",Url="https://e.com",Info=new(){Of=of,Id="1",Part=0.5}}]},true);
    var rb=vt.Root.ContentBounds()!.Value; Ok((rb.x1-rb.x0)/(rb.y1-rb.y0)<3&&vt.Root.Children.All(p0=>vt.Root.Children.All(q0=>p0==q0||!p0.Box.Intersects(q0.Box))),"new projects fill the window instead of one long row, and none overlap");
    vt.RemoveTasks(); Ok(vt.ShelfOf(BoardView.Todo)==null,"Todoist can leave the board");
    var dir=Path.Combine(Path.GetTempPath(),"ibf"+Guid.NewGuid().ToString("N")[..6]); Directory.CreateDirectory(Path.Combine(dir,"Sub")); File.WriteAllText(Path.Combine(dir,"a.pdf"),"x"); var (fs,fp)=Task.Run(()=>Sets.ReadFolder(dir)).Result;
    Ok(fp==null&&fs!.Things.Count==2&&fs.Things[0].Info.Fact=="Folder"&&!fs.Things[0].Local&&fs.Things[1].Local&&Sets.Card(fs.Things[1]) is {Kind:ElementKind.File} fc&&fc.FilePath==Path.Combine(dir,"a.pdf"),"a folder becomes file cards"); Directory.Delete(dir,true);
  }
  // backups
  {
    var today=new DateTime(2026,12,31); var names=Enumerable.Range(0,400).Select(k=>today.AddDays(-k).ToString("yyyy-MM-dd")+".zip").Concat(Enumerable.Range(0,14).Select(k=>$"2026-12-31 10-00-{k:00}.zip")).Append("notes.zip").ToList();
    var left=names.Except(Backups.TooMany(names,today)).ToList(); Ok(left.Contains("notes.zip")&&left.Count(x=>x.Length==14)is >=37 and <=41&&left.Contains("2026-12-18.zip")&&left.Count(x=>x.Length>14)==10,"two weeks of days, half a year of weeks, ten by hand, and nobody else's files");
    var sec=Path.Combine(Path.GetTempPath(),"ibb"+Guid.NewGuid().ToString("N")[..6]); Directory.CreateDirectory(sec); Settings.Now.BackupInto=sec; Directory.CreateDirectory(Store.Media); File.WriteAllText(Path.Combine(Store.Media,"pic-1.jpg"),"x"); File.WriteAllText(Path.Combine(Store.Media,"spotify-1.jpg"),"x"); Secrets.Write("steam","hidden");
    var bf=new BoardFile(); bf.Root.Children.Add(new Note{Title="Kept",Media="pic-1.jpg"}); bf.Root.Link(); Store.Save(bf); Ok(Task.Run(()=>Backups.Make(false)).Result==null&&!Backups.DueNow,"a backup is made once a day");
    var bk1=Directory.GetFiles(Path.Combine(sec,"Ideas Board backups"),"*.zip").Single(); using(var z=System.IO.Compression.ZipFile.OpenRead(bk1)) Ok(z.Entries.Any(e=>e.FullName=="board.json")&&!z.Entries.Any(e=>e.FullName.Contains("key")||e.FullName=="sets.json"),"no keys in it"); Ok(File.Exists(Path.Combine(sec,"Ideas Board backups","media","pic-1.jpg"))&&!File.Exists(Path.Combine(sec,"Ideas Board backups","media","spotify-1.jpg")),"the second copy has the pictures, not those of Spotify");
    File.Delete(Path.Combine(Store.Media,"pic-1.jpg")); var rd=Backups.Read(bk1)!; Backups.BringPictures(rd.First(x=>x.Board.Id=="").File,bk1); Ok(rd.First(x=>x.Board.Id=="").File.Root.Children.Single().Title=="Kept"&&File.Exists(Path.Combine(Store.Media,"pic-1.jpg")),"it can be read back, with its pictures");
    Settings.Now.BackupInto=Path.Combine(sec,"gone"); Ok(Task.Run(()=>Backups.Make(true)).Result?.Contains("not there")==true&&Backups.List().Count(b=>b.ByHand)==1,"without the second folder the first copy is still made"); Settings.Now.BackupInto=null; File.WriteAllText(Path.Combine(sec,"bad.zip"),"x"); Ok(Backups.Read(Path.Combine(sec,"bad.zip"))==null,"a broken backup is said so"); Directory.Delete(sec,true);
  }
  // apps on and off
  {
    Settings.Now.TurnedOff.Clear(); Secrets.Write("figma",null); Ok(AddIns.On("GitHub")&&AddIns.On("YouTube")&&!AddIns.On("Figma"),"without an account on from the start, others not");
    Secrets.Write("figma","x"); Ok(AddIns.On("Figma"),"connecting turns it on"); AddIns.Turn("Figma",false); AddIns.Turn("Figma",false); Ok(!AddIns.On("Figma")&&AddIns.Connected("Figma")&&Secrets.Read("figma")=="x"&&Settings.Now.TurnedOff.Count==1,"turned off keeps the connection");
    AddIns.Turn("Steam",false); Ok(!AddIns.Reads(Sets.Steam)&&AddIns.Reads(Sets.Folder),"turned off is not read"); Settings.Now.Save(); Settings.Load(false); Ok(Settings.Now.TurnedOff.SequenceEqual(new[]{"Figma","Steam"}),"kept in the settings"); Settings.Now.TurnedOff.Clear(); Secrets.Write("figma",null); Settings.Now.Save();
  }
  bad+=T10.Run();
  return bad; } }
