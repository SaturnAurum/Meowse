using System;
using System.Linq;
using System.IO;
class Checks {
 static int failures,count;
 static DateTime t=new DateTime(2026,12,29,9,0,0);
 static void Test(bool b,string name){count++;if(!b){Console.WriteLine("FAIL "+name);failures++;}}
 static void Expect(string s,string expected) {
    var c=new CatPlan(null);string r=c.Handle(s,t);
    string got=String.Join(",",c.Cards(t).Select(x=>x.Due.ToString("HH:mm")+x.Title));
    Test(got==expected&&(r!=null||expected==""),"「"+s+"」 => "+got+"    reply: "+r); }
 static void Main(){
  Expect("我今天的计划是：上午10点写报告，下午三点开会，晚上八点健身","10:00写报告,15:00开会,20:00健身");
  Expect("今天下午三点提醒我交报告","15:00交报告");
  Expect("今日计划 写报告、回邮件","09:10写报告,09:35回邮件");
  Expect("今日计划：\n1. 10:00 写报告\n2. 下午三点开会\n3. 晚上八点健身","10:00写报告,15:00开会,20:00健身");
  Expect("今日计划：1、10:00 写报告；2、下午三点开会；3、晚上八点健身","10:00写报告,15:00开会,20:00健身");
  Expect("今日计划 13:50 写报告","13:50写报告");
  Expect("提醒我10分钟后喝水","09:10喝水");
  Expect("10分钟后提醒我喝水","09:10喝水");
  Expect("明天下午三点提醒我交报告","");
  Expect("明天的计划：上午开会","");
  Expect("下午三点半提醒我做饭","15:30做饭");
  Expect("请提醒我今天下午四点一刻喝水","16:15喝水");
  Expect("帮我20分钟后提醒我出去","09:20出去");
  Expect("半小时后提醒我喝水","09:30喝水");
  Expect("一小时后提醒我喝水","10:00喝水");
  Expect("二十五分钟后提醒我喝水","09:25喝水");
  Expect("今天要做什么？","");
  Expect("今天我要去公园吗？","");
  Expect("现在几点了","");
  Expect("我今天完成了写报告","");
  Expect("我今天要回家了","");
  Expect("16:80 提醒我走走","");
  Expect("25:00 提醒我走走","");
  Expect("今日计划 9:30 做事，26:00 干活","");
  Expect("今日计划 09:30 做事，15:00 干活","09:30做事,15:00干活");
  Expect("今天计划 10点开会","10:00开会");
  Expect("上午9点写报告，下午2点看书","09:00写报告,14:00看书");
  Expect("我今天计划的任务是下午三点开会、晚上八点健身","15:00开会,20:00健身");
  Expect("帮我规划一下今天的任务","");
  Expect("帮我记一下今天的计划：下午三点写报告，晚上八点开会","15:00写报告,20:00开会");
  Expect("今天我要做三件事：写报告、回邮件、打扫卫生","09:10写报告,09:35回邮件,10:00打扫卫生");
  Expect("请在10分钟后提醒我打电话","09:10打电话");
  Expect("14:30 写报告","14:30写报告");
  Expect("一点也不觉得困","");
  Expect("今天我想做什么？","");
  var c=new CatPlan(null);
  foreach(string s in new[]{"今天要做什么？","帮我规划一下今天的任务","今天还有什么任务","今天还要做什么","今日待办","我的计划","任务清单","今日清单","今日计划","今天的任务","给我看看今天的任务","今日计划？","今日任务","我今天要做什么？","看看今天还有什么事没做","我今天的任务是什么","今天有哪些事要做","10分钟后提醒我","明天提醒我干活","今天下午三点提醒我","30分钟后提醒我干活吗？"}){
    Test(c.Handle(s,t)!=null && c.Cards(t).Length==0,"local query "+s);}
  foreach(string s in new[]{"你好喵","你吃了什么","你叫什么名字","今天星期几","我今天心情很糟","今天下雨了","给我个建议","我今天完成了报告","昨天我加班了","你觉得我今天工作认真吗？","今天几点了？","我想摸你","你好"}){
    Test(c.Handle(s,t)==null,"chat "+s);}
  c=new CatPlan(null);
  string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid()+".txt");
  c=new CatPlan(path);
  c.Handle("今日计划 10点写报告，11点开会",t);
  bool scratch;
  Test(c.Cards(t).Length==2 && c.Focus(t)=="写报告","saved");
  foreach(string s in new[]{"完成 1？","删除 1？","1完成了吗","开始 1？","写报告做完了？","修改 1 16:00 交报告？"})
    Test(c.Handle(s,t)!=null && c.Cards(t).Length==2 && c.Cards(t)[0].Status=="待办" && c.Cards(t)[0].Title=="写报告","safe question "+s);
  t=t.AddHours(1);Test(c.Poll(t.AddSeconds(-1),out scratch)==null,"no early reminder");
  Test(c.Poll(t,out scratch)!=null&&!scratch,"initial reminder");
  c=new CatPlan(path);
  Test(c.Poll(t.AddSeconds(299),out scratch)==null,"scratch not before 5 min");
  Test(c.Poll(t.AddMinutes(5),out scratch)!=null&&scratch,"scratch after 5 min");
  Test(c.Poll(t.AddMinutes(30),out scratch)!=null&&!scratch,"final reminder");
  Test(c.Poll(t.AddMinutes(35),out scratch)==null,"no repeated scratches");
  t=t.AddMinutes(35);
  foreach(string s in new[]{"推迟 1 10分钟","稍后提醒","10分钟后再提醒我","推迟10分钟"}){
    Test(c.Handle(s,t)!=null&&c.Cards(t)[0].Due==t.AddMinutes(10)&&c.Cards(t).Length==2,s);}
  Test(c.Handle("开始 1",t)!=null&&c.Cards(t)[0].Started,"start");
  Test(c.Poll(t.AddMinutes(25),out scratch)!=null&&!scratch && c.Cards(t)[0].Started,"progress");
  Test(c.Handle("暂停 1",t)!=null&&c.Cards(t)[0].Status=="已暂停","pause");
  Test(c.Handle("继续 1",t)!=null&&c.Cards(t)[0].Started,"resume");
  Test(c.Handle("写报告做完了",t)!=null&&c.Cards(t)[0].Done,"done by title");
  Test(c.Handle("重开 1",t)!=null&&!c.Cards(t)[0].Done,"reopen");
  Test(c.Handle("修改 1 14:00 新标题",t)!=null&&c.Cards(t)[0].Title=="新标题","edit");
  Test(c.Handle("完成 1",t)!=null&&c.Cards(t)[0].Done,"done");
  Test(c.Handle("删除 1",t)!=null&&c.Cards(t)[0].Title=="开会","remove");
  c.Handle("确认清空今日计划",t);
  Test(c.Cards(t).Length==1,"unconfirmed clear");
  c.Handle("清空今日计划",t);c.Handle("确认清空今日计划",t);
  Test(c.Cards(t).Length==0,"clear all");
  c.Add("写报告",t); Test(c.Cards(t.AddDays(1)).Length==0,"midnight");
  Test(new CatPlan(path).Cards(t.AddDays(1)).Length==0,"midnight reboot");
  Console.WriteLine(count+" checks, "+failures+" failures.");
  Environment.ExitCode=failures==0?0:1;
 }
}
