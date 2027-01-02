using IdeasBoard; using System.Reflection; using SkiaSharp; using Avalonia; using Avalonia.Threading;
static class T29 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  // pictures are read no larger than they are shown
  { Directory.CreateDirectory(Store.Media); void Make(string name,int w,int h){ using var s=SKSurface.Create(new SKImageInfo(w,h)); s.Canvas.Clear(SKColors.Teal); using var i=s.Snapshot(); using var d=i.Encode(SKEncodedImageFormat.Jpeg,80); File.WriteAllBytes(Path.Combine(Store.Media,name),d.ToArray()); }
    Make("t29-big.jpg",3000,2000); Make("t29-poster.jpg",400,600);
    long Used()=>(long)typeof(Pictures).GetField("_bytes",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
    SKImage? At(string f,double size){ Pictures.Get(f,size,out _); for(int i=0;i<400&&Pictures.Reading;i++){ Thread.Sleep(10); Dispatcher.UIThread.RunJobs(); } return Pictures.Get(f,size,out _); }
    long before=Used(); var tiny=At("t29-big.jpg",60)!; Ok(tiny.Width==96&&Used()==before,"a very small picture takes the tiny copy only");
    var small=At("t29-big.jpg",300)!; long some=Used()-before; Ok(small.Width==480&&small.Height==320&&some==480*320*4,"at a usual size only the small copy is kept: "+small.Width+"x"+small.Height+", "+some);
    var large=At("t29-big.jpg",1500)!; long all=Used()-before; Ok(large.Width==2400&&large.Height==1600&&all==some+2400L*1600*4,"shown large, it is read again in full: "+large.Width+", "+all); Ok(At("t29-big.jpg",300)!.Width==480,"and small again it uses the small copy");
    before=Used(); var poster=At("t29-poster.jpg",300)!; var near=At("t29-poster.jpg",900)!; Ok(poster.Height==600&&near.Height==600&&Used()-before<=2*400*600*4,"a poster is hardly shrunk: "+poster.Height);
    Pictures.Again("t29-big.jpg"); Pictures.Again("t29-poster.jpg"); Ok(Pictures.Get("t29-gone.jpg",300,out _)==null&&At("t29-gone.jpg",300)==null,"a picture that is gone is not there"); }
  // a shadow lies around a thing, and not under it
  { Ok((SKRuntimeEffect?)typeof(Shade).GetField("Effect",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!=null&&LiquidOperation.Works,"the programs for the graphics card are right");
    var s=new Shade(new Rect(100,100,200,80),18,Shade.Low); Ok(s.Bounds.Contains(new Rect(106,112,188,68))&&s.Bounds.Width<260,"a shadow takes little more room than what throws it: "+s.Bounds); }
  return bad; } }
