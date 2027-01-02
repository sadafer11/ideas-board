using IdeasBoard; using System.Text.Json; using Avalonia;
// Only some of them: Tests.dll T14 T28. T32 runs only that way: it needs Windows.
if(args.Length>0){ if(!args.Contains("T6")) AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().SetupWithoutStarting(); Boards.Load(); Store.Load(out _); return args.Sum(a=>(int)typeof(T31).Assembly.GetType(a)!.GetMethod("Run")!.Invoke(null,null)!); }
int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
var root=new Note(); root.Link(); var n=root; var rnd=new Random(1);
for(int i=0;i<40;i++){var c=new Note{X=rnd.Next(-300,300),Y=rnd.Next(-300,300)};c.VK=c.K;n.Add(c);n.Link();n=c;}
var cam=new Camera(n,1.1,300,200);
// one up and one down at the bottom of 40 levels
var back=cam.ToParent().ToChild(n);
Ok(Math.Abs(back.TX-300)<1e-9&&Math.Abs(back.TY-200)<1e-9,"40 levels deep: position exact after zooming out and in one level");
var up5=cam; for(int i=0;i<5;i++)up5=up5.ToParent(); var d=up5.RelativeTo(n);
Ok(Math.Abs(d.TX-300)<1e-3,"position within 0.001 px after 5 levels out and back: "+Math.Abs(d.TX-300));
var a=cam; var b=cam.ZoomAt(100,50,6) with{TX=-900}; var e0=Camera.Between(a,b,0);var e1=Camera.Between(a,b,1);
Ok(Math.Abs(e0.TX-a.TX)<1e-9&&Math.Abs(e1.TX-b.TX)<1e-6&&Math.Abs(e1.S-b.S)<1e-9,"a flight starts and ends exactly on its views");
// growing keeps everything inside and leaves the outside alone
bool all=true; for(int t=0;t<2000;t++){var p=new Note{W=rnd.Next(140,800),H=rnd.Next(110,800),Body=t%2==0?"x":""};root.Children.Clear();root.Add(p);
 for(int j=0;j<6;j++)p.Add(new Note{X=rnd.Next(-5000,5000),Y=rnd.Next(-5000,5000)});
 var q=p.ContentBounds()!.Value;double iw=p.Area.Width/p.K,ih=p.Area.Height/p.K;double w=p.W,h=p.H;
 all&=q.x0>=p.IX-1e-6&&q.y0>=p.IY-1e-6&&q.x1<=p.IX+iw+1e-6&&q.y1<=p.IY+ih+1e-6&&p.W==w&&p.H==h;}
Ok(all,"2000 random boards: content always fits");
// storage
Boards.Load(); var dir=Store.Folder; var f=Store.Load(out var pr); Ok(pr==null&&f.Root.Children.Count==4,"first start gives the sample board");
f.Root.Children[0].Title="ñ é 日本"; Store.Save(f); f.Root.Children[0].Title="second"; Store.Save(f);
Ok(Store.Load(out _).Root.Children[0].Title=="second","saved and read back");
File.WriteAllText(Path.Combine(dir,"board.json"),"{ broken"); var g=Store.Load(out pr);
Ok(pr!=null&&g.Root.Children[0].Title=="ñ é 日本"&&Directory.GetFiles(dir,"*.unreadable").Length==1,"damaged file: previous copy opened, damaged one kept");
// 40 nested boards must survive a save (JSON depth limit)
var deep=new BoardFile(); var z=deep.Root; for(int i=0;i<40;i++){var c=new Note{Title="d"+i};z.Children.Add(c);z=c;}
try{Store.Save(deep);var r=Store.Load(out pr);Ok(pr==null&&r.Root.Find(z.Id)!=null,"40 nested boards survive saving");}catch(Exception x){Ok(false,"40 nested boards survive saving: "+x.Message[..80]);}
return bad+T2.Run()+T3.Run()+T4.Run()+T5.Run()+T6.Run()+T7.Run()+T8.Run()+T9.Run()+T11.Run()+T12.Run()+T13.Run()+T14.Run()+T15.Run()+T16.Run() + T17.Run() + T18.Run() + T19.Run() + T20.Run() + T21.Run() + T22.Run() + T23.Run() + T24.Run() + T25.Run()+T26.Run()+T27.Run()+T28.Run()+T29.Run()+T30.Run()+T31.Run()+T33.Run()+T34.Run()+T35.Run();
