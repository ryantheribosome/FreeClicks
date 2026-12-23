using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Linq;

namespace FreeClicks {
    internal class Dashboard : Form {
        delegate bool Visitor(IntPtr h, IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visitor action, IntPtr arg);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder title,int count);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rectangle r);
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Visitor action, IntPtr arg);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rectangle r);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point p);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int size);
        static string ControlsFor(Target target) {
            var rows=new StringBuilder("X\tY\tWIDTH\tHEIGHT\tCLASS");
            var bounds=target.Bounds;
            EnumChildWindows(target.Handle,delegate(IntPtr child,IntPtr unused) {
                Rectangle edges;
                if(!IsWindowVisible(child) || !IsWindowEnabled(child) || !GetWindowRect(child,out edges)) return true;
                Point origin=edges.Location;
                Point end=new Point(edges.Width,edges.Height); // RECT stores right and bottom
                if(!ScreenToClient(target.Handle,ref origin) || !ScreenToClient(target.Handle,ref end)) return true;
                var box=Rectangle.Intersect(bounds,Rectangle.FromLTRB(origin.X,origin.Y,end.X,end.Y));
                if(box.Width>0 && box.Height>0) {
                    var name=new StringBuilder(128);
                    GetClassName(child,name,name.Capacity);
                    rows.AppendFormat("\n{0}\t{1}\t{2}\t{3}\t{4}",box.X,box.Y,box.Width,box.Height,name);
                }
                return rows.Length<65536;
            },IntPtr.Zero);
            return rows.ToString();
        }
        class Target {
            public IntPtr Handle;
            public uint ProcessId;
            public string Id = Guid.NewGuid().ToString("N").Substring(0,10);
            public override string ToString() {
                var title = new StringBuilder(256);
                GetWindowText(Handle,title,256);
                return title.ToString().Replace('\t',' ').Replace('\n',' ').Replace('\r',' ');
            }
            public bool Available() {
                uint pid;
                GetWindowThreadProcessId(Handle,out pid);
                return pid == ProcessId && IsWindowVisible(Handle) && !IsIconic(Handle);
            }
            public Rectangle Bounds {
                get { Rectangle r; GetClientRect(Handle,out r); return r; }
            }
            public string Info {
                get { var r = Bounds; return Id+"\t"+r.Width+" x "+r.Height+"\t"+this; }
            }
        }
        readonly ComboBox picker = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList };
        readonly ListBox enabled = new ListBox();
        readonly ListBox history = new ListBox();
        readonly Dictionary<string,Marker> markers = new Dictionary<string,Marker>();
        readonly int own = Process.GetCurrentProcess().Id;
        T Put<T>(T control,int x,int y,int w,int h) where T:Control {
            control.SetBounds(x,y,w,h);
            Controls.Add(control);
            return control;
        }
        void ActionButton(string title,int x,int y,int width,EventHandler action,Color color) {
            var b = Put(new Button {Text=title,FlatStyle=FlatStyle.Flat,BackColor=color,ForeColor=Color.White},x,y,width,34);
            b.FlatAppearance.BorderSize=0;
            b.Click += action;
        }
        void RefreshWindows() {
            picker.Items.Clear();
            EnumWindows(delegate(IntPtr h,IntPtr unused) {
                uint pid;
                GetWindowThreadProcessId(h,out pid);
                var target = new Target { Handle=h, ProcessId=pid };
                if(pid!=own && target.Available() && target.ToString().Length>0 && target.Bounds.Width>0) picker.Items.Add(target);
                return true;
            },IntPtr.Zero);
            if(picker.Items.Count>0) picker.SelectedIndex=0;
        }
        internal Dashboard() {
            Text="FreeClicks";
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            Font=new Font("Segoe UI",10);
            BackColor=Color.FromArgb(244,247,249);
            ForeColor=Color.FromArgb(22,42,55);
            ClientSize=new Size(740,500);
            FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;
            var green=Color.FromArgb(0,117,92);
            Put(new Label {Text="FreeClicks",Font=new Font("Segoe UI",20,FontStyle.Bold)},24,16,360,44);
            Put(new Label {Text="Agents running as you can click anywhere in an enabled window. Only enable trusted targets."},26,66,698,30);
            Put(picker,28,106,446,34);
            ActionButton("Refresh",484,103,90,delegate { RefreshWindows(); },ForeColor);
            ActionButton("Enable window",584,103,128,delegate {
                var t=picker.SelectedItem as Target;
                if(t==null || !t.Available()) { RefreshWindows(); return; }
                if(!enabled.Items.Cast<Target>().Any(a=>a.Handle==t.Handle)) enabled.Items.Add(t);
                enabled.SelectedItem=t;
            },green);
            Put(new Label { Text="ENABLED WINDOWS", ForeColor=green },26,162,300,24);
            Put(enabled,28,189,684,105);
            ActionButton("Remove selected",423,295,146,delegate { if(enabled.SelectedIndex>=0) enabled.Items.RemoveAt(enabled.SelectedIndex); ClearMarkers(); },ForeColor);
            ActionButton("Stop all",580,295,132,delegate { enabled.Items.Clear(); ClearMarkers(); },Color.FromArgb(176,54,61));
            Put(new Label {Text="RECENT ACTIVITY",ForeColor=green},26,348,300,24);
            Put(history,28,375,684,103);
            history.Items.Add("Ready   /   Run fc-agent list to get enabled window IDs and client sizes.");
            Shown += delegate {
                RefreshWindows();
                new System.Threading.Thread(delegate() {
                    Bridge.Serve(s=>(string)Invoke(new Func<string,string>(Dispatch),s));
                }) { IsBackground=true }.Start();
            };
            FormClosing += delegate { ClearMarkers(); };
        }
        void ClearMarkers() {
            foreach(var marker in markers.Values) marker.Dispose();
            markers.Clear();
        }
        string Dispatch(string command) {
            try {
                var targets=enabled.Items.Cast<Target>().Where(t=>t.Available()).ToList();
                if(command=="list") return "ID\tCLIENT PX\tTITLE\n"+String.Join("\n",targets.Select(t=>t.Info));
                var a=command.Split(' ');
                if(a.Length==2 && a[0]=="controls") {
                    var window=targets.Find(t=>t.Id==a[1]);
                    return window==null ? "ERROR Window unavailable or disabled" : ControlsFor(window);
                }
                bool click=a[0]=="click";
                if ((!click && a[0]!="move") || (a.Length!=5 && !(click && a.Length==6))) return "ERROR See fc-agent --help";
                var target=targets.Find(t=>t.Id==a[1]);
                if(target==null) return "ERROR Window unavailable or disabled";
                int x,y;
                if(!Regex.IsMatch(a[2],@"\A[A-Za-z0-9_-]{1,16}\z") || !int.TryParse(a[3],out x) || !int.TryParse(a[4],out y) || !target.Bounds.Contains(x,y)) return "ERROR Invalid agent or point";
                string button=a.Length==6?a[5]:"left";
                if(button!="left" && button!="right") return "ERROR Expected left or right";
                string result=click ? Engine.Click(target.Handle,x,y,button) : "marker only";
                foreach(var key in markers.Keys.Where(k=>markers[k].IsDisposed).ToArray()) markers.Remove(key);
                if(markers.ContainsKey(a[2])) markers[a[2]].Dispose();
                markers[a[2]]=new Marker(target.Handle,new Point(x,y),a[2],click);
                history.Items.Insert(0,DateTime.Now.ToLongTimeString()+"   /   "+a[2]+"   "+(click?button+" click":"move")+"   ("+x+", "+y+")   /   "+target);
                if(history.Items.Count>100) history.Items.RemoveAt(100);
                return "OK "+result;
            } catch(Exception e) { return "ERROR "+e.Message; }
        }
        [STAThread] static void Main() {
            bool first;
            using(var mutex=new System.Threading.Mutex(true,@"Local\FreeClicks-v1",out first)) {
                if(!first) return;
                SetProcessDpiAwarenessContext(new IntPtr(-4));
                Application.EnableVisualStyles();
                Application.Run(new Dashboard());
            }
        }
    }
}

