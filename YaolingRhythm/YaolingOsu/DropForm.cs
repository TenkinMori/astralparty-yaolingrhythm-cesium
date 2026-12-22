using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.ComponentModel;

class DropForm : Form {
 readonly TextBox log=new TextBox();
 readonly Button target=new Button();
 readonly Label status=new Label();
 bool busy;
 static Color accent=Color.FromArgb(0,227,195);
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();
  var form=new DropForm();
  if(args.Length>0)form.Shown+=delegate{form.Import(args);};
  Application.Run(form);
 }
 public DropForm(){
  Text="妖灵音律  /  osu!mania 4K 导入";ClientSize=new Size(610,410);MinimumSize=new Size(520,390);
  StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(22,22,36);
  Font=new Font("Microsoft YaHei UI",10);ForeColor=Color.White;
  var title=new Label{Text="妖灵音律   /   4K 谱面导入",Font=new Font(Font.FontFamily,15,FontStyle.Bold),AutoSize=true,Location=new Point(20,18)};
  target.SetBounds(24,64,562,125);target.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
  target.FlatStyle=FlatStyle.Flat;target.FlatAppearance.BorderColor=accent;target.BackColor=Color.FromArgb(36,43,56);
  target.ForeColor=accent;target.Font=new Font(Font.FontFamily,12,FontStyle.Bold);
  target.Text="拖入 .osz、.osu 或歌曲文件夹\n\n也可以点击这里选择多个文件";
  target.Click+=delegate{using(var d=new OpenFileDialog{Multiselect=true,Filter="osu! 谱面包和谱面|*.osz;*.osu"})if(d.ShowDialog(this)==DialogResult.OK)Import(d.FileNames);};
  status.SetBounds(24,201,562,32);status.Anchor=target.Anchor;status.Text="只导入原生 4K，自动跳过重复谱面。";
  log.SetBounds(24,238,562,150);log.Anchor=target.Anchor|AnchorStyles.Bottom;log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;
  log.BackColor=Color.FromArgb(32,32,48);log.ForeColor=Color.Gainsboro;log.BorderStyle=BorderStyle.None;
  log.Text="单独导入 .osu 时，请保留配套音频的原始路径。\r\n导入完成后，在游戏选曲页按 R 刷新。";
  Controls.AddRange(new Control[]{title,target,status,log});
  foreach(Control c in new Control[]{this,title,target,status,log}){
   c.AllowDrop=true;
   c.DragEnter+=delegate(object o,DragEventArgs e){e.Effect=!busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;};
   c.DragDrop+=delegate(object o,DragEventArgs e){Import(e.Data.GetData(DataFormats.FileDrop) as string[]);};
  }
  FormClosing+=delegate(object o,FormClosingEventArgs e){if(busy&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;status.Text="正在导入，请等待完成后关闭。";}};
 }
 async void Import(string[] paths){
  if(busy||paths==null||paths.Length==0)return;
  busy=true;target.Enabled=false;log.Clear();status.Text="正在识别并导入，请稍候…";
  string tmp=null;
  try{
   tmp=Path.GetTempFileName();File.WriteAllLines(tmp,paths,Encoding.UTF8);
   string args="-X utf8 -u auto_import.py --drop \""+tmp+"\"";
   using(var p=new Process()){
    var si=p.StartInfo;
    si.UseShellExecute=false;si.CreateNoWindow=true;si.WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory;
    si.RedirectStandardOutput=si.RedirectStandardError=true;si.StandardOutputEncoding=si.StandardErrorEncoding=Encoding.UTF8;
    si.FileName="py.exe";si.Arguments="-3 "+args;
    try{p.Start();}catch(Win32Exception){si.FileName="python.exe";si.Arguments=args;p.Start();}
    var err=p.StandardError.ReadToEndAsync();string line,last="";
    while((line=await p.StandardOutput.ReadLineAsync())!=null){log.AppendText(line+"\r\n");last=line;}
    log.AppendText(await err);await Task.Run(()=>p.WaitForExit());
    status.Text=p.ExitCode==0?last:"部分文件未能导入，请查看下方记录。";
   }
  }catch(Exception e){status.Text="导入失败，请检查 Python 3 和工具文件。";log.AppendText(e.Message);}
  finally{busy=false;target.Enabled=true;if(tmp!=null)File.Delete(tmp);}
 }
}
