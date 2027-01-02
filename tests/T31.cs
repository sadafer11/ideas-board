using IdeasBoard; using Avalonia; using Avalonia.Controls;
/// The controls of the video player: their glass, and what the pages around a film are told.
static class T31 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  // as clear as the person chose, and never too clear for the words on it
  { Ok(Glass.ApartTint(1,0.45,true)==0.45,"over the board the tint of the buttons is the one of the app's bars"); bool good=true; foreach(var dark in new[]{true,false}) for(double solid=0.35;solid<0.95;solid+=0.05) for(double body=0.15;body<1;body+=0.1){ double a=Glass.ApartTint(solid,body,dark); good&=a is >0 and <=0.97&&1-(1-solid)*(1-a)>=(dark?0.619:0.739); } Ok(good,"over a film they always cover enough of it");
    Ok(Glass.ApartTint(0.6,0.9,true)>Glass.ApartTint(0.6,0.6,true),"less clear panels make less clear buttons"); }
  // YouTube
  { var one=Playable.FromUrl("https://youtu.be/aqz-KE-bpKQ")!; var off=one.TubeFrame("x",true,0.5,false); Ok(off.Contains("setOption('captions','track',{})")&&off.Contains("onApiChange:heard")&&!off.Contains("cc_load_policy:1"),"subtitles are turned off in the player itself, which remembers them"); Ok(off.Contains("const theirs=")&&off.Contains("v.controls=own?1:0"),"YouTube's own menu can be shown, for the quality"); Ok(off.Contains("const room=")&&off.Contains("shape=1.7778"),"the picture makes room by itself");
    Ok(Playable.Heard("subs 0") is {Word:"subs",Numbers:[0]}&&Playable.Heard("subs") is null,"the page says whether there are subtitles"); }
  // a film of this PC
  { var f=Playable.From(new Note{Kind=ElementKind.File,FilePath="/tmp/a.mp4",FileName="a.mp4"})!.Frame("x",false,0.5); Ok(f.Contains("const glass=")&&f.Contains("<div id=g></div>")&&f.Contains("pointer-events:none"),"the film is out of focus behind the buttons, and still takes clicks there"); }
  // all buttons of a YouTube playlist in the narrow panel
  { Button B(double w=34)=>new(){Width=w,Height=34,MinWidth=0,Padding=default}; var right=new (Control,int)[]{(B(),4),(B(),4),(B(),5),(B(44),3),(B(),2)}; var p=new PlayPanel(new TextBlock{Text="A"},new Bubble(B(38),40){Quiet=true,Margin=new Thickness(5,0)},[(B(),1),(B(),6)],[(B(),6),(B(),1)],new DotSlider(0,1,0),right,new DotSlider(0,1,0.5),B()); p.Measure(new Size(640,110)); p.Arrange(new Rect(0,0,640,110)); var at=right.Select(r=>r.Item1.Bounds).ToList(); Ok(at.All(r=>r.Y>0)&&!at.Any(a=>at.Any(b=>a!=b&&a.Intersects(b))),"CC and HD have room beside the others, also for a playlist"); }
  return bad; } }
