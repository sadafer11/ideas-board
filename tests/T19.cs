using Avalonia; using IdeasBoard; using Avalonia.Controls;
public static class T19 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  Track F(string n)=>new(){Title=n,File="/x/"+n+".mp3",Length=10}; Track P(int i)=>new(){Title="S"+i,Url="https://open.spotify.com/track/"+("t"+i).PadRight(22,'x'),Length=60}; string Say(MusicQueue q)=>string.Join("",q.Songs.Select((s,i)=>i==q.At?"["+s.Title+"]":s.Title));
  var q=new MusicQueue(); Ok(q.Now==null&&q.Next(true)==-1&&q.Before==-1&&!q.Remove(0),"an empty queue has nothing to say"); q.Clear(); q.Mix(true); q.Mix(false); q.Empty();
  List<Track> abc=[F("a"),F("b"),F("c"),F("d")]; q.Play(abc,1); Ok(Say(q)=="a[b]cd"&&q.Left==2&&!ReferenceEquals(q.Now,abc[1]),"plays from the one that was chosen");
  q.Add([F("x"),F("y")],true); Ok(Say(q)=="a[b]xycd","play next comes right after"); q.Add([F("z")],false); Ok(Say(q)=="a[b]xycdz","the queue grows at its end");
  q.Move(6,0); Ok(Say(q)=="za[b]xycd","a song moves, and what plays goes on"); q.Move(2,4); Ok(Say(q)=="zaxy[b]cd"&&q.Now!.Title=="b","also the one that plays"); q.Move(99,0); q.Move(0,99); Ok(Say(q)=="axy[b]cdz","never beyond the end");
  Ok(!q.Remove(0)&&Say(q)=="xy[b]cdz","one before it goes out"); Ok(q.Remove(2)&&Say(q)=="xy[c]dz","when the one that plays goes, the next has its place"); q.Mix(true); Ok(q.At==0&&q.Now!.Title=="c"&&q.Songs.Count==5,"mixed, what plays is first"); q.Mix(false); Ok(Say(q)=="xy[c]dz","and back in the old order");
  q.Mix(true); q.Add([F("n")],true); q.Mix(false); Ok(Say(q)=="xy[c]ndz","added while mixed, it stays after its song"); q.Clear(); Ok(Say(q)=="xy[c]"&&q.Next(true)==-1,"what comes next goes out");
  q.Again=MusicQueue.Repeat.All; Ok(q.Next(true)==0&&q.Before==1,"all of them again"); q.Again=MusicQueue.Repeat.One; Ok(q.Next(true)==2&&q.Next(false)==0,"one again, unless one goes on by hand"); q.Again=MusicQueue.Repeat.Off; q.Go(0); Ok(q.Before==-1&&q.Next(false)==1,"from the first");
  q.Remove(1);q.Remove(1); Ok(q.Remove(0)&&q.Now==null&&q.At==-1,"the last one goes"); q.Add([F("k")],false); Ok(Say(q)=="[k]","and a new one can come");
  // Spotify plays its own songs in one go, and stops where a file comes
  q.Play([P(1),F("f"),P(2),P(3),P(4),F("g"),P(5)],3); var (words,uris,at)=q.Order(); Ok(uris.Count==3&&at==1&&uris[1]==q.Now!.Uri&&words.Contains("\"position\":1"),"files between songs of Spotify end its part");
  Ok(P(1).IsSong&&!F("a").IsSong&&!P(1).IsWhole&&new Track{Url="https://open.spotify.com/album/"+"a".PadRight(22,'x')}.IsWhole,"a song, a file, a whole album"); Ok(P(1).Card() is {Kind:ElementKind.Link,Title:"S1"}&&F("a").Card() is {Kind:ElementKind.File,FileName:"a.mp3"},"a song goes onto the board");
  // files
  var n=Sounds.Named("/m/03 - Small Rivers - Window seat.ogg"); Ok(n.Title=="Window seat"&&n.By=="Small Rivers","artist and title from the name"); n=Sounds.Named("/m/voice_note.wav"); Ok(n.Title=="voice note"&&n.By=="","only a name"); Ok(Sounds.Named("/m/99 Red.mp3").Title.Contains("Red")&&Sounds.Named("/m/07.mp3").Title.Length>0,"numbers in names");
  Ok(Track.Of(new Note{Kind=ElementKind.File,FilePath="/m/notes.txt"})==null&&Track.Of(new Note{Kind=ElementKind.File,FilePath="/m/a.mp4"})==null&&Track.Of(new Note{Kind=ElementKind.File,FilePath="/m/Ana - Rain.mp3",Title="Ana - Rain"}) is {Title:"Rain",By:"Ana"}&&Track.Of(new Note{Kind=ElementKind.File,FilePath="/m/Ana - Rain.mp3",Title="For Marta"}) is {Title:"For Marta"},"a file on the board: its own name, or the one it was given");
  List<Sound> all=[new(){Path="/1",Title="Zoo",By="Ana",Album="K",No=2,Changed=1},new(){Path="/2",Title="ant",By="Bo",Album="A",No=1,Changed=3},new(){Path="/3",Title="Moon",By="Ana",Album="K",No=1,Changed=2}]; string Sh(string by,string f="")=>string.Join(",",Sounds.Shown(all,by,f).Select(s=>s.Title));
  Ok(Sh("by")=="Moon,Zoo,ant"&&Sh("title")=="ant,Moon,Zoo"&&Sh("album")=="ant,Moon,Zoo"&&Sh("new")=="ant,Moon,Zoo"&&Sh("title","ana")=="Moon,Zoo"&&Sh("by","xx")=="","songs of this PC in order, and found: "+Sh("by")+" "+Sh("album"));
  if(File.Exists("/tmp/songs/x.flac")){ var s=Sounds.Named("/tmp/songs/x.flac"); Sounds.Look(s); Ok(s.Title=="Salt and lemon"&&s.By=="Juno Vale, Mira"&&s.Album=="Kites"&&Math.Abs(s.Length-12)<1&&s.Cover!=null,"names, length and cover in a file"); var junk=Path.Combine(Store.Folder,"junk.mp3"); File.WriteAllBytes(junk,[1,2,3]); s=Sounds.Named(junk); Sounds.Look(s); Ok(s.Title=="junk","a broken file keeps its name"); }
  // the lists
  var rows=new TrackRows{Extra="cross",CanMove=true}; int plays=-1; rows.Plays+=i=>plays=i; rows.All=[new("Playlists",Head:true),new("A"),new("B","by","1:00")]; rows.Measure(new Size(300,900)); Ok(rows.DesiredSize.Height==TrackRows.HeadRow+2*TrackRows.Row+6,"as tall as its lines");
  // the board makes room for the panel
  { var r=new Note{Title="Main board"}; for(int i=0;i<4;i++) r.Add(new Note{Title="N"+i,X=i*600,Y=0,W=230,H=80}); r.Link(); var v=new BoardView(new BoardFile{Root=r}); v.Measure(new Size(1280,800)); v.Arrange(new Rect(0,0,1280,800)); Ok(v.Free==1280,"all of it is free"); var wide=v.FitCamera(r).S; v.Side=364; Ok(v.Free==916&&v.FitCamera(r).S<wide,"beside the panel everything fits in what is left"); v.Side=1000; Ok(v.Free==1280,"no room beside it"); v.Side=0; Ok(v.Free==1280&&v.FitCamera(r).S==wide,"and back"); }
  return bad; }
}
