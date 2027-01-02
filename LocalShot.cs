using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32;

class LocalShot : Form {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,Keys key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
 static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LocalShot","folder.txt");
 string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"LocalShot");
 readonly ToolStripMenuItem copyOnSave=new ToolStripMenuItem("Сохранять в буфер");
 const string StartupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string StartupName="LocalShot";
 static readonly string StartupCommand="\""+Application.ExecutablePath+"\" --startup";
 readonly ToolStripMenuItem launchAtLogin=new ToolStripMenuItem("Запускать вместе с Windows");
 void ReadStartup(){
  try{
   using(RegistryKey key=Registry.CurrentUser.OpenSubKey(StartupKey)){
    string command=key==null?null:key.GetValue(StartupName) as string;
    launchAtLogin.Checked=String.Equals(command,StartupCommand,StringComparison.OrdinalIgnoreCase);
    launchAtLogin.Enabled=String.IsNullOrEmpty(command)||launchAtLogin.Checked;
    launchAtLogin.ToolTipText=launchAtLogin.Enabled?"":"Другая копия LocalShot уже добавлена в автозапуск.";
   }
  }catch(Exception ex){
   launchAtLogin.Enabled=false;
   launchAtLogin.ToolTipText="Не удалось прочитать настройку. "+ex.Message;
  }
 }
 void ToggleStartup(object sender,EventArgs args){
  try{
   using(RegistryKey key=Registry.CurrentUser.CreateSubKey(StartupKey)){
    string command=key.GetValue(StartupName) as string;
    if(String.Equals(command,StartupCommand,StringComparison.OrdinalIgnoreCase))
     key.DeleteValue(StartupName,false);
    else if(String.IsNullOrEmpty(command))
     key.SetValue(StartupName,StartupCommand,RegistryValueKind.String);
    else throw new InvalidOperationException("В автозапуске уже есть другая копия LocalShot.");
   }
  }catch(Exception ex){MessageBox.Show("Не удалось изменить автозапуск. "+ex.Message,"LocalShot",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  ReadStartup();
 }
 NotifyIcon tray=new NotifyIcon();
 delegate IntPtr KeyboardProc(int code, IntPtr message, IntPtr data);
 [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, KeyboardProc proc, IntPtr module, uint thread);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 KeyboardProc callback;
 IntPtr hook;
 bool pressed;
 IntPtr OnKeyboard(int code,IntPtr message,IntPtr data){
  if(code>=0 && Marshal.ReadInt32(data)==(int)Keys.PrintScreen){
   int msg=message.ToInt32();
   if(msg==0x100 || msg==0x104){
    if(pressed)return (IntPtr)1;
    if((GetAsyncKeyState(16)|GetAsyncKeyState(17)|GetAsyncKeyState(18)|GetAsyncKeyState(91)|GetAsyncKeyState(92))>=0){
     pressed=true;
     BeginInvoke((MethodInvoker)delegate{Grab(false);});
     return (IntPtr)1;
    }
   }else if(pressed && (msg==0x101 || msg==0x105)){
    pressed=false;return (IntPtr)1;
   }
  }
  return CallNextHookEx(hook,code,message,data);
 }
 bool busy;
 Bitmap shot;
 Rectangle area,initial,bar;
 Point start;
 int mode,drag,thick=3;
 Color ink=Color.Crimson;
 TextBox input=new TextBox();
 List<Mark> marks=new List<Mark>();
 List<Mark> redo=new List<Mark>();
 Mark active;
 class Mark {
  public int tool,w;
  public Color c;
  public List<Point> points=new List<Point>();
  public string text;
  public void Draw(Graphics g){
   Point a=points[0],b=points[points.Count-1];
   using(Pen p=new Pen(tool==5?Color.FromArgb(92,c):c,tool==5?w*5:w)){
    p.LineJoin=LineJoin.Round;
    if(tool==6){
     using(Font f=new Font("Segoe UI",14+w*2,FontStyle.Bold,GraphicsUnit.Pixel))
     using(Brush brush=new SolidBrush(c))g.DrawString(text,f,brush,a);
    }else if(tool==4)g.DrawRectangle(p,Box(a,b));
    else if(tool==2||tool==3){
     using(AdjustableArrowCap arrow=new AdjustableArrowCap(4,5)){
      if(tool==3)p.CustomEndCap=arrow;
      g.DrawLine(p,a,b);
     }
    }else if(points.Count>1)g.DrawLines(p,points.ToArray());
    else using(Brush dot=new SolidBrush(p.Color))g.FillEllipse(dot,a.X-p.Width/2,a.Y-p.Width/2,p.Width,p.Width);
   }
  }
 }
 static Rectangle Box(Point a,Point b){return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));}
 [STAThread] static void Main(string[] args){
  bool startup=Array.IndexOf(args,"--startup")>=0;
  bool first;
  using(Mutex mutex=new Mutex(true,@"Local\LocalShot_01",out first)){
   if(!first){if(!startup)MessageBox.Show("LocalShot уже запущен. Значок находится в трее.");return;}
   try{if(!SetProcessDpiAwarenessContext(new IntPtr(-4)))SetProcessDPIAware();}catch(EntryPointNotFoundException){SetProcessDPIAware();}
   Application.EnableVisualStyles();
   using(LocalShot app=new LocalShot(startup))Application.Run();
  }
 }
 LocalShot(bool startup){
  FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
  StartPosition=FormStartPosition.Manual; AutoScaleMode=AutoScaleMode.None;
  DoubleBuffered=true; KeyPreview=true; Text="LocalShot";
  Font=new Font("Segoe UI",9);
  tipDelay.Tick+=delegate{
   tipDelay.Stop();
   if(hover>=0&&down<0&&popup<0&&drag==0&&busy){tipVisible=true;Invalidate();}
  };
  input.Visible=false; input.Width=255;Controls.Add(input);
  try{if(File.Exists(config)&&Path.IsPathRooted(File.ReadAllText(config)))folder=File.ReadAllText(config);}catch{}
  ContextMenuStrip menu=new ContextMenuStrip();
  menu.ShowItemToolTips=true;
  var captureItem=new ToolStripMenuItem("Выделить область",null,delegate{Later(false);});
  menu.Items.Add(captureItem);
  menu.Items.Add("Весь экран",null,delegate{Later(true);});
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Открыть папку",null,delegate{
   try{Directory.CreateDirectory(folder);Process.Start("explorer.exe","\""+folder+"\"");}catch(Exception ex){Alert(ex.Message);}
  });
  menu.Items.Add("Выбрать папку…",null,delegate{
   using(FolderBrowserDialog d=new FolderBrowserDialog()){
    d.SelectedPath=folder;d.Description="Куда сохранять снимки";
    if(d.ShowDialog()==DialogResult.OK){
     folder=d.SelectedPath;
     try{Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllText(config,folder);}
     catch(Exception ex){Alert("Папка выбрана только до перезапуска. "+ex.Message);}
    }
   }
  });
  string copyConfig=Path.Combine(Path.GetDirectoryName(config),"clipboard.txt");
  copyOnSave.CheckOnClick=true;
  copyOnSave.Checked=true;
  try{if(File.Exists(copyConfig))copyOnSave.Checked=File.ReadAllText(copyConfig).Trim()!="0";}
  catch(Exception ex){MessageBox.Show("Не удалось прочитать настройку буфера. "+ex.Message,"LocalShot");}
  copyOnSave.Click+=delegate{
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(config));
    File.WriteAllText(copyConfig,copyOnSave.Checked?"1":"0");
   }catch(Exception ex){MessageBox.Show("Настройка действует только до перезапуска. "+ex.Message,"LocalShot");}
  };
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add(copyOnSave);
  launchAtLogin.Click+=ToggleStartup;
  menu.Items.Add(launchAtLogin);
  menu.Opening+=delegate{ReadStartup();};
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("Выход",null,delegate{End();Application.ExitThread();});
  tray.ContextMenuStrip=menu;Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.Icon=new Icon(Icon,SystemInformation.SmallIconSize);tray.Text="LocalShot";
  tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Later(false);};
  tray.Visible=true;
  bool print=RegisterHotKey(Handle,1,0x4000,Keys.PrintScreen);
  if(!print){
   callback=OnKeyboard;
   hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
   print=hook!=IntPtr.Zero;
  }
  bool alt=RegisterHotKey(Handle,2,0x4003,Keys.S);
  string key=print?"Print Screen":alt?"Ctrl+Alt+S":"значок в трее";
  tray.Text="LocalShot • "+key;
  if(print||alt)captureItem.ShortcutKeyDisplayString=key;
  if(!startup)tray.ShowBalloonTip(4000,"LocalShot","Снимок экрана — "+key,ToolTipIcon.Info);
 }
 protected override void Dispose(bool disposing){
  if(disposing){tipDelay.Dispose();if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}if(IsHandleCreated){UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);}tray.Dispose();if(shot!=null)shot.Dispose();}
  base.Dispose(disposing);
 }
 void Later(bool full){
  var timer=new System.Windows.Forms.Timer();timer.Interval=260;
  timer.Tick+=delegate{timer.Stop();timer.Dispose();Grab(full);};timer.Start();
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312){Grab(false);return;}base.WndProc(ref m);
 }
 void Alert(string s){MessageBox.Show(this,s,"LocalShot",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 void Grab(bool full){
  if(busy)return;busy=true;
  try{
   Rectangle r=SystemInformation.VirtualScreen;
   shot=new Bitmap(r.Width,r.Height,PixelFormat.Format24bppRgb);
   using(Graphics g=Graphics.FromImage(shot))g.CopyFromScreen(r.Location,Point.Empty,r.Size);
   Bounds=r;Show();Bounds=r;SetForegroundWindow(Handle);Activate();Focus();
   area=full?ClientRectangle:Rectangle.Empty;mode=drag=0;LayoutBar();Invalidate();
  }catch(Exception ex){End();MessageBox.Show(ex.Message,"LocalShot");}
 }
 void End(){
  Hide();input.Hide();marks.Clear();redo.Clear();active=null;drag=0;Capture=false;ResetButtons();
  area=bar=Rectangle.Empty;if(shot!=null){shot.Dispose();shot=null;}busy=false;
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;End();}base.OnFormClosing(e);
 }
 bool Selected{get{return area.Width>1&&area.Height>1;}}
 const int Swatch=7, Undo=8, Copy=9, SaveNow=10, CloseEditor=11, SaveAs=12, Redo=13, Weight=14;
 static readonly string[] names={
  "Выделение   0","Карандаш   1","Линия   2","Стрелка   3","Прямоугольник   4",
  "Маркер   5","Текст   6","Цвет","Отменить   Ctrl+Z","Копировать   Ctrl+C",
  "Сохранить   Ctrl+S","Закрыть   Esc","Сохранить как…   Ctrl+Shift+S","Повторить   Ctrl+Y","Толщина линии"
 };
 static readonly Color Accent=Color.FromArgb(66,79,222), Slate=Color.FromArgb(47,58,80),
                       Mist=Color.FromArgb(233,237,249), Edge=Color.FromArgb(219,225,237);
 static readonly Color[] colors={Color.Crimson,Color.DarkOrange,Color.Gold,Color.FromArgb(0,176,123),
                                 Color.DodgerBlue,Color.MediumSlateBlue,Color.FromArgb(27,33,51),Color.White};
 static readonly int[] widths={1,2,3,5,8,12,16,20};
 readonly Rectangle[] buttons=new Rectangle[names.Length];
 readonly Rectangle[] choices=new Rectangle[9];
 readonly System.Windows.Forms.Timer tipDelay=new System.Windows.Forms.Timer{Interval=370};
 int hover=-1, down=-1, popup=-1, option=-1, unit=36, padding=5, sectionGap=8;
 Rectangle tools,flyout,monitor;
 bool tipVisible;
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);

 int UnitFor(Point screenPoint){
  int dpi=96;
  try{
   uint dx,dy;
   if(GetDpiForMonitor(MonitorFromPoint(screenPoint,2),0,out dx,out dy)==0)dpi=(int)dx;
  }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
  return Math.Max(22,Math.Min((int)Math.Round(36*dpi/96.0),Math.Min(monitor.Width/13,monitor.Height/12)));
 }
 static int Limit(int v,int lo,int hi){return Math.Max(lo,Math.Min(hi,v));}
 int Scaled(int pixels){return Math.Max(1,(int)Math.Round(unit*pixels/36.0));}
 void ResetButtons(){
  tipDelay.Stop();tipVisible=false;
  hover=down=option=popup=-1;
  tools=bar=flyout=Rectangle.Empty;
  Array.Clear(buttons,0,buttons.Length);
 }
 void LayoutBar(){
  ResetButtons();
  if(!Selected||drag!=0)return;
  Point anchor=PointToScreen(new Point(area.Right-1,area.Bottom-1));
  monitor=RectangleToClient(Screen.FromPoint(anchor).Bounds);
  int u=unit=UnitFor(anchor), pad=padding=Scaled(5), gap=sectionGap=Scaled(8);
  int margin=Scaled(7), dist=Scaled(10);
  Rectangle safe=Rectangle.Inflate(monitor,-margin,-margin);
  int toolHeight=9*u+2*gap+2*pad, toolWidth=u+2*pad;
  int saveWidth=Scaled(125);
  int barWidth=u*5+saveWidth+2*pad+2*gap, barHeight=toolWidth;
  int barY=area.Bottom+dist;
  if(barY+barHeight>safe.Bottom)
   barY=area.Top-dist-barHeight>=safe.Top?area.Top-dist-barHeight:safe.Bottom-barHeight;
  barY=Limit(barY,safe.Top,safe.Bottom-barHeight);
  int toolX=area.Right+dist;
  if(toolX+toolWidth>safe.Right)
   toolX=area.Left-dist-toolWidth>=safe.Left?area.Left-dist-toolWidth:safe.Right-toolWidth;
  toolX=Limit(toolX,safe.Left,safe.Right-toolWidth);
  int toolY=Limit(area.Bottom-toolHeight,safe.Top,safe.Bottom-toolHeight);
  tools=new Rectangle(toolX,toolY,toolWidth,toolHeight);
  int barX=Limit(area.Right-barWidth,safe.Left,safe.Right-barWidth);
  bar=new Rectangle(barX,barY,barWidth,barHeight);
  if(Rectangle.Inflate(tools,gap,gap).IntersectsWith(bar)){
   if(tools.Left-gap-barWidth>=safe.Left)bar.X=tools.Left-gap-barWidth;
   else if(tools.Right+gap+barWidth<=safe.Right)bar.X=tools.Right+gap;
   else if(bar.Y>=safe.Top+toolHeight+gap)tools.Y=bar.Y-gap-toolHeight;
   else {tools.Y=safe.Top;bar.Y=safe.Bottom-barHeight;}
  }
  int y=tools.Top+pad;
  foreach(int i in new int[]{0,1,2,3,4,5,6,Weight,Swatch}){
   if(i==1||i==Weight)y+=gap;
   buttons[i]=new Rectangle(tools.Left+pad,y,u,u);y+=u;
  }
  int x=bar.Left+pad;
  foreach(int i in new int[]{Undo,Redo,Copy,SaveAs,SaveNow,CloseEditor}){
   if(i==Copy||i==CloseEditor)x+=gap;
   int w=i==SaveNow?saveWidth:u;
   buttons[i]=new Rectangle(x,bar.Top+pad,w,u);x+=w;
  }
 }
 bool EnabledButton(int i){
  return (i!=Undo||marks.Count>0)&&(i!=Redo||redo.Count>0);
 }
 void HoverButton(int i){
  if(i==hover)return;
  tipDelay.Stop();tipVisible=false;hover=i;
  if(i>=0&&down<0&&popup<0)tipDelay.Start();
  Invalidate();
 }
 void ToggleChoices(int i){
  tipDelay.Stop();tipVisible=false;option=-1;
  popup=popup==i?-1:i;
  flyout=Rectangle.Empty;
  if(popup<0)return;
  Rectangle b=buttons[i];
  int w=4*unit+2*padding,h=(i==Swatch?3:2)*unit+2*padding;
  int x=tools.Left-sectionGap-w;
  if(x<monitor.Left+padding)x=tools.Right+sectionGap;
  int y=Limit(b.Bottom-h+padding,monitor.Top+padding,monitor.Bottom-padding-h);
  flyout=new Rectangle(x,y,w,h);
  for(int n=0;n<8;n++)
   choices[n]=new Rectangle(x+padding+n%4*unit,y+padding+n/4*unit,unit,unit);
  choices[8]=i==Swatch?new Rectangle(x+padding,y+padding+2*unit,4*unit,unit):Rectangle.Empty;
 }
 void Pick(int i){
  int kind=popup;
  ToggleChoices(kind);
  if(i<0)return;
  if(kind==Weight)thick=widths[i];
  else if(i<8)ink=colors[i];
  else using(ColorDialog d=new ColorDialog()){
   d.Color=ink;d.FullOpen=true;
   if(d.ShowDialog(this)==DialogResult.OK)ink=d.Color;
  }
 }
 static GraphicsPath Round(RectangleF r,float radius){
  float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
  var p=new GraphicsPath();
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
  p.CloseFigure();return p;
 }
 static void Tile(Graphics g,RectangleF r,float radius,Color fill){
  using(var path=Round(r,radius))
  using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
 }
 static void Label(Graphics g,string text,Rectangle box,Color color,int size,bool bold){
  using(Font f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,text,f,box,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
 }
 void PanelBase(Graphics g,Rectangle r){
  int radius=Scaled(12);
  for(int n=4;n>=1;n--){
   Rectangle shadow=Rectangle.Inflate(r,Scaled(n),Scaled(n));
   shadow.Offset(0,Scaled(2));Tile(g,shadow,radius+Scaled(n),Color.FromArgb(12,13,21,46));
  }
  Tile(g,r,radius,Color.FromArgb(252,253,255));
  using(var path=Round(r,radius))
  using(var pen=new Pen(Edge))g.DrawPath(pen,path);
 }
 void DrawChoices(Graphics g){
  PanelBase(g,flyout);
  for(int i=0;i<8;i++){
   Rectangle box=choices[i];
   bool current=popup==Swatch?colors[i].ToArgb()==ink.ToArgb():widths[i]==thick;
   if(i==option||current)Tile(g,Rectangle.Inflate(box,-1,-1),Scaled(8),current?Color.FromArgb(220,227,255):Mist);
   int d=Scaled(popup==Swatch?21:Math.Max(2,widths[i]));
   Rectangle dot=new Rectangle(box.X+(unit-d)/2,box.Y+(unit-d)/2,d,d);
   using(Brush b=new SolidBrush(popup==Swatch?colors[i]:Slate))g.FillEllipse(b,dot);
   if(popup==Swatch&&i==7)g.DrawEllipse(Pens.Silver,dot);
   if(current)using(Pen ring=new Pen(Accent,Scaled(2)))g.DrawEllipse(ring,Rectangle.Inflate(box,-Scaled(4),-Scaled(4)));
  }
  if(popup==Swatch){
   if(option==8)Tile(g,choices[8],Scaled(7),Mist);
   Label(g,"Другой цвет…",choices[8],Accent,Scaled(13),true);
  }
 }
 void DrawButton(Graphics g,int i){
  Rectangle r=buttons[i];
  bool selected=i==mode||i==popup,primary=i==SaveNow,enabled=EnabledButton(i);
  bool hot=i==hover&&enabled,pushed=hot&&down==i;
  Color fg=!enabled?Color.FromArgb(175,184,201):i==CloseEditor?Color.FromArgb(204,57,75):Slate;
  Color bg=Color.Transparent;
  if(primary||selected){
   bg=pushed?Color.FromArgb(39,47,163):hot?Color.FromArgb(55,63,203):Accent;
   fg=Color.White;
  }else if(hot){
   bg=i==CloseEditor?Color.FromArgb(255,228,231):pushed?Color.FromArgb(211,219,245):Mist;
   if(i!=CloseEditor)fg=Accent;
  }
  if(bg.A!=0)Tile(g,Rectangle.Inflate(r,-Scaled(1),-Scaled(1)),Scaled(8),bg);
  if(pushed)r.Offset(0,Scaled(1));
  var state=g.Save();
  g.TranslateTransform(r.X,r.Y);g.ScaleTransform(unit/36f,unit/36f);
  using(Pen p=new Pen(fg,1.95f)){
   p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   switch(i){
    case 0:
     for(int j=0;j<4;j++){
      g.DrawLine(p,9,15,9,9);g.DrawLine(p,9,9,15,9);
      g.TranslateTransform(36,0);g.RotateTransform(90);
     }
     g.FillEllipse(Brushes.White,16,16,4,4);break;
    case 1:
     g.DrawPolygon(p,new Point[]{new Point(9,27),new Point(10,21),new Point(22,9),new Point(27,14),new Point(15,26)});
     g.DrawLine(p,19,12,24,17);break;
    case 2:
     g.DrawLine(p,12,24,24,12);
     g.DrawEllipse(p,8,23,5,5);g.DrawEllipse(p,23,8,5,5);break;
    case 3:
     p.Width=2.3f;g.DrawLine(p,10,26,26,10);g.DrawLine(p,15,10,26,10);g.DrawLine(p,26,10,26,21);break;
    case 4:
     using(var path=Round(new RectangleF(8.5f,11,19,14),2))g.DrawPath(p,path);break;
    case 5:
     Tile(g,new RectangleF(8,25,20,3),1.5f,Color.FromArgb(255,195,36));
     g.DrawPolygon(p,new Point[]{new Point(10,18),new Point(21,7),new Point(28,14),new Point(17,25)});
     g.DrawLine(p,12,20,9,23);g.DrawLine(p,15,23,13,25);g.DrawLine(p,14,14,21,21);break;
    case 6:
     p.Width=2.3f;g.DrawLine(p,10,10,26,10);g.DrawLine(p,18,10,18,26);
     g.DrawLine(p,14,26,22,26);g.DrawLine(p,10,10,10,14);g.DrawLine(p,26,10,26,14);break;
    case Swatch:
     using(Brush b=new SolidBrush(ink))g.FillEllipse(b,8,8,20,20);
     using(Pen outline=new Pen(Color.FromArgb(110,147,158,177),1))g.DrawEllipse(outline,8,8,20,20);
     break;
    case Weight:
     p.Width=Math.Min(10,thick);
     g.DrawLine(p,12,11,24,11);break;
    case Redo:
    case Undo:
     if(i==Redo){g.TranslateTransform(36,0);g.ScaleTransform(-1,1);}
     g.DrawLine(p,9,15,15,9);g.DrawLine(p,9,15,15,21);
     g.DrawLine(p,9,15,19,15);g.DrawBezier(p,19,15,25,15,27,19,27,25);break;
    case Copy:
     using(var path=Round(new RectangleF(14,14,13,14),2))g.DrawPath(p,path);
     g.DrawLines(p,new Point[]{new Point(10,22),new Point(8,22),new Point(8,8),new Point(21,8),new Point(21,10)});break;
    case SaveNow:
     g.TranslateTransform(2,0);
     g.DrawLine(p,18,9,18,21);g.DrawLine(p,13,16,18,21);g.DrawLine(p,23,16,18,21);
     g.DrawLines(p,new Point[]{new Point(9,22),new Point(9,26),new Point(27,26),new Point(27,22)});break;
    case CloseEditor:
     p.Width=2.2f;g.DrawLine(p,11,11,25,25);g.DrawLine(p,11,25,25,11);break;
    case SaveAs:
     g.DrawLines(p,new Point[]{new Point(9,15),new Point(9,11),new Point(15,11),new Point(18,14),new Point(26,14),new Point(26,17)});
     g.DrawPolygon(p,new Point[]{new Point(7,17),new Point(29,17),new Point(26,26),new Point(10,26)});break;
   }
  }
  g.Restore(state);
  if(primary)Label(g,"Сохранить",new Rectangle(r.X+unit,r.Y,r.Width-unit-Scaled(8),unit),fg,Scaled(13),true);
  if(i==Weight)Label(g,thick+" px",new Rectangle(r.X,r.Y+Scaled(15),unit,Scaled(18)),fg,Scaled(11),true);
 }
 void DrawTip(Graphics g){
  string label=names[hover];
  if(hover==Weight)label+="   ·   Колесо мыши";
  int sz=Scaled(12),gap=Scaled(8);
  Size measure;
  using(var f=new Font("Segoe UI",sz,GraphicsUnit.Pixel))measure=TextRenderer.MeasureText(label,f);
  int w=measure.Width+Scaled(14),h=Math.Max(Scaled(27),measure.Height+Scaled(8));
  Rectangle r=buttons[hover];
  int x=r.Left+(r.Width-w)/2,y=bar.Top-h-gap;
  if(tools.Contains(r)){
   x=tools.Left-w-gap;
   if(x<monitor.Left+gap)x=tools.Right+gap;
   y=r.Top+(r.Height-h)/2;
  }else if(y<monitor.Top+gap)y=bar.Bottom+gap;
  var tip=new Rectangle(Limit(x,monitor.Left+gap,monitor.Right-gap-w),Limit(y,monitor.Top+gap,monitor.Bottom-gap-h),w,h);
  Tile(g,tip,Scaled(7),Color.FromArgb(247,24,30,50));
  Label(g,label,tip,Color.White,sz,false);
 }
 void DrawOverlay(Graphics g){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  int knob=Scaled(4);
  using(var p=new Pen(Color.FromArgb(92,155,255),Math.Max(1,Scaled(1)))){
   g.DrawRectangle(p,area.X-1,area.Y-1,area.Width+1,area.Height+1);
   foreach(int x in new int[]{area.Left,area.Left+area.Width/2,area.Right})
    foreach(int y in new int[]{area.Top,area.Top+area.Height/2,area.Bottom}){
     if(x==area.Left+area.Width/2&&y==area.Top+area.Height/2)continue;
     g.FillEllipse(Brushes.White,x-knob,y-knob,2*knob,2*knob);
     g.DrawEllipse(p,x-knob,y-knob,2*knob,2*knob);
    }
  }
  string dimensions=area.Width+" × "+area.Height;
  if(mode>0)dimensions+="   ·   "+thick+" px";
  int bw=Scaled(mode>0?172:114),bh=Scaled(25);
  Rectangle badge=new Rectangle(Limit(area.Left,5,Width-bw-5),area.Top>=bh+9?area.Top-bh-8:area.Top+8,bw,bh);
  badge.Y=Limit(badge.Y,5,Height-bh-5);
  if(!badge.IntersectsWith(tools)&&!badge.IntersectsWith(bar)){
   Tile(g,badge,Scaled(7),Color.FromArgb(239,29,36,55));
   Label(g,dimensions,badge,Color.White,Scaled(12),true);
  }
  if(tools.IsEmpty)return;
  PanelBase(g,tools);PanelBase(g,bar);
  using(var pen=new Pen(Edge)){
   foreach(int i in new int[]{1,Weight}){
    int y=buttons[i].Top-sectionGap/2;
    g.DrawLine(pen,tools.Left+padding*2,y,tools.Right-padding*2,y);
   }
   foreach(int i in new int[]{Copy,CloseEditor}){
    int x=buttons[i].Left-sectionGap/2;
    g.DrawLine(pen,x,bar.Top+padding*2,x,bar.Bottom-padding*2);
   }
  }
  for(int i=0;i<buttons.Length;i++)DrawButton(g,i);
  if(popup>=0)DrawChoices(g);
  else if(hover>=0&&tipVisible)DrawTip(g);
 }
 void Render(Graphics g){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  foreach(Mark mark in marks)mark.Draw(g);
  if(active!=null&&active.tool!=6)active.Draw(g);
 }
 protected override void OnPaint(PaintEventArgs e){
  if(shot==null)return;
  Graphics g=e.Graphics;g.DrawImageUnscaled(shot,0,0);
  using(Brush shade=new SolidBrush(Color.FromArgb(115,0,0,0))){
   var state=g.Save();if(Selected)g.ExcludeClip(area);g.FillRectangle(shade,ClientRectangle);g.Restore(state);
  }
  if(!Selected){
   if(drag==0)TextRenderer.DrawText(g,"Выделите область мышью    •    Ctrl+A  весь экран    •    Esc  отмена",Font,RectangleToClient(Screen.FromPoint(Control.MousePosition).Bounds),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   return;
  }
  var saved=g.Save();g.SetClip(area);Render(g);g.Restore(saved);
  DrawOverlay(g);
 }
 int Hit(Point p){
  if(!Selected||!Rectangle.Inflate(area,6,6).Contains(p))return 0;
  int n=Math.Abs(area.Left-p.X)<=5?1:Math.Abs(area.Right-p.X)<=5?2:0;
  n|=Math.Abs(area.Top-p.Y)<=5?4:Math.Abs(area.Bottom-p.Y)<=5?8:0;
  return n==0?16:n;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button==MouseButtons.Right){
   if(popup>=0){ToggleChoices(popup);Invalidate();}else End();
   return;
  }
  if(e.Button!=MouseButtons.Left||drag!=0)return;
  Commit();Focus();
  if(popup>=0){
   if(flyout.Contains(e.Location)){
    int index=Array.FindIndex(choices,delegate(Rectangle r){return r.Contains(e.Location);});
    if(index>=0)Pick(index);
    Invalidate();return;
   }
   bool anchor=buttons[popup].Contains(e.Location);
   ToggleChoices(popup);Invalidate();
   if(anchor||(!bar.Contains(e.Location)&&!tools.Contains(e.Location)))return;
  }
  if(bar.Contains(e.Location)||tools.Contains(e.Location)){
   int index=Array.FindIndex(buttons,delegate(Rectangle r){return r.Contains(e.Location);});
   if(index>=0&&EnabledButton(index)){
    down=index;Capture=true;HoverButton(index);tipDelay.Stop();tipVisible=false;Invalidate();
   }
   return;
  }
  start=e.Location;initial=area;int h=Hit(start);
  if(mode!=0&&area.Contains(start)){
   active=new Mark{tool=mode,w=thick,c=ink};active.points.Add(start);
   if(mode==6){
    input.Location=new Point(Math.Min(start.X,Width-input.Width),Math.Min(start.Y,Height-input.Height));
    input.Text="";input.Show();input.Focus();return;
   }
   drag=32;
  }else if(h!=0)drag=h;
  else{drag=64;area=Rectangle.Empty;marks.Clear();redo.Clear();mode=0;}
  Capture=true;LayoutBar();Invalidate();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  Point p=new Point(Math.Max(0,Math.Min(Width,e.X)),Math.Max(0,Math.Min(Height,e.Y)));
  if(drag==0){
   int h=Hit(p);
   if(popup>=0){
    int choice=Array.FindIndex(choices,delegate(Rectangle r){return r.Contains(p);});
    if(option!=choice){option=choice;Invalidate();}
    if(flyout.Contains(p)){
     HoverButton(-1);Cursor=choice>=0?Cursors.Hand:Cursors.Default;return;
    }
   }
   int over=Array.FindIndex(buttons,delegate(Rectangle r){return r.Contains(p);});
   HoverButton(over);
   if(over>=0)Cursor=EnabledButton(over)?Cursors.Hand:Cursors.Default;
   else if(popup>=0||bar.Contains(p)||tools.Contains(p)||down>=0)Cursor=Cursors.Default;
   else if(area.Contains(p)&&mode!=0)Cursor=mode==6?Cursors.IBeam:Cursors.Cross;
   else Cursor=h==16?Cursors.SizeAll:h==1||h==2?Cursors.SizeWE:h==4||h==8?Cursors.SizeNS:h==5||h==10?Cursors.SizeNWSE:h==6||h==9?Cursors.SizeNESW:Cursors.Cross;
   return;
  }
  if(drag==64)area=Box(start,p);
  else if(drag==32){if(active.points[active.points.Count-1]!=p)active.points.Add(p);}
  else if(drag==16){
   area.Location=new Point(Math.Max(0,Math.Min(Width-area.Width,initial.X+p.X-start.X)),Math.Max(0,Math.Min(Height-area.Height,initial.Y+p.Y-start.Y)));
  }else area=Box(new Point((drag&1)!=0?p.X:initial.Left,(drag&4)!=0?p.Y:initial.Top),
                 new Point((drag&2)!=0?p.X:initial.Right,(drag&8)!=0?p.Y:initial.Bottom));
  Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(down>=0){
   int i=down;down=-1;Capture=false;
   if(buttons[i].Contains(e.Location)&&EnabledButton(i))ActionAt(i);
   Invalidate();return;
  }
  if(drag==0)return;
  OnMouseMove(e);drag=0;Capture=false;Commit();LayoutBar();Invalidate();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  if(!Capture&&down>=0){down=-1;Invalidate();}
  base.OnMouseCaptureChanged(e);
 }
 protected override void OnMouseLeave(EventArgs e){
  HoverButton(-1);base.OnMouseLeave(e);
 }
 void Commit(){
  if(active==null)return;
  if(active.tool==6){active.text=input.Text;input.Hide();}
  if(active.tool!=6||!String.IsNullOrWhiteSpace(active.text)){marks.Add(active);redo.Clear();}
  active=null;Invalidate();
 }
 void ActionAt(int i){
  if(i<=6)mode=i;
  else if(i==Swatch||i==Weight)ToggleChoices(i);
  else if(i==Undo&&marks.Count>0){redo.Add(marks[marks.Count-1]);marks.RemoveAt(marks.Count-1);}
  else if(i==Redo&&redo.Count>0){marks.Add(redo[redo.Count-1]);redo.RemoveAt(redo.Count-1);}
  else if(i==Copy||i==SaveNow||i==SaveAs)Export(i!=Copy,i==SaveAs);
  else if(i==CloseEditor)End();
  Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){thick=Math.Max(1,Math.Min(20,thick+Math.Sign(e.Delta)));Invalidate();}
 protected override bool ProcessCmdKey(ref Message msg,Keys k){
  if(popup>=0){
   ToggleChoices(popup);Invalidate();
   if(k==Keys.Escape)return true;
  }
  if(k==Keys.Escape){if(input.Visible){input.Hide();active=null;Focus();}else End();return true;}
  if(drag!=0||down>=0)return true;
  if(input.Visible){
   if(k==Keys.Enter){Commit();Focus();return true;}
   if(k!=(Keys.Control|Keys.S)&&k!=(Keys.Control|Keys.Shift|Keys.S))return base.ProcessCmdKey(ref msg,k);
   Commit();
  }
  if(k==(Keys.Control|Keys.A)){area=ClientRectangle;LayoutBar();Invalidate();return true;}
  if(!Selected)return base.ProcessCmdKey(ref msg,k);
  if(k==(Keys.Control|Keys.S))Export(true,false);
  else if(k==(Keys.Control|Keys.Shift|Keys.S))Export(true,true);
  else if(k==(Keys.Control|Keys.C)||k==Keys.Enter)Export(false,false);
  else if(k==(Keys.Control|Keys.Z))ActionAt(Undo);
  else if(k==(Keys.Control|Keys.Y))ActionAt(Redo);
  else if(k>=Keys.D0&&k<=Keys.D6)ActionAt((int)k-(int)Keys.D0);
  else return base.ProcessCmdKey(ref msg,k);
  return true;
 }
 string NextName(){
  long max=0;
  if(Directory.Exists(folder))foreach(string file in Directory.EnumerateFiles(folder,"screenshot_*")){
   string ext=Path.GetExtension(file).ToLowerInvariant();
   if(ext!=".png"&&ext!=".jpg"&&ext!=".bmp"&&ext!=".jpeg")continue;
   string stem=Path.GetFileNameWithoutExtension(file);
   long n;
   if(stem.Length>11&&long.TryParse(stem.Substring(11),out n)&&n>max&&n<long.MaxValue)max=n;
  }
  return "screenshot_"+(max+1)+".png";
 }
 void Export(bool save,bool ask){
  string path=null;
  try{
   using(Bitmap result=shot.Clone(area,PixelFormat.Format24bppRgb)){
    using(Graphics g=Graphics.FromImage(result)){g.TranslateTransform(-area.X,-area.Y);Render(g);}
    if(save){
     string name=NextName();
     ImageFormat fmt=ImageFormat.Png;
     string target=Path.Combine(folder,name);
     if(ask){
      using(SaveFileDialog d=new SaveFileDialog()){
       d.Filter="PNG|*.png|JPEG|*.jpg|Bitmap|*.bmp";d.InitialDirectory=folder;
       d.FileName=Path.GetFileNameWithoutExtension(name);d.AddExtension=true;
       if(d.ShowDialog(this)!=DialogResult.OK)return;
       target=d.FileName;fmt=d.FilterIndex==2?ImageFormat.Jpeg:d.FilterIndex==3?ImageFormat.Bmp:ImageFormat.Png;
      }
     }else Directory.CreateDirectory(folder);
     using(MemoryStream data=new MemoryStream()){
      result.Save(data,fmt);
      using(FileStream file=new FileStream(target,ask?FileMode.Create:FileMode.CreateNew,FileAccess.Write))data.WriteTo(file);
     }
     path=target;
    }
    if(!save||copyOnSave.Checked)Clipboard.SetDataObject(new DataObject(DataFormats.Bitmap,result),true,12,75);
   }
   End();
  }catch(Exception ex){
   Alert((path==null?(save?"Не удалось сохранить снимок. ":"Не удалось скопировать снимок. "):"Файл сохранён в "+path+"\nБуфер недоступен. Повторите Ctrl+C.\n")+ex.Message);
  }
 }
}
