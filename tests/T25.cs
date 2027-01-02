using IdeasBoard;
// The calendar by day, week, month and year.
static class T25 {
 public static int Run(){ int bad=0; void Ok(bool b,string s){Console.WriteLine((b?"ok   ":"FAIL ")+s); if(!b)bad++;}
  var t=new DateOnly(2027,1,2); static (DateOnly,DateOnly) P(int a,int b,int c,int d,int e,int f)=>(new(a,b,c),new(d,e,f)); Ok(Spans.Of(Reach.Week,t)==P(2026,12,28,2027,1,3)&&Spans.Of(Reach.Month,t)==P(2027,1,1,2027,1,31)&&Spans.Of(Reach.Year,t)==P(2027,1,1,2027,12,31)&&Spans.Of(Reach.Day,t).To==t,"the days of a week, month and year");
  Ok(Spans.Turn(Reach.Month,new(2027,1,31),1)==new DateOnly(2027,2,1)&&Spans.Turn(Reach.Month,t,-1)==new DateOnly(2026,12,1)&&Spans.Turn(Reach.Year,new(2028,2,29),1)==new DateOnly(2029,1,1)&&Spans.Turn(Reach.Week,t,1)==new DateOnly(2027,1,4)&&Spans.Turn(Reach.Day,t,-2)==new DateOnly(2026,12,31),"turning the page");
  var d=new DateOnly(1902,1,1); for(int i=0;i<50;i++) d=Spans.Turn(Reach.Year,d,-1); for(int i=0;i<400;i++) d=Spans.Turn(Reach.Year,d,1); Ok(d.Year is > 2190 and < 2205,"it stops at the ends: "+d.Year);
  Ok(Spans.Say(Reach.Day,t.AddDays(1),t)=="Tomorrow"&&Spans.Say(Reach.Week,t.AddDays(2),t)=="Next week"&&Spans.Say(Reach.Month,new(2026,12,5),t)=="Last month"&&Spans.Say(Reach.Month,new(2027,4,5),t)=="In 3 months"&&Spans.Say(Reach.Year,new(2024,4,5),t)=="3 years ago"&&Spans.Say(Reach.Year,t,t)=="This year","how far it is from now");
  var b=Spans.Beside([(9,10),(9.5,11),(10,12),(14,15),(13,13.5)]); Ok(b[0]==(0,2)&&b[1]==(1,2)&&b[2]==(0,2)&&b[3]==(0,1)&&b[4]==(0,1),"what happens at the same time stands side by side: "+string.Join(" ",b)); Ok(Spans.Beside([]).Length==0,"an empty day");
  Ok(Calendars.From.Year==Dues.Today.Year-1&&Calendars.To.Year==Dues.Today.Year+1,"calendars are read for three years");
  string ics="BEGIN:VCALENDAR\r\nVERSION:2.0\r\nBEGIN:VEVENT\r\nUID:a\r\nDTSTART:20260105T080000Z\r\nDTEND:20260105T083000Z\r\nRRULE:FREQ=DAILY\r\nSUMMARY:Daily\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n"; var w=System.Diagnostics.Stopwatch.StartNew(); var ev=CalendarFeed.Read(ics,new(2026,1,1),1095,TimeZoneInfo.Utc); Ok(ev.Count==1091&&ev[^1].Start.Year==2028,"an event of every day is there until the end: "+ev.Count+" in "+w.ElapsedMilliseconds+" ms");
  return bad; }
}
