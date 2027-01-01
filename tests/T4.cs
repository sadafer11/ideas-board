using IdeasBoard; using System.Text.Json;
static class T4 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  var root=new Note(); root.Link(); Note Put(Note p,string t){var n=new Note{Title=t};p.Add(n);return n;}
  var a=Put(root,"Film"); var b=Put(a,"Script"); var c=Put(root,"Loose");
  Trash.Load(); Trash.Empty(); Trash.Add(a); a.Title="changed later"; Ok(Trash.List(root).Count==0,"what is still on the board is not listed in the trash");
  root.Remove(a); var l=Trash.List(root); Ok(l.Count==1&&l[0].Note.Title=="Film"&&l[0].Note.Children.Single().Title=="Script"&&l[0].Where=="Main board"&&l[0].BoardId==root.Id,"the trash keeps a note as it was, with what was in it and where");
  Trash.Add(c); root.Remove(c); Trash.Save(); Trash.Load(); l=Trash.List(root); Ok(l.Count==2&&l[0].Note.Title=="Loose","saved and read back, newest first");
  Trash.Add(c); Ok(Trash.List(root).Count==2,"the same note deleted twice is listed once");
  Trash.Remove(l[0]); Trash.Remove(Trash.List(root).First(i=>i.Note.Title=="Loose")is var q?q:l[0]); Ok(Trash.List(root).Single().Note.Title=="Film","taking one out leaves the rest");
  Note deep=new(){Title="0"}; var t=deep; for(int i=1;i<400;i++){var k=new Note{Title=""+i,Parent=t};t.Children.Add(k);t=k;} Trash.Add(deep); Trash.Save(); Trash.Load(); Ok(Trash.List(root).Count==2,"400 levels deep is kept");
  File.WriteAllText(Path.Combine(Store.Folder,"trash.json"),"{broken"); Trash.Load(); Ok(Trash.List(root).Count==0&&Directory.GetFiles(Store.Folder,"trash.json.*.unreadable").Length==1,"an unreadable trash file is set aside, not lost");
  Trash.Add(a); Trash.Empty(); Trash.Save(); Trash.Load(); Ok(Trash.List(root).Count==0,"emptying the trash empties the file");
  return bad; } }
