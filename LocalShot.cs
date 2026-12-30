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

class LocalShot : Form {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,Keys key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
 static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LocalShot","folder.txt");
 string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"LocalShot");
 readonly ToolStripMenuItem copyOnSave=new ToolStripMenuItem("Сохранять в буфер");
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
 string[] names={"Выделение (0)","Карандаш (1)","Линия (2)","Стрелка (3)","Прямоугольник (4)","Маркер (5)","Текст (6)","Цвет","Отменить (Ctrl+Z)","Копировать (Ctrl+C)","Сохранить (Ctrl+S)","Закрыть (Esc)","Сохранить как… (Ctrl+Shift+S)"};
 List<Rectangle> buttons=new List<Rectangle>();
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
 [STAThread] static void Main(){
  bool first;
  using(Mutex mutex=new Mutex(true,@"Local\LocalShot_01",out first)){
   if(!first){MessageBox.Show("LocalShot уже запущен. Значок находится в трее.");return;}
   try{if(!SetProcessDpiAwarenessContext(new IntPtr(-4)))SetProcessDPIAware();}catch(EntryPointNotFoundException){SetProcessDPIAware();}
   Application.EnableVisualStyles();
   using(LocalShot app=new LocalShot())Application.Run();
  }
 }
 LocalShot(){
  FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
  StartPosition=FormStartPosition.Manual; AutoScaleMode=AutoScaleMode.None;
  DoubleBuffered=true; KeyPreview=true; Text="LocalShot";
  Font=new Font("Segoe UI",9);
  input.Visible=false; input.Width=255;Controls.Add(input);
  try{if(File.Exists(config)&&Path.IsPathRooted(File.ReadAllText(config)))folder=File.ReadAllText(config);}catch{}
  ContextMenuStrip menu=new ContextMenuStrip();
  menu.Items.Add("Выделить область",null,delegate{Later(false);});
  menu.Items.Add("Весь экран",null,delegate{Later(true);});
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
  menu.Items.Add(copyOnSave);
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
  tray.ShowBalloonTip(4000,"LocalShot","Снимок экрана — "+key,ToolTipIcon.Info);
 }
 protected override void Dispose(bool disposing){
  if(disposing){if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}if(IsHandleCreated){UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);}tray.Dispose();if(shot!=null)shot.Dispose();}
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
  Hide();input.Hide();marks.Clear();redo.Clear();active=null;buttons.Clear();
  area=bar=Rectangle.Empty;if(shot!=null){shot.Dispose();shot=null;}busy=false;
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;End();}base.OnFormClosing(e);
 }
 bool Selected{get{return area.Width>1&&area.Height>1;}}
 int hover=-1;
 Rectangle tools;
 int unit;
 void LayoutBar(){
  hover=-1;buttons.Clear();tools=bar=Rectangle.Empty;if(!Selected||drag!=0)return;
  Rectangle m=RectangleToClient(Screen.FromPoint(PointToScreen(new Point(area.Right-1,area.Bottom-1))).Bounds);
  using(Graphics g=CreateGraphics())unit=Math.Max(28,(int)(30*g.DpiX/96));
  unit=Math.Min(unit,(m.Height-36)/10);
  int u=unit;
  int bottom=Math.Min(area.Bottom+9,m.Bottom-u-6);
  int right=Math.Min(area.Right,m.Right-6);
  int x=area.Right+9;
  if(x+u>m.Right-5)x=area.Left-u-9>=m.Left+5?area.Left-u-9:m.Right-u-6;
  int y=Math.Max(m.Top+6,bottom-9*u-9);
  tools=new Rectangle(x,y,u,9*u);
  bar=new Rectangle(Math.Max(m.Left+6,right-4*u),bottom,4*u,u);
  if(Rectangle.Inflate(tools,6,6).IntersectsWith(bar)){
   if(x-4*u-9>=m.Left+5)bar.X=x-4*u-9;
   else bar.X=x+u+9;
  }
  for(int i=0;i<9;i++)buttons.Add(new Rectangle(x,y+i*u,u,u));
  foreach(int j in new int[]{0,2,3,1})buttons.Add(new Rectangle(bar.X+j*u,bar.Y,u,u));
 }
 void PanelBase(Graphics g, Rectangle r){
  r.Inflate(3,3);
  using(Brush b=new SolidBrush(Color.FromArgb(65,0,0,0)))g.FillRectangle(b,r.X+1,r.Y+2,r.Width,r.Height);
  g.FillRectangle(Brushes.WhiteSmoke,r);g.DrawRectangle(Pens.Silver,r);
 }
 void DrawButton(Graphics g,int i){
  Rectangle r=buttons[i];
  bool selected=i==mode;
  if(selected||i==hover){
   using(Brush b=new SolidBrush(i==11?Color.MistyRose:selected?Color.FromArgb(202,226,255):Color.FromArgb(222,236,250)))g.FillRectangle(b,r);
   g.DrawRectangle(i==11?Pens.Salmon:Pens.LightSteelBlue,r.X,r.Y,r.Width-1,r.Height-1);
  }
  var state=g.Save();g.TranslateTransform(r.X,r.Y);g.ScaleTransform(unit/30f,unit/30f);
  Color c=i==11?Color.Firebrick:i==8&&marks.Count==0?Color.Silver:selected||i==10?Color.FromArgb(26,100,192):Color.FromArgb(56,65,78);
  using(Pen p=new Pen(c,2)){
   p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   switch(i){
    case 0:p.DashStyle=DashStyle.Dot;g.DrawRectangle(p,6,7,18,16);break;
    case 1:g.DrawPolygon(p,new Point[]{new Point(6,24),new Point(8,18),new Point(20,6),new Point(24,10),new Point(12,22)});g.DrawLine(p,17,9,21,13);break;
    case 2:g.DrawLine(p,7,23,23,7);break;
    case 3:g.DrawLine(p,7,23,23,7);g.DrawLine(p,13,7,23,7);g.DrawLine(p,23,7,23,17);break;
    case 4:g.DrawRectangle(p,6,8,18,14);break;
    case 5:g.FillRectangle(Brushes.Gold,5,21,19,4);g.DrawPolygon(p,new Point[]{new Point(8,17),new Point(19,6),new Point(24,11),new Point(13,22),new Point(8,22)});g.DrawLine(p,11,14,16,19);break;
    case 6:g.DrawLine(p,7,7,23,7);g.DrawLine(p,15,7,15,23);g.DrawLine(p,11,23,19,23);g.DrawLine(p,7,7,7,10);g.DrawLine(p,23,7,23,10);break;
    case 7:using(Brush b=new SolidBrush(ink))g.FillRectangle(b,6,6,18,18);g.DrawRectangle(Pens.Gray,6,6,18,18);break;
    case 8:g.DrawBezier(p,23,22,24,11,17,11,7,11);g.DrawLine(p,7,11,12,6);g.DrawLine(p,7,11,12,16);break;
    case 9:g.DrawRectangle(p,6,5,12,14);g.FillRectangle(Brushes.White,11,10,12,14);g.DrawRectangle(p,11,10,12,14);break;
    case 10:g.DrawRectangle(p,6,6,18,18);g.DrawRectangle(p,10,6,9,6);g.DrawRectangle(p,10,17,10,7);break;
    case 11:g.DrawLine(p,8,8,22,22);g.DrawLine(p,8,22,22,8);break;
    case 12:g.DrawLine(p,15,5,15,17);g.DrawLine(p,10,12,15,17);g.DrawLine(p,20,12,15,17);g.DrawLine(p,6,18,6,23);g.DrawLine(p,6,23,24,23);g.DrawLine(p,24,23,24,18);break;
   }
  }
  g.Restore(state);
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
  g.DrawRectangle(Pens.DeepSkyBlue,area.X-1,area.Y-1,area.Width+1,area.Height+1);
  foreach(int x in new int[]{area.Left,area.Left+area.Width/2,area.Right})
   foreach(int y in new int[]{area.Top,area.Top+area.Height/2,area.Bottom})
    if(x!=area.Left+area.Width/2||y!=area.Top+area.Height/2)g.FillRectangle(Brushes.White,x-3,y-3,6,6);
  string size=area.Width+" × "+area.Height+"   •   "+thick+" px";
  TextRenderer.DrawText(g,size,Font,new Point(Math.Min(Width-135,area.X),Math.Max(0,area.Y-23)),Color.White,Color.FromArgb(32,37,48));
  if(buttons.Count==0)return;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  PanelBase(g,tools);PanelBase(g,bar);
  for(int i=0;i<buttons.Count;i++)DrawButton(g,i);
  if(hover>=0){
   Rectangle r=buttons[hover];Size sz=TextRenderer.MeasureText(names[hover],Font);
   Rectangle m=RectangleToClient(Screen.FromPoint(PointToScreen(r.Location)).Bounds);
   int x=r.Left-sz.Width-22;if(x<m.Left)x=r.Right+9;
   int y=hover<9?r.Top:r.Top-sz.Height-16;
   Rectangle tip=new Rectangle(Math.Min(x,m.Right-sz.Width-16),Math.Max(m.Top,Math.Min(y,m.Bottom-sz.Height-12)),sz.Width+12,sz.Height+8);
   if(hover>=9)tip.X=Math.Max(m.Left,Math.Min(r.X,m.Right-tip.Width));
   g.FillRectangle(Brushes.Black,tip);
   TextRenderer.DrawText(g,names[hover],Font,tip,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
  }
 }
 int Hit(Point p){
  if(!Selected||!Rectangle.Inflate(area,6,6).Contains(p))return 0;
  int n=Math.Abs(area.Left-p.X)<=5?1:Math.Abs(area.Right-p.X)<=5?2:0;
  n|=Math.Abs(area.Top-p.Y)<=5?4:Math.Abs(area.Bottom-p.Y)<=5?8:0;
  return n==0?16:n;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button==MouseButtons.Right){End();return;}
  if(e.Button!=MouseButtons.Left||drag!=0)return;
  Commit();Focus();
  for(int i=0;i<buttons.Count;i++)if(buttons[i].Contains(e.Location)){ActionAt(i);return;}
  if(buttons.Count>0&&(Rectangle.Inflate(tools,3,3).Contains(e.Location)||Rectangle.Inflate(bar,3,3).Contains(e.Location)))return;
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
   int over=buttons.FindIndex(delegate(Rectangle r){return r.Contains(p);});
   if(over!=hover){hover=over;Invalidate();}
   Cursor=over>=0?Cursors.Hand:h==16&&mode==0?Cursors.SizeAll:h==1||h==2?Cursors.SizeWE:h==4||h==8?Cursors.SizeNS:h==5||h==10?Cursors.SizeNWSE:h==6||h==9?Cursors.SizeNESW:Cursors.Cross;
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
  if(drag==0)return;
  OnMouseMove(e);drag=0;Capture=false;Commit();LayoutBar();Invalidate();
 }
 void Commit(){
  if(active==null)return;
  if(active.tool==6){active.text=input.Text;input.Hide();}
  if(active.tool!=6||!String.IsNullOrWhiteSpace(active.text)){marks.Add(active);redo.Clear();}
  active=null;Invalidate();
 }
 void ActionAt(int i){
  if(i<=6)mode=i;
  else if(i==7){using(ColorDialog d=new ColorDialog()){d.Color=ink;d.FullOpen=true;if(d.ShowDialog(this)==DialogResult.OK)ink=d.Color;}}
  else if(i==8&&marks.Count>0){redo.Add(marks[marks.Count-1]);marks.RemoveAt(marks.Count-1);}
  else if(i==9||i==10)Export(i==10,false);
  else if(i==11)End();
  else if(i==12)Export(true,true);
  Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){thick=Math.Max(1,Math.Min(20,thick+Math.Sign(e.Delta)));Invalidate();}
 protected override bool ProcessCmdKey(ref Message msg,Keys k){
  if(k==Keys.Escape){if(input.Visible){input.Hide();active=null;Focus();}else End();return true;}
  if(drag!=0)return true;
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
  else if(k==(Keys.Control|Keys.Z))ActionAt(8);
  else if(k==(Keys.Control|Keys.Y)&&redo.Count>0){marks.Add(redo[redo.Count-1]);redo.RemoveAt(redo.Count-1);Invalidate();}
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
