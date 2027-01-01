using IdeasBoard; using Avalonia; using Activity=IdeasBoard.Activity; using Stopwatch=System.Diagnostics.Stopwatch; using System.Text.Json;
static class T3 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  // search
  Ok(Search.Fold("Crédito ÑANDÚ Straße Łódź")=="credito nandu strase lodz","accents and capitals are ignored");
  var root=new Note(); root.Link(); var p=new Note{Title="Vidéos"}; p.VK=p.K; root.Add(p);
  Note Put(Note n){p.Add(n);n.Link();return n;}
  var a=Put(new Note{Title="Intro",Body="uses the crédito line"}); var b=Put(new Note{Kind=ElementKind.Checklist,Items=[new(){Text="Buy café",Done=true},new(){Text="x"}]}); var c=Put(new Note{Kind=ElementKind.Image,FileName="Otoño valle.jpg",MediaW=400,MediaH=200}); var d=Put(new Note{Title="Credito",Url="https://www.example.com/film",Kind=ElementKind.Link});
  var s=new Search(root); List<Note> F(string q)=>s.Find(q).Select(h=>h.Note).ToList();
  Ok(F("credito").SequenceEqual([d,a]),"credito finds crédito, title first"); Ok(F("cafe").Single()==b,"finds checklist items"); Ok(F("OTONO").Single()==c,"finds picture names"); Ok(F("example.com").Single()==d,"finds links");
  Ok(F("line intro").Single()==a&&F("line nothing").Count==0,"all words have to be there"); Ok(Search.PathOf(a.Parent)=="Main board › Vidéos","path"); Ok(s.Find("cafe")[0].Snippet=="Buy café","snippet is the line it is in");
  Ok(p.Progress==(1,2),"progress of a project counts what is inside");
  // 10,000 notes
  var big=new Note(); big.Link(); var r=new Random(5); string[] w="garden desk lamp film script budget train sea guitar salad window light idea plan week photo crédito canción edición sonido".Split(' ');
  string Say(int n)=>string.Join(" ",Enumerable.Range(0,n).Select(_=>w[r.Next(w.Length)]));
  for(int i=0;i<100;i++){var k=new Note{Title=Say(2)+i};k.Parent=big;big.Children.Add(k);for(int j=0;j<99;j++){var q=new Note{Title=Say(3),Body=Say(25)};q.Parent=k;k.Children.Add(q);}}
  var t=Stopwatch.StartNew(); var bs=new Search(big); double build=t.Elapsed.TotalMilliseconds; double worst=0; foreach(var q in new[]{"c","ca","can","canc","cancion","guitar sal","zzz","e"}){t.Restart();bs.Find(q);worst=Math.Max(worst,t.Elapsed.TotalMilliseconds);}
  Console.WriteLine($"     10,000 notes: index {build:F0} ms, slowest of 8 searches {worst:F1} ms"); Ok(build<400&&worst<60,"search on 10,000 notes follows typing");
  // activity
  var day=DateTime.Today.AddDays(-3); DateTimeOffset At(int h,int m)=>new(day.AddHours(h).AddMinutes(m)); foreach(var n in new[]{a,b,c,d,p}){n.Created=n.Modified=new(day.AddDays(-10));}
  Activity.Load(); foreach(var m in new[]{5,9,14,20})Activity.Add("edited",a,null,At(10,m)); Activity.Add("checked",b,"Buy café",At(11,0)); Activity.Add("edited",a,null,At(15,0)); Activity.Add("created",c,null,At(16,0)); Activity.Add("edited",c,null,At(16,2)); Activity.Add("deleted",d,null,At(17,0));
  Activity.Save(); Activity.Load(); File.AppendAllText(Path.Combine(Store.Folder,"activity.jsonl"),"broken line\n"); Activity.Load();
  var l=Activity.Between(day,day,root); Ok(l.Count==5&&l[0].What=="deleted"&&l[4].At==At(10,5)&&l[4].Until==At(10,20),"typing from 10:05 to 10:20 is one entry, five in all");
  Ok(Activity.Between(day.AddDays(1),day.AddDays(1),root).Count==0,"nothing on the next day"); Ok(Activity.Between(day.AddDays(-10),day.AddDays(-10),root).Count==1,"notes from before the record count with their own date");
  // elements
  var f=new BoardFile{Root=root}; Store.Save(f); var g=Store.Load(out _).Root.Find(b.Id)!; Ok(g.Kind==ElementKind.Checklist&&g.Items!.Count==2&&g.Items[0].Done,"elements are saved and read back");
  Settings.Now=new(); root.Add(c); Ok(true,"-"); p.Children.Remove(c); Ok(c.IsRoundPicture&&c.W==c.H,"picture on the main board is round"); root.Children.Remove(c); p.Add(c); Ok(!c.IsRoundPicture&&Math.Abs(c.W/c.H-2)<1e-9,"and has its own shape inside a project");
  // links
  Ok(Web.Address("example.com/a")=="https://example.com/a"&&Web.Address("javascript:alert(1)")==null&&Web.Address("file:///c:/x")==null&&Web.Address("two words.com")==null&&Web.Address("ftp://a.b")==null,"only web addresses are links");
  var x=Web.Read("<html><head><title>Plain</title><meta property=\"og:title\" content=\"It&#39;s a film\"/><meta content='/pic.jpg' property='og:image'></head>"); Ok(x==("It's a film","/pic.jpg"),"name and picture of a page are read");
  Ok(Web.Read("<TITLE>\n A  b </TITLE>").Title=="A b","plain title is used otherwise");
  // settings
  Settings.Now=new(){Background=202,Mode=Mode.System,Bend=0.7}; Settings.Now.Save(); Settings.Load(false); Ok(Settings.Now is {Background:202,Mode:Mode.System,Bend:0.7},"settings are kept"); File.WriteAllText(Path.Combine(Store.Folder,"settings.json"),"{\"Theme\":99,\"Bend\":-4}"); Settings.Load(false); Ok(Settings.Now.WallNow==0&&Settings.Now.Bend==0,"odd settings are put right"); File.WriteAllText(Path.Combine(Store.Folder,"settings.json"),"nope"); Settings.Load(true); Ok(Settings.Now.Mode==Mode.Dark,"unreadable settings fall back");
  double Lum(Avalonia.Media.Color k){double L(byte v){double z=v/255.0;return z<=.04045?z/12.92:Math.Pow((z+.055)/1.055,2.4);}return .2126*L(k.R)+.7152*L(k.G)+.0722*L(k.B);} double Con(Avalonia.Media.Color i,Avalonia.Media.Color j){double u=Lum(i),v=Lum(j);return (Math.Max(u,v)+.05)/(Math.Min(u,v)+.05);}
  double low=99,on=99,ac=99; for(int th=0;th<Wall.Plains.Length;th++)for(int acc=0;acc<Palette.Accents.Length;acc++)foreach(var dk in new[]{false,true}){Settings.Now=new(){Style=Skin.Dots,Background=Wall.PlainWall+th,Accent=acc};Palette.Apply(dk);low=Math.Min(low,Math.Min(Con(Palette.SoftInk,Palette.Root),Con(Palette.SoftInk,Palette.Panel)));on=Math.Min(on,Con(Palette.OnAccent,Palette.Accent));ac=Math.Min(ac,Con(Palette.Accent,Palette.Panel));}
  Console.WriteLine($"     lowest contrast in all looks: quiet text {low:F1}, text on accent {on:F1}, accent on panel {ac:F1}"); Ok(low>=4.5&&on>=4.5&&ac>=3,"text can be read in every theme");
  return bad; } }
