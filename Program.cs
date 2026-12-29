using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
// Kept free of other application types so that a load failure in any of them can still be shown.
static class Program {
    [STAThread] static void Main(string[] args) {
        AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){Report(e.ExceptionObject);};
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{Run(args);}catch(Exception e){Report(e);Environment.ExitCode=1;}
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static void Run(string[] args) {
        if(args.Length>0 && args[0]=="--apply-update") {Updates.Apply(args);return;}
        bool first;using(var single=new Mutex(true,"Local\\NiyazisugarProxy-SingleInstance",out first)){
            if(!first){MessageBox.Show("NiyaziSUGAR Proxy zaten açık.","NiyaziSUGAR Proxy",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
            ShowWindow();
        }
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static void ShowWindow() {Application.Run(new MainForm());}
    static void Report(object error) {
        string file=Path.Combine(Path.GetTempPath(),"NiyazisugarProxy-hata.txt"),text=Convert.ToString(error);
        try{File.WriteAllText(file,text);}catch(Exception){file="(kaydedilemedi)";}
        MessageBox.Show("Uygulama beklenmeyen bir hatayla durdu.\n\n"+(text.Length>900?text.Substring(0,900)+"…":text)+"\n\nAyrıntı: "+file,"NiyaziSUGAR Proxy",MessageBoxButtons.OK,MessageBoxIcon.Error);
    }
}
