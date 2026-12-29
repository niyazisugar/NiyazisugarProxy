using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
namespace NeviSocks {
internal static class ClientTabTests {
 static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
 internal static void Run(string directory,string report){
  Directory.CreateDirectory(directory);
  var settings=new Settings{profiles=new List<Profile>{new Profile{server="192.0.2.10",port=1080,username="a",password="private-a"},new Profile{server="192.0.2.20",port=1080,username="b",password="private-b"}},selected=1,game="legacy-game.exe",appMode=true,multiProxyReady=true};
  Profiles.Save(settings,directory);var flags=BindingFlags.NonPublic|BindingFlags.Instance;
  using(var form=new MainForm(null,false,directory)){
   var game=(TextBox)typeof(MainForm).GetField("game",flags).GetValue(form);var combo=(ComboBox)typeof(MainForm).GetField("combo",flags).GetValue(form);
   settings=(Settings)typeof(MainForm).GetField("settings",flags).GetValue(form);
   Assert(settings.clientTabs.Count==1&&combo.SelectedIndex==1&&game.Text=="legacy-game.exe","Existing proxy/game not migrated into first tab");
   game.Text="C:\\Games\\Client-A.exe";form.AddClientTab();Assert(combo.SelectedIndex==0,"New tab did not select next proxy");game.Text="C:\\Games\\Client-B.exe";
   form.SwitchClientTab(0);Assert(combo.SelectedIndex==1&&game.Text=="C:\\Games\\Client-A.exe","First tab settings overwritten by second tab");
   form.SwitchClientTab(1);Assert(combo.SelectedIndex==0&&game.Text=="C:\\Games\\Client-B.exe","Second tab settings lost");
   form.Show();Application.DoEvents();using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(0,0,form.Width,form.Height));image.Save(report+".tabs.png",System.Drawing.Imaging.ImageFormat.Png);}form.Close();
  }
  settings=Profiles.Load(directory);Assert(settings.clientTabs.Count==2&&settings.activeTab==1&&settings.clientTabs[0].selected==1&&settings.clientTabs[1].selected==0,"Tab state did not survive encrypted save/reload");
  using(var form=new MainForm(null,false,directory)){
   settings=(Settings)typeof(MainForm).GetField("settings",flags).GetValue(form);var game=(TextBox)typeof(MainForm).GetField("game",flags).GetValue(form);
   form.CloseClientTab(0);Assert(settings.clientTabs.Count==1&&settings.clientTabs[0].id==2&&game.Text=="C:\\Games\\Client-B.exe","Closing preceding tab changed active configuration");
   form.CloseClientTab(0);Assert(settings.clientTabs.Count==1,"Last tab removed");
   for(int i=0;i<10;i++)form.AddClientTab();Assert(settings.clientTabs[1].id==3&&settings.clientTabs[10].id==12,"Tab identifiers reused");
   form.SwitchClientTab(0);Assert(game.Text=="C:\\Games\\Client-B.exe","Overflow tabs changed first tab");
   comboImportTest(form,settings,flags);
  }
  var clear=System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(directory,"profiles-native.dat")));Assert(!clear.Contains("private-a")&&!clear.Contains("private-b"),"Tab persistence exposed credentials");
 }
 static void comboImportTest(MainForm form,Settings settings,BindingFlags flags){
  // Rebuilding the profile dropdown must retain an explicitly selected new profile.
  settings.profiles.Add(new Profile{server="192.0.2.30",port=1080,username="",password=""});settings.selected=2;
  typeof(MainForm).GetMethod("RefreshProfiles",flags).Invoke(form,null);
  Assert(((ComboBox)typeof(MainForm).GetField("combo",flags).GetValue(form)).SelectedIndex==2,"Dropdown rebuild lost desired proxy selection");
 }
}
}
