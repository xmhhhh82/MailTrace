using System;
using System.Net;
using System.Text.RegularExpressions;
using MailKit.Security;
using MimeKit;

// Login settings belong to a single address. Passwords never enter this object.
public sealed class MailSettings {
 public string SmtpHost="",ImapHost="",Login="";
 public int SmtpPort=465,ImapPort=993;
 public bool SmtpUpgrade,ImapUpgrade;

 public static MailSettings Preset(string domain,out string label){
  var m=new MailSettings();
  switch(domain.ToLowerInvariant()){
   case "mail.hzau.edu.cn":
   case "webmail.hzau.edu.cn":
    label="华中农业大学"; m.SmtpHost=m.ImapHost=domain.ToLowerInvariant();break;
   case "pku.edu.cn":
    label="北京大学";m.SmtpHost="smtp.pku.edu.cn";m.ImapHost="imap.pku.edu.cn";break;
   case "ustc.edu.cn":
   case "mail.ustc.edu.cn":
    label="中国科学技术大学";m.SmtpHost=m.ImapHost="mail.ustc.edu.cn";break;
   case "zju.edu.cn":
    label="浙江大学";m.SmtpHost="smtp.zju.edu.cn";m.ImapHost="imap.zju.edu.cn";m.SmtpPort=994;break;
   default:label="";break;
  }
  return m;
 }
 public static bool ValidAddress(string s){
  MailboxAddress address;
  return s.Length<=254&&!Regex.IsMatch(s,@"[\s\p{Cc}<>]")&&MailboxAddress.TryParse(s,out address)
    &&address.Address==s&&s.LastIndexOf('@')>0&&HostOK(s.Substring(s.LastIndexOf('@')+1));
 }
 static bool HostOK(string s){
  IPAddress ip;
  return s!=null&&s.Length<=253&&Regex.IsMatch(s,@"\A(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\z")
    &&!IPAddress.TryParse(s,out ip);
 }
 public void Check(){
  if(!HostOK(SmtpHost)||!HostOK(ImapHost))throw new Exception("请填写学校的 SMTP 和 IMAP 服务器域名，不要带网址前缀、端口或路径。");
  if(SmtpPort<1||SmtpPort>65535||ImapPort<1||ImapPort>65535)throw new Exception("端口应为 1 到 65535 的整数。");
  if(Login==null||Login.Length>254||Regex.IsMatch(Login,@"[\p{Cc}]"))throw new Exception("请检查登录名。");
 }
 public bool Same(MailSettings other){
  return other!=null&&SmtpHost==other.SmtpHost&&ImapHost==other.ImapHost&&SmtpPort==other.SmtpPort&&ImapPort==other.ImapPort&&SmtpUpgrade==other.SmtpUpgrade&&ImapUpgrade==other.ImapUpgrade&&Login==other.Login;
 }
 public string AuthName(string email){return string.IsNullOrEmpty(Login)?email:Login;}
 public SecureSocketOptions Security(bool smtp){
  return (smtp?SmtpUpgrade:ImapUpgrade)?SecureSocketOptions.StartTls:SecureSocketOptions.SslOnConnect;
 }
 public string Describe(bool smtp){
  return (smtp?"SMTP  "+SmtpHost+":"+SmtpPort:"IMAP  "+ImapHost+":"+ImapPort)+"  "+(Security(smtp)==SecureSocketOptions.StartTls?"STARTTLS":"SSL/TLS");
 }
}
