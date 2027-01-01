using IdeasBoard;
static class T7 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  var root=new Note{Title="Main board"}; root.Link(); var p=new Note{Title="P"}; root.Add(p); var a=new Note{Title="A"}; var b=new Note{Title="B",X=400}; p.Add(a); p.Add(b);
  a.Arrows=[new Arrow{To=b.Id,Text="then"},new Arrow{To="gone"}]; var t=Dues.Today; b.Due=t.AddDays(-1);
  var list=new Note{Title="L",Kind=ElementKind.Checklist,Items=[new(){Text="x",Due=t,Done=true},new(){Text="y",Due=t.AddDays(3)},new(){Text="z"}]}; p.Add(list);
  var c=BoardView.Copy(p); var ca=c.Children[0]; Ok(ca.Arrows!.Single() is {Text:"then"} x&&x.To==c.Children[1].Id&&x.To!=b.Id,"arrows in a copy go between the copies"); Ok(a.Arrows.Count==2&&a.Arrows[0].To==b.Id,"and the original keeps its own");
  Ok(BoardView.Copy(a).Arrows==null,"a copy of one end has no arrow");
  var d=Dues.All(root); Ok(d.Count==3&&d[0].Note==b&&!d[0].Done&&d[1].Step?.Text=="x"&&d[1].Done,"what is due comes in order, with single steps");
  Ok(Dues.Presses(b.Due.Value,false)&&!Dues.Presses(b.Due.Value,true)&&!Dues.Presses(t.AddDays(1),false),"late and today press, done and later do not");
  Ok(Dues.Say(t,false)=="Today"&&Dues.Say(t.AddDays(1),false)=="Tomorrow"&&Dues.Say(t.AddDays(-1),false)=="Late, yesterday"&&Dues.Say(t.AddDays(-9),false).StartsWith("Late, "),"dates are said in words");
  list.Due=t; Ok(!Dues.IsDone(list),"a list is not done with a step open"); foreach(var i in list.Items!) i.Done=true; Note.CountVersion++; Ok(Dues.IsDone(list),"and is once all steps are");
  Store.Save(new BoardFile{Root=root}); var g=Store.Load(out _).Root.Children[0]; Ok(g.Children[0].Arrows!.Count==2&&g.Children[1].Due==b.Due&&g.Children[2].Items![1].Due==t.AddDays(3),"arrows and dates are saved and read back");
  Ok(!File.ReadAllText(Path.Combine(Store.Folder,"board.json")).Contains("\"DueDone\""),"a board without them stays as it was");
  return bad; } }
