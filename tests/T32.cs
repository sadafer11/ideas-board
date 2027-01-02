using IdeasBoard; using Avalonia; using Avalonia.Controls; using Avalonia.Threading; using System.Reflection; using System.Runtime.InteropServices;
/// The buttons of a film stay right under it when it leaves the whole screen. Only for Windows, where that went wrong; .github/workflows/version.yml runs it there.
static class T32 {
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] static extern bool SetWindowPos(nint w,nint after,int x,int y,int wide,int high,uint how); [DllImport("user32.dll")] static extern void mouse_event(uint what,int x,int y,int data,nint extra);
  static void Wait(int ms){ var f=new DispatcherFrame(); DispatcherTimer.RunOnce(()=>f.Continue=false,TimeSpan.FromMilliseconds(ms)); Dispatcher.UIThread.PushFrame(f); }
  public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s);if(!b)bad++;}
    var file=Path.GetFullPath("tests/data/films/film.mp4"); var n=new Note{Kind=ElementKind.File,Title="Film",FileName="film.mp4",FilePath=file}; Ok(File.Exists(file)&&Playable.From(n)!=null,"there is a film to try");
    var under=new Window{Width=700,Height=500,ShowInTaskbar=false}; under.Show(); var f=new FloatWindow(Playable.From(n)!,"t32","Film",true); f.Closing+=(_,e)=>{ if(f.Tag==null){ e.Cancel=true; Console.WriteLine("     the film wanted to close"); } }; f.Width=420; f.Height=236; f.Show(under); f.Position=new(100,120); Wait(2500);
    Window Own(string k){ var h=typeof(FloatWindow).GetField(k,(BindingFlags)52)!.GetValue(f)!; return (Window)h.GetType().GetProperty("Own")!.GetValue(h)!; } bool win=OperatingSystem.IsWindows();
    void Point(int x,int y){ if(win) SetCursorPos(x,y); }
    bool There(string when){ var d=Own("_deck"); var b=Own("_bar"); double s=f.RenderScaling; var at=f.PointToScreen(default); int low=at.Y+(int)Math.Round(f.ClientSize.Height*s); Console.WriteLine($"     {when}: film {at} {f.ClientSize}, buttons {d.Position} {d.ClientSize}, above {b.Position} {b.ClientSize}");
      // Elsewhere the windows of the buttons are put aside while they are not seen.
      bool size=Math.Abs(d.ClientSize.Width-f.ClientSize.Width)<2&&d.ClientSize.Height is >100 and <180&&b.ClientSize.Width<300; return size&&(!win||Math.Abs(d.Position.X-at.X)<=1&&Math.Abs(d.Position.Y-low)<=1); }
    Ok(There("first"),"the buttons are right under the film"); bool all=true, back=true;
    for(int i=0;i<4;i++){ Point(200+i,200); Wait(200); f.WindowState=WindowState.FullScreen; Wait(500); Point(i%2==0?400:990,i%2==0?300:740); Wait(i<2?1200:300); var d=Own("_deck"); Console.WriteLine($"     whole: film {f.ClientSize}, buttons {d.Position} {d.ClientSize}"); all&=Math.Abs(d.ClientSize.Width-f.ClientSize.Width)<2&&d.ClientSize.Height<100; f.WindowState=WindowState.Normal; Wait(700); back&=There("back"); }
    Ok(all,"on the whole screen they have its width"); Ok(back,"and back in the window they are right under it again");
    if(win){ // With the button itself, in the lower right corner, as a person does.
      bool click=true; for(int i=0;i<2;i++){ f.WindowState=WindowState.FullScreen; Wait(600); Point(700,400); Wait(200); var d=Own("_deck"); Point(d.Position.X+d.PointToScreen(new(d.ClientSize.Width,0)).X-d.Position.X-32,d.Position.Y+35); Wait(400); mouse_event(2,0,0,0,0); Wait(60); mouse_event(4,0,0,0,0); Wait(900); click&=f.WindowState==WindowState.Normal&&There("clicked"); f.WindowState=WindowState.Normal; Wait(300); } Ok(click,"also when it leaves by its own button");
      // Left as large as on the whole screen, which is what people saw.
      var own=Own("_deck"); SetWindowPos(own.TryGetPlatformHandle()!.Handle,0,own.Position.X,own.Position.Y,1024,70,0x14); Console.WriteLine($"     pushed: {own.ClientSize}"); Wait(500); Ok(There("looked after"),"buttons with a wrong size are put right without a touch"); }
    f.Tag=1; f.Close(); under.Close(); Wait(100);
    return bad; } }
