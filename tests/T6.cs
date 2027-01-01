using Avalonia; using IdeasBoard; using System.Text.Json;
static class T6 {
 public static int Run(){ AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().SetupWithoutStarting(); int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  bool Put(Note n){ n.Parent=new Note(); n.Frame(); return true; }
  bool Fits(Note n){ var w=n.Area.Width/n.K; var h=n.Area.Height/n.K; return n.Children.All(c=>c.X>=n.IX-1&&c.Y>=n.IY-1&&c.X+c.W<=n.IX+w+1&&c.Y+c.H<=n.IY+h+1&&(!c.IsProject||Fits(c))) && n.Children.All(a=>n.Children.All(b=>a==b||!a.Box.Intersects(b.Box))); }
  foreach(var t in Templates.Starters) Ok(t.Make() is var n&&Put(n)&&n.IsProject&&Fits(n)&&n.Children.All(c=>c.Parent==n),"template "+t.Name+" fits and nothing overlaps");
  Ok(Templates.Starters[0].Make().Id!=Templates.Starters[0].Make().Id,"every use is a new project");
  var root=new Note{Title="Main board"}; root.Link(); var v=Templates.Starters[0].Make(); root.Add(v); v.Frame(); Ok(v.IsCircle&&Fits(v),"on the main board it is a circle and still fits");
  v.Title="Mine"; v.Children.First(c=>c.Kind==ElementKind.Roadmap).Items![0].Done=true;
  Templates.Load(); Ok(Templates.Keep(v)=="Mine"&&Templates.Keep(v)=="Mine 2","keeping one twice gives it a number"); Templates.Save(); Templates.Load(); var y=Templates.Yours.ToList();
  Ok(y.Count==2&&y[0].Make() is var m&&m.Id!=v.Id&&m.Progress==(0,5)&&m.Children.Any(c=>c.Hint!=null),"your own is read back with nothing checked, and its hints");
  Templates.Remove("Mine"); Templates.Save(); Templates.Load(); Ok(Templates.Yours.Single().Name=="Mine 2","and can be deleted");
  Store.Save(new BoardFile{Root=root}); Ok(Store.Load(out _).Root.Children[0].Children[0].Hint!=null,"hints are saved with the board");
  var today=DateTime.Today; Activity.Add("created",v); var did=Activity.Between(today,today,root); Ok(did.Count(d=>v.Children.Any(c=>c.Id==d.Id))==0&&did.Any(d=>d.Id==v.Id),"a template is one thing in the log, not ten");
  var one=v.Children[0]; Activity.Add("edited",one); Ok(Activity.Between(today,today,root).Any(d=>d.Id==one.Id&&d.What=="edited"),"writing in one of its notes is in the log"); Ok(Activity.PerDay(today,today,root)[today]>=2,"days are counted");
  File.WriteAllText(Path.Combine(Store.Folder,"templates.json"),"{no"); Templates.Load(); Ok(!Templates.Yours.Any()&&Directory.GetFiles(Store.Folder,"templates.json.*.unreadable").Length==1,"unreadable templates are set aside");
  return bad; } }
