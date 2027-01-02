using Avalonia; using Avalonia.Media; using Avalonia.Media.Imaging; using IdeasBoard; using SkiaSharp;
// Minimal is flat and solid, Crystal is glass.
static class T28 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;} var keep=Settings.Now; bool dark=Palette.Dark;
  SKBitmap Paint(Action<DrawingContext> what){ using var map=new RenderTargetBitmap(new PixelSize(300,200)); using(var g=map.CreateDrawingContext()) what(g); using var m=new MemoryStream(); map.Save(m); m.Position=0; return SKBitmap.Decode(m); }
  foreach(bool d in new[]{true,false}) { string now=d?" in the dark":" in the light"; var box=new Rect(50,50,200,100); void Use(Skin k){ Settings.Now=new Settings{Style=k,Background=Wall.Liquid,Mode=d?Mode.Dark:Mode.Light,SeeThrough=2}; Palette.Apply(d); }
   void Stripes(DrawingContext g){ for(int i=0;i<30;i++) g.FillRectangle(i%2==0?Brushes.Black:Brushes.White,new Rect(i*10,0,10,200)); }
   bool Even(SKBitmap b){ var c=b.GetPixel(100,100); for(int x=70;x<230;x+=3) if(b.GetPixel(x,100)!=c) return false; return c.Alpha==255; }
   Use(Skin.Glass); Ok(Look.Flat&&Look.Glass&&!Look.Liquid,"Minimal is the flat one"+now);
   using(var b=Paint(g=>{Stripes(g);Glass.Draw(g,box,12);})) Ok(Even(b),"nothing comes through a panel of Minimal"+now);
   using(var b=Paint(g=>{Stripes(g);Glass.Slab(g,box,12,Glass.Tint(new Note(),false),1,false,false,true);})) Ok(Even(b)&&b.GetPixel(45,160)==SKColors.Black&&b.GetPixel(55,160)==SKColors.White,"nor through a note, and it throws no shadow"+now);
   using(var b=Paint(g=>{g.FillRectangle(new SolidColorBrush(Palette.Root),new Rect(0,0,300,200));Glass.Draw(g,box,12);})) Ok(b.GetPixel(100,100)!=b.GetPixel(10,10),"a panel differs from the ground"+now); Ok(Glass.Veil==0,"no layer on its large panels"+now);
   SKBitmap Ground(Skin k){ Use(k); var b=new Backdrop(); b.Measure(new Size(300,200)); b.Arrange(new Rect(0,0,300,200)); return Paint(g=>b.Render(g)); }
   using(var m=Ground(Skin.Glass)) using(var c=Ground(Skin.Liquid)) { bool same=true; var seen=new HashSet<SKColor>(); for(int x=5;x<300;x+=15) for(int y=5;y<200;y+=15){ same&=m.GetPixel(x,y)==c.GetPixel(x,y); seen.Add(m.GetPixel(x,y)); } Ok(same&&seen.Count>20,"Minimal shows the same background as Crystal"+now); }
   Use(Skin.Liquid); Ok(!Look.Flat&&Glass.Veil>0,"Crystal is still glass"+now); }
  Settings.Now=keep; Palette.Apply(dark); return bad; } }
