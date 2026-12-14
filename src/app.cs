using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Reflection;
using System.Threading.Tasks;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Net.Imap;
using MailKit.Security;
using MimeKit;
using Forms=System.Windows.Forms;

[assembly: AssemblyVersion("0.2.1.0")]
[assembly: AssemblyFileVersion("0.2.1.0")]
[assembly: AssemblyProduct("MailTrace")]
class Boot {
 public static string Root=AppDomain.CurrentDomain.BaseDirectory;
 public static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
 [STAThread] public static int Main(string[] args){
  bool test=args.Contains("--self-test");
  if(!Root.StartsWith(@"D:\",StringComparison.OrdinalIgnoreCase)){MessageBox.Show("请将整个邮迹文件夹放在 D 盘运行。");return 1;}
  Directory.SetCurrentDirectory(Root);
  AppDomain.CurrentDomain.AssemblyResolve+=(s,a)=>{
   string name=new AssemblyName(a.Name).Name+".dll";
   using(var f=Resource(name)){if(f==null)return null;using(var ms=new MemoryStream()){f.CopyTo(ms);return Assembly.Load(ms.ToArray());}}
  };
  try{
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   bool first;using(var guard=new System.Threading.Mutex(true,"Local\\MailTrace_HZAU_2"+(test?"_test":""),out first)){
    if(!first){MessageBox.Show("邮迹已在运行，请从任务栏打开。");return 2;}
    return Run(test);
   }
  }catch(Exception ex){
   if(test)File.WriteAllText("build\\result.txt",ex.ToString());
   else MessageBox.Show("启动失败。请确认 D 盘文件完整、当前 Windows 账户可访问数据目录。\n"+ex.GetType().Name,"邮迹");
   return 1;
  }
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static int Run(bool test){
  var app=new Application();
  var ui=new Client(test);
  if(test){ui.Check();return 0;}
  return app.Run(ui.w);
 }
}
public class Item {
 public string From,To,Title,Id,Sent,Opened,Mode,Host;
}
public class Profile {
 public Dictionary<string,MailSettings> Servers=new Dictionary<string,MailSettings>();
 public string Address="",Url="",Key="";
 public List<Item> Log=new List<Item>();
}
class Client {
 public Window w;
 string path,user="",pass="";
 bool busy,syncing,testing;
 Profile data=new Profile();
 MailSettings active;
 List<string> files=new List<string>();
 Relay tunnel;
 string tempHost="";
 Forms.NotifyIcon tray;
 DispatcherTimer timer;
 List<IMessageSummary> inbox=new List<IMessageSummary>();
 uint validity;int selection;
 T Get<T>(string n) where T:FrameworkElement{return (T)w.FindName(n);}
 Button B(string n){return Get<Button>(n);}
 TextBox TBox(string n){return Get<TextBox>(n);}
 TextBlock L(string n){return Get<TextBlock>(n);}
 bool Tracking{get{return Get<CheckBox>("track").IsChecked==true;}}
 static string Domain(string email){return email.Substring(email.LastIndexOf('@')+1).ToLowerInvariant();}
 static string Now(){return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");}
 static void Require(bool b,string message){if(!b)throw new Exception(message);}
 void Status(string s){L("status").Text=s;}
 void Page(string p){
  foreach(FrameworkElement a in Get<Grid>("pages").Children){
   bool show=a.Name==p;a.Visibility=show?Visibility.Visible:Visibility.Collapsed;
   B("n"+a.Name).Background=show?new SolidColorBrush(Color.FromRgb(35,83,103)):Brushes.Transparent;
  }
  L("header").Text=new Dictionary<string,string>{{"Account","邮箱登录"},{"Write","写邮件"},{"Sent","发件记录"},{"Inbox","收件箱"},{"Relay","打开提醒"}}[p];
  if(p=="Sent")History();
  if(p=="Inbox"&&user!=""&&inbox.Count==0&&!busy)Refresh();
 }
 static byte[] Entropy=Encoding.UTF8.GetBytes("MailTrace/hzau/v1");
 void Save(){
  var raw=Encoding.UTF8.GetBytes(new JavaScriptSerializer(){MaxJsonLength=32000000}.Serialize(data));
  File.WriteAllBytes(path+".new",ProtectedData.Protect(raw,Entropy,DataProtectionScope.CurrentUser));
  if(File.Exists(path))File.Replace(path+".new",path,null);else File.Move(path+".new",path);
 }
 Profile Load(){
  byte[] raw=ProtectedData.Unprotect(File.ReadAllBytes(path),Entropy,DataProtectionScope.CurrentUser);
  return new JavaScriptSerializer(){MaxJsonLength=32000000}.Deserialize<Profile>(Encoding.UTF8.GetString(raw));
 }
 bool Persist(){
  try{Save();return true;}catch{Status("本地记录保存失败，请确认 D 盘权限和空间。");return false;}
 }
 public Client(bool test){
  testing=test;
  using(var f=Boot.Resource("main.xaml"))w=(Window)System.Windows.Markup.XamlReader.Load(f);
  var dir=Path.Combine(Boot.Root,test?@"build\test":"data");
  Directory.CreateDirectory(dir);
  path=Path.Combine(dir,"mail-"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value+".dat");
  if(!test&&File.Exists(path))data=Load();
  foreach(FrameworkElement child in Get<Grid>("pages").Children){
   string n=child.Name;B("n"+n).Click+=(s,e)=>Page(n);
  }
  B("test").Click+=(s,e)=>Notify("桌面通知测试","这是本机测试，没有发送邮件。");
  B("login").Click+=(s,e)=>Login();B("logout").Click+=(s,e)=>{Logout();Status("已退出邮箱，打开提醒独立运行。");};
  B("attach").Click+=(s,e)=>{
   var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title="选择附件"};
   if(dlg.ShowDialog(w)==true){files=files.Concat(dlg.FileNames).Distinct().ToList();Files();}
  };
  B("clearFiles").Click+=(s,e)=>{files.Clear();Files();};
  B("send").Click+=(s,e)=>Send();
  B("refresh").Click+=(s,e)=>Refresh();
  Get<ListBox>("letters").SelectionChanged+=(s,e)=>Preview();
  Get<ListBox>("history").SelectionChanged+=(s,e)=>{
   var a=Get<ListBox>("history").SelectedItem as ListBoxItem;if(a==null)return;
   var i=(Item)a.Tag; L("info").Text="发件人　"+i.From+"　　收件人　"+i.To+"\n"+i.Title+"\n提交时间　"+i.Sent+"　　"+State(i);
  };
  B("start").Click+=(s,e)=>Start();B("stop").Click+=(s,e)=>{if(ConfirmStop())Stop();};
  B("connect").Click+=(s,e)=>Connect();B("sync").Click+=(s,e)=>Sync(true);
  B("forget").Click+=(s,e)=>{if(MessageBox.Show(w,"移除本机保存的固定地址和密钥？旧邮件将停止同步。","确认",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   data.Url=data.Key=TBox("url").Text=Get<PasswordBox>("key").Password="";Persist();Update();History();};
  B("licenses").Click+=(s,e)=>{
   using(var reader=new StreamReader(Boot.Resource("licenses.txt"))){
    var box=new TextBox{Text=reader.ReadToEnd(),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Top,Padding=new Thickness(20)};
    new Window{Owner=w,Title="MailTrace  ·  第三方许可",Width=740,Height=540,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=box}.ShowDialog();
   }
  };
  if(data.Servers==null)data.Servers=new Dictionary<string,MailSettings>();
  B("manualHelp").Click+=(s,e)=>ShowGuide(true);
  B("backToAccount").Click+=(s,e)=>ShowGuide(false);
  w.PreviewKeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.Escape&&Get<Border>("manual").Visibility==Visibility.Visible){ShowGuide(false);e.Handled=true;}
  };
  B("probe").Click+=(s,e)=>Probe();
  B("resetServer").Click+=(s,e)=>FillSettings(true);
  TBox("address").TextChanged+=(s,e)=>FillSettings(false);
  TBox("address").Text=data.Address;TBox("url").Text=data.Url;
  Get<PasswordBox>("key").Password=data.Key;
  w.Closing+=(s,e)=>{
   if(busy){e.Cancel=true;Status("操作进行中，请稍候。");return;}
   if(!ConfirmStop()){e.Cancel=true;return;}
   Stop();pass="";if(tray!=null){tray.Visible=false;tray.Dispose();}
  };
  Page("Account");Update();
  if(test)return;
  tray=new Forms.NotifyIcon{Text="邮迹 · MailTrace",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Visible=true};
  tray.DoubleClick+=(s,e)=>{w.WindowState=WindowState.Normal;w.Activate();Page("Sent");};
  tray.BalloonTipClicked+=(s,e)=>{w.WindowState=WindowState.Normal;w.Activate();Page("Sent");};
  timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};timer.Tick+=(s,e)=>Sync(false);timer.Start();
  w.Loaded+=(s,e)=>Sync(false);
 }
 void Notify(string title,string msg){
  Status(title+"　"+msg);
  if(tray!=null)tray.ShowBalloonTip(7000,title,msg.Length>120?msg.Substring(0,117)+"…":msg,Forms.ToolTipIcon.Info);
 }
 void Update(){
  L("who").Text=user==""?"尚未登录":user;
  L("link").Text=tempHost!=""?"●  临时连接在线":data.Url!=""?"●  固定服务已配置":"○  提醒未连接";
  L("net").Text=tempHost!=""?"公网验证通过，当前连接有效。":"连接仅用于新邮件，普通发信无需连接。";
  L("tip").Text=(tempHost==""&&data.Url=="")?"请先连接「打开提醒」，或取消勾选后普通发送。":tempHost!=""?"使用临时连接，请保持程序运行。":"使用固定服务，每分钟检查一次。";
  foreach(string n in new[]{"start","stop","send","refresh","login","logout","forget","connect","attach","clearFiles"})B(n).IsEnabled=!busy;
  B("start").IsEnabled=!busy&&tunnel==null;B("stop").IsEnabled=!busy&&tunnel!=null;
  B("login").IsEnabled=!busy&&user=="";B("logout").IsEnabled=!busy&&user!="";
  Get<FrameworkElement>("Write").IsEnabled=!busy;
  TBox("loginName").IsEnabled=Get<FrameworkElement>("settings").IsEnabled=TBox("address").IsEnabled=Get<PasswordBox>("password").IsEnabled=!busy&&user=="";
  TBox("url").IsEnabled=Get<PasswordBox>("key").IsEnabled=!busy;
 }
 void Busy(bool flag,string message){busy=flag;Update();if(message!=null)Status(message);}
 string Error(Exception e){
  if(e is MailKit.Security.AuthenticationException)return "认证失败。请核对完整地址、客户端密码和第三方登录设置。";
  if(e is SslHandshakeException)return "TLS 验证失败，连接已停止。请核对网络与系统时间。";
  if(e is SmtpCommandException)return "发件服务器拒绝请求，状态码 "+(int)((SmtpCommandException)e).StatusCode+"。请检查地址、附件和发件限制。";
  if(e is WebException)return "提醒服务连接失败，请检查网络、服务地址和密钥。";
  if(e is IOException||e is System.Net.Sockets.SocketException)return "连接中断或文件无法访问，请检查网络和附件。";
  return e.GetType()==typeof(Exception)?e.Message:"操作失败（"+e.GetType().Name+"），请检查配置。";
 }
 void ShowGuide(bool open){
  Get<FrameworkElement>("sideBar").IsEnabled=Get<FrameworkElement>("workspace").IsEnabled=!open;
  Get<Border>("manual").Visibility=open?Visibility.Visible:Visibility.Collapsed;
  if(open)B("backToAccount").Focus();else B("manualHelp").Focus();
 }
 void FillSettings(bool reset){
  var a=TBox("address").Text.Trim();string name;
  var m=MailSettings.Preset(a.Contains("@")?Domain(a):"",out name);
  string label=name!=""?"自动配置  ·  "+name:"手动配置  ·  按校方说明填写两行，或点击右上角「其他学校怎么填？」";
  MailSettings saved;
  if(!reset&&data.Servers.TryGetValue(a,out saved)&&saved!=null){
   m=saved;label="已恢复此邮箱上次登录成功的配置";
  }
  if(a=="")label="输入邮箱地址后，将匹配学校或已保存的设置。";
  L("domain").Text=label;
  TBox("smtpHost").Text=m.SmtpHost;TBox("imapHost").Text=m.ImapHost;
  TBox("smtpPort").Text=m.SmtpPort.ToString();TBox("imapPort").Text=m.ImapPort.ToString();
  Get<ComboBox>("smtpSecurity").SelectedIndex=m.SmtpUpgrade?1:0;
  Get<ComboBox>("imapSecurity").SelectedIndex=m.ImapUpgrade?1:0;
  TBox("loginName").Text=m.Login;Get<PasswordBox>("password").Clear();
 }
 MailSettings ReadSettings(){
  int sp,ip;
  int.TryParse(TBox("smtpPort").Text,out sp);int.TryParse(TBox("imapPort").Text,out ip);
  var m=new MailSettings{
   SmtpHost=TBox("smtpHost").Text.Trim().ToLowerInvariant(),
   ImapHost=TBox("imapHost").Text.Trim().ToLowerInvariant(),
   SmtpPort=sp,ImapPort=ip,Login=TBox("loginName").Text.Trim(),
   SmtpUpgrade=Get<ComboBox>("smtpSecurity").SelectedIndex==1,
   ImapUpgrade=Get<ComboBox>("imapSecurity").SelectedIndex==1
  };
  m.Check();return m;
 }
 static void OpenServer(IMailService c,MailSettings m,bool smtp){
  m.Check();
  c.Timeout=18000;
  c.Connect(smtp?m.SmtpHost:m.ImapHost,smtp?m.SmtpPort:m.ImapPort,m.Security(smtp));
  Require(c.IsSecure,"未建立安全连接，已停止。");
 }
 string TestConnection(MailSettings m,bool smtp){
  try{
   using(IMailService c=smtp?(IMailService)new SmtpClient{LocalDomain="localhost"}:new ImapClient()){
    OpenServer(c,m,smtp);
    return "TLS 连接成功";
   }
  }catch(Exception ex){return ex is IOException||ex is System.Net.Sockets.SocketException?"无法连接":Error(ex);}
 }
 async void Probe(){
  MailSettings m;
  try{m=ReadSettings();}catch(Exception ex){Status(Error(ex));return;}
  Busy(true,"正在检查两台服务器的加密连接，不会提交用户名或密码…");
  try{
   var messages=await Task.WhenAll(Task.Run(()=>TestConnection(m,true)),Task.Run(()=>TestConnection(m,false)));
   bool ok=messages.All(x=>x=="TLS 连接成功");
   Status(ok?"收发信加密连接均成功。请核对域名，再输入客户端密码登录。":"发信 SMTP  "+messages[0]+"　 /　 收信 IMAP  "+messages[1]+"　请检查失败行的域名、端口和加密方式。");
  }finally{Busy(false,null);}
 }
 static SmtpClient Smtp(MailSettings m,string a,string p){
  var c=new SmtpClient{LocalDomain="localhost"};
  try{OpenServer(c,m,true);c.Authenticate(m.AuthName(a),p);return c;}catch{c.Dispose();throw;}
 }
 static ImapClient Imap(MailSettings m,string a,string p){
  var c=new ImapClient();
  try{OpenServer(c,m,false);c.Authenticate(m.AuthName(a),p);c.Inbox.Open(FolderAccess.ReadOnly);return c;}catch{c.Dispose();throw;}
 }
 async void Login(){
  string a=TBox("address").Text.Trim(),p=Get<PasswordBox>("password").Password;
  if(!MailSettings.ValidAddress(a)||string.IsNullOrWhiteSpace(p)){Status("请填写完整邮箱地址和客户端密码或授权码。");return;}
  MailSettings m,previous;
  try{m=ReadSettings();}catch(Exception ex){Status(Error(ex));return;}
  string name;
  var preset=MailSettings.Preset(Domain(a),out name);
  bool known=data.Servers.TryGetValue(a,out previous)&&m.Same(previous);
  if(!known&&!m.Same(preset)&&MessageBox.Show(w,"请与学校官方说明核对。登录时，以下服务器将收到此账号的登录凭据。\n\n"+m.Describe(true)+"\n"+m.Describe(false)+"\n\n登录名　"+m.AuthName(a),"确认自定义服务器",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
  Busy(true,"正在验证发信服务器…");
  try{
   await Task.Run(()=>{using(var c=Smtp(m,a,p)){}});
   active=m;user=a;pass=p;data.Address=a;Get<PasswordBox>("password").Clear();
   Status("正在验证收信服务器…");
   try{
    await Task.Run(()=>{using(var c=Imap(m,a,p)){}});
    data.Servers[a]=m;
    Status("登录成功，收发信连接正常。");
   }catch(Exception ex){Status("可发信，IMAP 未通过。"+Error(ex)+"  退出账号后可修改配置。");}
   Persist();Page("Write");
  }catch(Exception ex){Status("SMTP 登录失败。"+Error(ex));}finally{Busy(false,null);}
 }


 void Logout(){
  active=null;user=pass="";selection++;inbox.Clear();Get<ListBox>("letters").Items.Clear();TBox("preview").Clear();
  Get<PasswordBox>("password").Clear();ClearDraft();Update();
 }
 void Files(){L("files").Text=files.Count==0?"未添加附件":string.Join("、",files.Select(x=>Path.GetFileName(x)));L("files").ToolTip=L("files").Text;}
 void ClearDraft(){foreach(string k in new[]{"recipient","subject","body"})TBox(k).Clear();files.Clear();Files();}
 static MimeMessage Make(Item i,string body,string[] files,string key){
  var m=new MimeMessage();m.From.Add(MailboxAddress.Parse(i.From));m.To.Add(MailboxAddress.Parse(i.To));m.Subject=i.Title;
  m.MessageId=MimeKit.Utils.MimeUtils.GenerateMessageId(Domain(i.From));
  var b=new BodyBuilder{TextBody=body};
  if(i.Mode!="off"){
   string url=Relay.Pixel(i.Host,key,i.Id);
   b.HtmlBody="<html><body><div style=\"font-family:sans-serif;line-height:1.7\">"+WebUtility.HtmlEncode(body).Replace("\r\n","\n").Replace("\n","<br>")+"</div><img alt=\"\" width=\"1\" height=\"1\" src=\""+url+"\"></body></html>";
  }
  long total=0;
  foreach(string f in files){total+=new FileInfo(f).Length;Require(total<=20*1024*1024,"附件合计超过 20 MB。");b.Attachments.Add(Path.GetFileName(f),File.ReadAllBytes(f));}
  m.Body=b.ToMessageBody();return m;
 }
 async void Send(){
  if(user==""){Page("Account");Status("请先登录邮箱。");return;}
  string to=TBox("recipient").Text.Trim(),title=TBox("subject").Text.Trim(),body=TBox("body").Text;
  MailboxAddress box;
  if(!MailboxAddress.TryParse(to,out box)||box.Address!=to||!to.Contains("@")||to.Any(char.IsControl)){Status("请填写一个完整的收件邮箱地址。");return;}
  if(title==""||string.IsNullOrWhiteSpace(body)||title.Any(char.IsControl)){Status("请填写主题和正文。");return;}
  string mode=!Tracking?"off":tempHost!=""?"temp":"fixed";
  if(mode=="fixed"&&data.Url==""){Page("Relay");Status("请连接提醒服务后返回写邮件。草稿仍在。");return;}
  string key=mode=="fixed"?data.Key:"";
  var item=new Item{From=user,To=to,Title=title,Id=Relay.Token(),Mode=mode,Host=mode=="fixed"?data.Url:mode=="temp"?tempHost:""};
  string[] attachments=files.ToArray();
  if(MessageBox.Show(w,"收件人　"+to+"\n主题　"+title+"\n附件　"+files.Count+" 个\n"+(mode=="off"?"普通发送":mode=="temp"?"临时打开提醒，退出程序后失效":"固定打开提醒"),"确认发送",MessageBoxButton.OKCancel,MessageBoxImage.Information)!=MessageBoxResult.OK)return;
  Busy(true,"正在准备邮件…");bool accepted=false,started=false;
  try{
   if(mode=="fixed")await Task.Run(()=>Relay.Read(item.Host,key,new string[0]));
   using(var msg=await Task.Run(()=>Make(item,body,attachments,key))){
    using(var smtp=await Task.Run(()=>Smtp(active,item.From,pass))){
     Require(mode!="temp"||tempHost==item.Host,"临时连接中断，未发送。");
     pending=item;Status("正在提交邮件，请勿重复发送…");started=true;
     await Task.Run(()=>smtp.Send(msg));accepted=true;
    }
   }
   item.Sent=Now();data.Log.Insert(0,item);ClearDraft();Page("Sent");
   if(Persist())Status("发件服务器已接受邮件。收件方是否收到及阅读仍待确认。");
   if(item.Opened!=null)Alert(item);
  }catch(Exception ex){Status(accepted?"服务器已接受，请勿重复发送。":(started?"提交结果需核实，请勿直接重发。":"未发送。")+Error(ex));}
  finally{pending=null;Busy(false,null);}
 }
 Item pending;
 ListBoxItem Row(string title,string subtitle,string state,object tag){
  var panel=new DockPanel{Margin=new Thickness(5,8,5,8)};
  var mark=new TextBlock{Text=state,Foreground=Brushes.Teal,FontSize=12,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,2,0)};
  DockPanel.SetDock(mark,Dock.Right);panel.Children.Add(mark);
  var lines=new StackPanel();
  lines.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
  lines.Children.Add(new TextBlock{Text=subtitle,FontSize=12,Margin=new Thickness(0,5,0,0),Foreground=Brushes.SlateGray,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
  panel.Children.Add(lines);
  return new ListBoxItem{Content=panel,Tag=tag,HorizontalContentAlignment=HorizontalAlignment.Stretch};
 }
 async void Refresh(){
  if(user==""){Page("Account");Status("请先登录邮箱。");return;}
  Busy(true,"正在读取最近的邮件…");selection++;
  try{
   var list=await Task.Run(()=>{using(var c=Imap(active,user,pass)){
    validity=c.Inbox.UidValidity;int n=c.Inbox.Count;
    if(n==0)return new List<IMessageSummary>();
    return c.Inbox.Fetch(Math.Max(0,n-25),n-1,new FetchRequest(MessageSummaryItems.UniqueId|MessageSummaryItems.Envelope|MessageSummaryItems.BodyStructure)).Reverse().ToList();
   }});
   inbox=list;var lb=Get<ListBox>("letters");lb.Items.Clear();TBox("preview").Text="选择邮件查看正文";
   foreach(var m in list)lb.Items.Add(Row(m.Envelope.Subject??"无主题",m.Envelope.From.ToString(),m.Envelope.Date.HasValue?m.Envelope.Date.Value.LocalDateTime.ToString("MM-dd HH:mm"):"",m));
   Status("已获取 "+list.Count+" 封邮件。");
  }catch(Exception ex){Status(Error(ex));}finally{Busy(false,null);}
 }
 async void Preview(){
  var row=Get<ListBox>("letters").SelectedItem as ListBoxItem;if(row==null)return;
  int serial=++selection;var m=(IMessageSummary)row.Tag;var settings=active;string u=user,p=pass;uint v=validity;
  var t=TBox("preview");t.Text="正在读取…";
  try{
   var str=await Task.Run(()=>{
    var part=m.TextBody??m.HtmlBody;if(part==null||part.Octets>2000000)return "邮件没有可预览的正文或正文过大，请到网页邮箱查看。";
    using(var c=Imap(settings,u,p)){
     Require(v==c.Inbox.UidValidity,"邮箱已更新，请刷新。");
     using(var body=c.Inbox.GetBodyPart(m.UniqueId,part) as TextPart){
      if(body==null)return "无法预览";
      return body.IsHtml?WebUtility.HtmlDecode(Regex.Replace(body.Text,@"<[^>]*>"," ",RegexOptions.None,TimeSpan.FromSeconds(1))):body.Text;
     }
    }
   });if(serial==selection)t.Text=str;
  }catch(Exception ex){if(serial==selection)t.Text=Error(ex);}
 }
 string State(Item i){
  if(i.Opened!=null)return "可能已打开  "+i.Opened;
  if(i.Mode=="off")return "普通发送";
  if(i.Mode=="temp")return i.Host==tempHost?"等待首次加载":"临时连接已失效";
  if(i.Host!=data.Url)return "固定服务未连接";
  DateTime sent;if(DateTime.TryParse(i.Sent,out sent)&&sent<DateTime.Now.AddDays(-30))return "已过查询期";
  return "暂无加载信号";
 }
 void History(){
  var list=Get<ListBox>("history");list.Items.Clear();L("info").Text="";
  foreach(var i in data.Log.Where(x=>user==""||x.From==user))
   list.Items.Add(Row(i.Title,i.To+"    ·    "+i.Sent,State(i),i));
  L("empty").Visibility=list.Items.Count>0?Visibility.Collapsed:Visibility.Visible;
 }
 void Alert(Item i){Notify("邮件可能已打开",i.To+"　《"+i.Title+"》　首次图片加载 "+i.Opened+"，可能来自预加载。");}
 void Event(string id,string time,string mode,string host){
  var i=data.Log.FirstOrDefault(x=>x.Id==id)??(pending!=null&&pending.Id==id?pending:null);
  if(i==null||i.Mode!=mode||i.Host!=host||i.Opened!=null)return;
  i.Opened=time;if(i==pending)return;
  History();Alert(i);Persist();
 }
 bool ConfirmStop(){return tunnel==null||MessageBox.Show(w,"断开后，已经发出的临时提醒链接会失效。想继续接收提醒，请取消并最小化窗口。","断开临时连接？",MessageBoxButton.OKCancel,MessageBoxImage.Warning)==MessageBoxResult.OK;}
 void Stop(){var old=tunnel;tunnel=null;tempHost="";if(old!=null)old.Dispose();Update();History();}
 async void Start(){
  if(tunnel!=null)return;
  var r=new Relay();tunnel=r;
  r.OnEvent=id=>w.Dispatcher.BeginInvoke(new Action(()=>{if(tunnel==r)Event(id,Now(),"temp",r.Host);}));
  r.OnExit=()=>w.Dispatcher.BeginInvoke(new Action(()=>{if(tunnel==r){Stop();Status("临时连接已结束，原链接失效。");}}));
  Busy(true,"正在申请临时地址并验证公网可达性，预计需要几秒到一分钟…");
  try{
   await Task.Run(()=>r.Open(Boot.Root));
   if(tunnel==r){tempHost=r.Host;Status("临时连接已通过验证，可以返回写邮件。");}
  }catch(Exception ex){Stop();Status(Error(ex));}finally{Busy(false,null);}
 }
 async void Connect(){
  string host=TBox("url").Text.Trim().TrimEnd('/').ToLowerInvariant(),secret=Get<PasswordBox>("key").Password.Trim();
  if(host!=data.Url&&secret==data.Key&&secret!=""){Status("地址已改变，请移除旧配置后重新输入对应密钥。");return;}
  if(!ConfirmStop())return;
  Busy(true,"正在验证固定服务…");
  try{
   await Task.Run(()=>Relay.Read(host,secret,new string[0]));
   Stop();data.Url=host;data.Key=secret;if(Persist())Status("固定服务已验证，已启动每分钟检查。");Sync(false);
  }catch(Exception ex){Status(Error(ex));}finally{Busy(false,null);}
 }
 async void Sync(bool manual){
  if(syncing)return;
  string host=data.Url,k=data.Key;
  if(host==""){if(manual){History();Status(tempHost==""?"没有已连接的提醒服务。":"临时连接会实时更新。");}return;}
  syncing=true;
  try{
   string[] ids=data.Log.Where(x=>x.Host==host&&x.Mode=="fixed"&&x.Opened==null&&State(x)!="已过查询期").Select(x=>x.Id).ToArray();
   if(ids.Length==0&&!manual)return;
   int hits=0;
   for(int n=0;n<Math.Max(1,ids.Length);n+=60){
    var batch=ids.Skip(n).Take(60).ToArray();
    var result=await Task.Run(()=>Relay.Read(host,k,batch));
    if(host!=data.Url||k!=data.Key)return;
    foreach(var pair in result){
     DateTimeOffset t;if(!batch.Contains(pair.Key)||!DateTimeOffset.TryParse(pair.Value,out t))continue;
     Event(pair.Key,t.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss"),"fixed",host);hits++;
    }
   }
   if(manual&&hits==0)Status("已同步，暂无新的加载记录。");
  }catch(Exception ex){Status("固定服务未同步。"+Error(ex));}finally{syncing=false;}
 }
 public void Check(){
  var notes=new List<string>();
  foreach(var name in new[]{"Account","Relay","Write","Sent","Inbox","Account"}){Page(name);w.Measure(new Size(1040,710));w.Arrange(new Rect(0,0,1040,710));}
  var grid=(Grid)w.Content;grid.Background=w.Background;
  foreach(var page in new[]{"Account","Relay","Write","Sent","Inbox"}){
   Page(page);grid.Measure(new Size(1020,690));grid.Arrange(new Rect(0,0,1020,690));grid.UpdateLayout();
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1020,690,96,96,PixelFormats.Pbgra32);
   bmp.Render(grid);var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
   using(var f=File.Create(@"build\test\"+page+".png"))enc.Save(f);
  }
  Page("Account");
  TBox("address").Text="student@example.edu";
  TBox("smtpHost").Text="smtp.example.edu";
  ShowGuide(true);
  grid.Measure(new Size(1020,690));grid.Arrange(new Rect(0,0,1020,690));grid.UpdateLayout();
  var guide=new System.Windows.Media.Imaging.RenderTargetBitmap(1020,690,96,96,PixelFormats.Pbgra32);
  guide.Render(grid);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(guide));
  using(var f=File.Create(@"build\test\Manual.png"))png.Save(f);
  ShowGuide(false);
  Require(TBox("smtpHost").Text=="smtp.example.edu"&&Get<Border>("manual").Visibility==Visibility.Collapsed&&Get<FrameworkElement>("workspace").IsEnabled,"manual guide state");
  notes.Add("PASS XAML page layout and setup guide, draft retained");
  foreach(var s in new[]{"webmail.hzau.edu.cn","mail.hzau.edu.cn","pku.edu.cn","mail.ustc.edu.cn","ustc.edu.cn","zju.edu.cn"}){
   TBox("address").Text="student@"+s;
   var m=ReadSettings();
   Require(m.SmtpPort==(s=="zju.edu.cn"?994:465)&&m.ImapPort==993&&!m.SmtpUpgrade&&!m.ImapUpgrade&&m.AuthName("abc")=="abc","preset "+s);
  }
  TBox("address").Text="demo@pku.edu.cn.example.org";
  Require(TBox("smtpHost").Text==""&&TBox("imapHost").Text=="","must not reuse endpoints");
  TBox("address").Text="demo@custom.example.org";
  Require(MailSettings.ValidAddress(TBox("address").Text)&&!MailSettings.ValidAddress("demo@domain")&&!MailSettings.ValidAddress("broken"),"address");
  TBox("smtpHost").Text="send.example.org";TBox("imapHost").Text="read.example.org";TBox("loginName").Text="student";
  TBox("smtpPort").Text="587";TBox("imapPort").Text="143";
  Get<ComboBox>("smtpSecurity").SelectedIndex=1;Get<ComboBox>("imapSecurity").SelectedIndex=1;
  var custom=ReadSettings();
  Require(custom.Security(true)==SecureSocketOptions.StartTls&&custom.Security(false)==SecureSocketOptions.StartTls&&custom.AuthName("abc")=="student","custom settings");
  TBox("smtpPort").Text="65536";bool rejected=false;
  try{ReadSettings();}catch{rejected=true;}Require(rejected,"port");
  TBox("smtpPort").Text="465";TBox("imapHost").Text="https://wrong.example.org";rejected=false;
  try{ReadSettings();}catch{rejected=true;}Require(rejected,"host");
  data.Servers["demo@custom.example.org"]=custom;Save();data=Load();
  TBox("address").Text="demo@pku.edu.cn";
  Require(ReadSettings().SmtpHost=="smtp.pku.edu.cn"&&TBox("loginName").Text=="","account isolation");
  TBox("address").Text="demo@custom.example.org";Require(ReadSettings().Same(custom),"saved settings");
  Require(new JavaScriptSerializer().Deserialize<Profile>("{\"Address\":\"demo@example.org\"}").Servers!=null,"previous profile");
  TBox("address").Clear();
  notes.Add("PASS 6 preset domains, custom IMAP/SMTP, STARTTLS, validation, settings restore, old profiles");
  if(Boot.Resource("cloudflared.gz")!=null){
   var dir=Path.Combine(Boot.Root,@"build\test\bundle");
   string exe=Relay.BundledTool(dir);Require(File.Exists(exe),"missing bundle");
   notes.Add("PASS standalone helper extraction and SHA256");
  }



  using(var c=new SmtpClient())using(var im=new ImapClient()){Require(c!=null&&im!=null,"mail");}
  var item=new Item{From="test@webmail.hzau.edu.cn",To="demo@example.org",Title="中文测试",Mode="temp",Id=Relay.Token(),Sent=Now(),Host="https://example.invalid"};
  var file=Path.Combine(Boot.Root,@"build\test\附件.txt");File.WriteAllText(file,"sample");
  using(var mail=Make(item,"<test>\n第二行",new[]{file},""))using(var ms=new MemoryStream()){
   mail.WriteTo(ms);ms.Position=0;
   using(var msg=MimeMessage.Load(ms)){
    Require(msg.Attachments.Count()==1&&msg.Subject==item.Title&&msg.HtmlBody.Contains("&lt;test&gt;")&&msg.HtmlBody.Contains(item.Id)&&msg.TextBody.Contains("第二行"),"MIME");
    Require(!msg.Headers.Contains("Disposition-Notification-To")&&!msg.Headers.Contains("Return-Receipt-To"),"receipt request");
   }
  }
  notes.Add("PASS MIME, attachment, escaping, no MDN");
  using(var r=new Relay()){
   string hit=null;r.OnEvent=id=>hit=id;r.Listen();
   using(var wc=new WebClient{Proxy=null}){
    Require(wc.DownloadString(r.Local+r.Probe)==r.Probe.Substring(7)&&hit==null,"probe");
    try{wc.DownloadData(r.Local+"/");throw new Exception("path exposed");}catch(WebException ex){Require(((HttpWebResponse)ex.Response).StatusCode==HttpStatusCode.NotFound,"invalid path");}
    var bytes=wc.DownloadData(Relay.Pixel(r.Local,"",item.Id));
    Require(bytes.SequenceEqual(Relay.Gif)&&System.Threading.SpinWait.SpinUntil(()=>hit!=null,3000)&&hit==item.Id,"image");
    using(var stream=new MemoryStream(bytes))using(var pic=System.Drawing.Image.FromStream(stream))Require(pic.Width==1&&pic.Height==1,"image dimensions");
   }
  }
  notes.Add("PASS loopback GIF, health probe isolation, unknown routes");
  data.Log.Add(item);Event(item.Id,"first","temp",item.Host);Event(item.Id,"second","temp",item.Host);
  Require(item.Opened=="first"&&Load().Log[0].Opened=="first","dedup or encrypted save");
  Require(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains(item.To),"plaintext");
  notes.Add("PASS dedup, notification handler, DPAPI storage");
  item.Mode="off";using(var msg=Make(item,"hello",new string[0],""))Require(msg.HtmlBody==null,"plain");
  notes.Add("PASS normal mail, HMAC "+Relay.Sign(new string('a',32),new string('b',40)));
  File.WriteAllLines("build\\result.txt",notes);
  if(Environment.GetEnvironmentVariable("MAILTRACE_TLS_TEST")=="1"){
   foreach(var domain in new[]{"webmail.hzau.edu.cn","mail.hzau.edu.cn","pku.edu.cn","mail.ustc.edu.cn","zju.edu.cn"}){
    string school;var m=MailSettings.Preset(domain,out school);
    foreach(bool smtp in new[]{true,false}){
     File.AppendAllText("build\\result.txt",m.Describe(smtp)+"  "+TestConnection(m,smtp)+"\n");
    }
   }
  }
 }
}
