using Avalonia; using IdeasBoard; using Avalonia.Controls;
public static class T21 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  Note Film(int i)=>Films.Card("Film "+i,null,new FilmInfo{Year=2000+i},null);
  // an open album is a page between the bars of the window
  { var root=new Note{Title="Main board"}; var a=new Note{Title="Films"}; BoardView.MakeAlbum(a,""); root.Add(a); for(int i=0;i<9;i++) a.Add(Film(i)); var inside=new Note{Title="More"}; BoardView.MakeAlbum(inside,""); a.Add(inside); var words=new Note{Title="A note",Body="with words",W=300,H=90}; a.Add(words); root.Link();
    var v=new BoardView(new BoardFile{Root=root}); void Size(double w,double h){v.Measure(new Size(w,h));v.Arrange(new Rect(0,0,w,h));} Size(1280,800); v.Open(a);
    foreach(var (w,h) in new[]{(1280.0,800.0),(1920,1080),(780,560),(2560,1400)}){ Size(w,h); double wide=Math.Min(1040,w-28); double high=a.Album!.Panel.Height*wide/a.Album.Panel.Width; Ok(Math.Abs(high-(h-MainWindow.BarHeight-75))<2,$"in a window of {w} by {h} the page ends above the bar at the bottom"); }
    Size(1280,800); var tiles=a.Children.Where(c=>c.Film!=null||c.Album!=null).ToList(); Ok(tiles.All(c=>Math.Abs(c.W-BoardView.CardWide)<0.6),"films and albums in it are all as wide as each other"); Ok(words.W<=351&&words.W>BoardView.CardWide,"a note keeps the width it needs");
    Ok(a.Children.All(c=>c.X>=0&&c.X+c.W<=1040)&&!a.Children.SelectMany((c,i)=>a.Children.Skip(i+1).Select(d=>c.Box.Deflate(0.5).Intersects(d.Box))).Any(x=>x),"everything stands within the page, and nothing on top of another");
    var one=a.Children.First(c=>c.Film!=null); v.SendTo([one],root); Ok(one.Parent==root&&Math.Abs(one.W-180)<1,"a film that leaves is as large as it was on the board"); v.SendTo([inside],root); Ok(inside.W==AlbumInfo.PileW&&inside.H==AlbumInfo.PileH,"and an album too"); }
  // side panels
  { var s=new Side("Week","Close",new StackPanel(),()=>{}); Ok(!s.Open,"a side panel starts closed"); s.Show(true,true); Ok(s.Open&&s.Box.IsVisible,"and opens"); s.Show(false,true); Ok(!s.Open,"and closes again"); }
  // light Crystal without a graphics card
  { var keep=Settings.Now; bool dark=Palette.Dark; Settings.Now=new Settings{Style=Skin.Liquid,Mode=Mode.Light}; Palette.Dark=false; using var map=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(120,60)); string? wrong=null;
    try { var wall=Wall.Of(0,false); using var g=map.CreateDrawingContext(); g.Custom(new LiquidOperation(new Rect(10,10,100,40),12,Avalonia.Media.Colors.White,Avalonia.Media.Colors.White,0,1,(wall.Image,new Rect(0,0,120,60),Avalonia.Media.Colors.Transparent))); } catch(Exception e){ wrong=e.Message; }
    Ok(wrong==null,"light glass is drawn without a graphics card "+wrong); Settings.Now=keep; Palette.Dark=dark; }
  // panels let the desktop through when that is chosen
  { var keep=Settings.Now; double V(Skin k,int see){Settings.Now=new Settings{Style=k,SeeThrough=see};return Glass.Veil;} Ok(V(Skin.Liquid,2)<0.25&&V(Skin.Liquid,1)<0.25&&V(Skin.Glass,2)<0.1&&V(Skin.Liquid,0)>0.6,"large panels are clear when See-through is on, and solid when it is off"); Settings.Now=keep; }
  return bad; }
}
