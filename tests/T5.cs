using IdeasBoard; using System.Text.Json;
static class T5 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  Films.Load(); Films.Forget(); var l=Films.Library.Films;
  l.Add(new Film{Title="Heat",Year=1995,LetterboxdUrl="https://boxd.it/a",Watched=true,MyRating=4.5,LastWatched=new(2026,3,1)}); l.Add(new Film{Title="Heat",Year=1995,LetterboxdUrl="https://boxd.it/b"}); l.Add(new Film{Title="Amélie",Year=2001,TmdbId=194,OnWatchlist=true});
  var k=Films.Keyed(); Ok(k.Select(x=>x.Key).Distinct().Count()==3&&k[0].Film==l[0],"two films with one name and year keep their own place");
  l[0].TmdbId=949; Ok(Films.Keyed()[0].Key==k[0].Key,"learning more about a film does not change its place");
  var c=Films.Card(l[1]); Ok(Films.Of(c)==l[1],"a card finds its own film by address"); var m=Films.Card(l[2]); Ok(m.Url=="https://letterboxd.com/tmdb/194/"&&Films.Of(m)==l[2],"and by number");
  Ok(Films.Of(new Note{Title="Nothing"})==null,"a plain note is no film");
  var f=Films.Card(new FoundFilm(949,"Heat",null,1995,7.9,900,null,null)); Ok(f.Film is {Watched:true,MyRating:4.5,Rating:7.9},"a found film shows that you have seen it");
  var root=new Note{Title="Main board"}; var shelf=new Note{Title="Watched",Shelf=new(){Of="watched",Had=["heat|1995"]}}; root.Link(); root.Add(shelf); shelf.Add(Films.Card(l[0])); shelf.Children[0].Created=shelf.Children[0].Modified=DateTimeOffset.Now;
  Store.Save(new BoardFile{Root=root}); var g=Store.Load(out _).Root; var s=g.Children[0]; Ok(s.Shelf!.Had.Single()=="heat|1995"&&s.Children[0].Film is {Watched:true,TmdbId:949} i&&i.WatchedOn==new DateOnly(2026,3,1),"film cards and shelves are saved and read back");
  Films.Touch(); Films.Save(); Films.Load(); Ok(Films.Library.Films.Count==3&&Films.Library.Films[0].MyRating==4.5,"the film list is saved and read back");
  var today=DateTime.Today; Activity.Load(); Ok(Activity.Between(today,today,g).All(d=>d.Id!=s.Children[0].Id),"a shelf's films do not fill up the day's activity");
  Ok(Secrets.Write("test","some-key-123")&&Secrets.Read("test")=="some-key-123","a key is kept"); Ok(!File.ReadAllText(Path.Combine(Store.Folder,"board.json")).Contains("some-key")&&Secrets.Write("test",null)&&Secrets.Read("test")==null,"and removed, and never in the board");
  File.WriteAllText(Path.Combine(Store.Folder,"films.json"),"{no"); Films.Load(); Ok(Films.Library.Films.Count==0&&Directory.GetFiles(Store.Folder,"films.json.*.unreadable").Length==1,"an unreadable film list is set aside");
  return bad; } }
