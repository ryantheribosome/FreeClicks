using System;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace FreeClicks {
    class Fixture : Form {
        protected override bool ShowWithoutActivation {get{return true;}}
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        static async Task<string> Run(string args,int expected) {
            return await Task.Run(delegate {
                var p=Process.Start(new ProcessStartInfo(@"bin\fc-agent.exe",args) {
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
                });
                if(!p.WaitForExit(7000)) { p.Kill(); throw new Exception("CLI timeout"); }
                var result=p.StandardOutput.ReadToEnd().Trim();
                Console.WriteLine(result);
                if(p.ExitCode!=expected) throw new Exception("Unexpected exit code "+p.ExitCode);
                return result;
            });
        }
        [STAThread] static int Main(string[] args) {
            SetProcessDpiAwarenessContext(new IntPtr(-4));
            if(args.Length>0) {
                var target=new Fixture {Text="FreeClicks fixture "+args[0], StartPosition=FormStartPosition.Manual, Location=new Point(30,30)};
                var panel=new Panel {Left=10,Top=10};
                var child=new Panel {Left=15,Top=15};
                panel.Controls.Add(child);
                target.Controls.Add(panel);
                child.MouseUp+=(s,e)=>target.Text+=" "+e.Button+e.X+","+e.Y;
                target.Shown+=delegate {
                    var cover=new Fixture {Text="Cover",Bounds=target.Bounds,StartPosition=FormStartPosition.Manual};
                    cover.Show(target);
                };
                Application.Run(target);
                return 0;
            }
            var id=Guid.NewGuid().ToString("N");
            Environment.SetEnvironmentVariable("FREECLICKS_TEST_PREFIX",id);
            using(var p=Process.Start(Application.ExecutablePath,id)) {
                try {
                    System.Threading.Thread.Sleep(600);
                    var d=new Dashboard();
                    int code=1;
                    d.Shown+=async delegate {
                        try {
                            await Task.Delay(350);
                            var picker=d.Controls.OfType<ComboBox>().Single();
                            picker.SelectedItem=picker.Items.Cast<object>().Single(t=>t.ToString().EndsWith(id));
                            d.Controls.OfType<Button>().Single(b=>b.Text=="Enable window").PerformClick();
                            string token=(await Run("list",0)).Split('\n')[1].Split('\t')[0];
                            if(!(await Run("controls "+token,0)).Contains("25\t25\t")) throw new Exception("Wrong control origin");
                            var before=GetForegroundWindow();
                            await Run("move "+token+" Beeber 36 37",0);
                            await Run("click "+token+" Geeber 36 37",0);
                            await Run("click "+token+" Beeber 40 41 right",0);
                            await Run("click "+token+" Geeber -1 0",1);
                            await Task.Delay(100);
                            if(!(await Run("list",0)).EndsWith("Left11,12 Right15,16")) throw new Exception("Wrong child events");
                            Console.WriteLine("Foreground unchanged: "+(before==GetForegroundWindow()));
                            d.Controls.OfType<Button>().Single(b=>b.Text=="Stop all").PerformClick();
                            await Run("click "+token+" Geeber 36 37",1);
                            code=0;
                        } catch(Exception e) { Console.WriteLine(e); }
                        d.Close();
                    };
                    Application.Run(d);
                    return code;
                } finally { if(!p.HasExited) p.Kill(); }
            }
        }
    }
}



