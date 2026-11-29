using System;using System.Collections.Generic;using System.Linq;using System.IO;using System.Reflection;using System.Windows.Forms;
using BrawlLib.SSBB.ResourceNodes;
using Editor=BrawlCrate.UI.Model_Previewer.ModelEditControl.ModelEditControl;
namespace SCHtool {
 public static class MotEditorIntegration {
  static Timer timer;static Func<ResourceNode> root;
  static readonly Dictionary<Editor,Session> sessions=new Dictionary<Editor,Session>();
  static readonly Dictionary<Editor,ResourceNode> ownedModels=new Dictionary<Editor,ResourceNode>();
  public static Editor LastEditor {get{return Editor.Instances.LastOrDefault(e=>!e.IsDisposed&&!e.Disposing&&e.FindForm()!=null);}}
  static Session GetSession(Editor editor){Session session;if(editor==null||editor.IsDisposed)throw new InvalidOperationException("先にモデルのPreviewを開くか、編集画面の［モデルを開く］を使用してください。");if(!sessions.TryGetValue(editor,out session)){session=new Session(editor);sessions.Add(editor,session);editor.Disposed+=(s,e)=>{Editor.Instances.Remove(editor);sessions.Remove(editor);ResourceNode model;if(ownedModels.TryGetValue(editor,out model)){ownedModels.Remove(editor);model.Dispose();}};}return session;}
  public static Editor OpenModel(string path,string modelName=null){var rootModel=NodeFactory.FromFile(null,path);if(rootModel==null)throw new InvalidDataException("モデルを読み込めません。");try{var model=modelName==null?FindModel(rootModel):FindNamedModel(rootModel,modelName);if(model==null)throw new InvalidDataException("MDL0モデルが含まれていません。");var wrapper=new BrawlCrate.NodeWrappers.MDL0Wrapper();wrapper.Link(model);wrapper.Preview();Application.DoEvents();var editor=LastEditor;if(editor==null||!(editor.TargetModel is MDL0Node))throw new InvalidOperationException("モデルビュアーの初期化が完了しませんでした。");GetSession(editor);ownedModels[editor]=rootModel;return editor;}catch{rootModel.Dispose();throw;}}
  public static void Preview(Editor editor,byte[] schm,int id,int frame,bool reload,MotionGame game=MotionGame.SuperClimaxHeroes){var session=GetSession(editor);
#if !THAI
   ModelParts.ClearTimeline(editor);MotionSound.Clear(editor);
#endif
   MotProfiles.Require(game);if(reload)session.Load(MotArchive.Single(schm,id,game).Build(),"SCHM_"+id.ToString("X4")+".mot",game);editor.StopAnim();editor.SetFrame(frame+1);editor.ModelPanel.Invalidate();}
  public static void AttachWorkbench(Editor editor,MotionWorkbench form){DetachWorkbench(form);if(editor!=null&&!editor.IsDisposed)GetSession(editor).Workbench=form;}
  public static void DetachWorkbench(MotionWorkbench form){foreach(var session in sessions.Values)if(session.Workbench==form)session.Workbench=null;}
  public static MotionClipboard Capture(Editor editor,MotionGame game=MotionGame.Unknown){var session=GetSession(editor);if(game==MotionGame.Unknown&&session.motion!=null)game=session.motion.Clips[0].Game;var model=editor.TargetModel as MDL0Node;if(model==null)throw new InvalidOperationException("MDL0モデルを選択してください。");editor.StopAnim();return MotConverter.CapturePose(model,game);}
  public static void SetPreviewSpeed(Editor editor,decimal speed){GetSession(editor);var control=(NumericUpDown)editor.PlaybackPanel.GetType().GetField("numFPS",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor.PlaybackPanel);control.Value=Math.Max(control.Minimum,Math.Min(control.Maximum,60*speed));}
  public static void PruneDisposedEditors(){foreach(var editor in Editor.Instances.ToArray())if(editor.IsDisposed||editor.Disposing)Editor.Instances.Remove(editor);}
  public static void Start(Func<ResourceNode> currentRoot){root=currentRoot;timer=new Timer{Interval=400};timer.Tick+=(s,e)=>{PruneDisposedEditors();foreach(var editor in Editor.Instances.ToArray())if(!editor.IsDisposed&&editor.FindForm()!=null&&!sessions.ContainsKey(editor))GetSession(editor);};timer.Start();}
  public static void LoadSelected(ResourceNode member){var editor=LastEditor;var session=GetSession(editor);var mot=member as MotNode;var schm=member as SchmNode;byte[] bytes=mot!=null?mot.Serialize():schm!=null?MotArchive.Single(schm.Serialize(),schm.MotionId).Build():FpkNode.Bytes(member.WorkingUncompressed);session.Load(bytes,member.Name,mot!=null?mot.Game:schm!=null?schm.Game:MotionGame.Unknown);editor.FindForm().Activate();}
  static MDL0Node FindNamedModel(ResourceNode node,string name){var model=node as MDL0Node;if(model!=null&&model.Name==name)return model;foreach(var child in node.Children){model=FindNamedModel(child,name);if(model!=null)return model;}return null;}
  static MDL0Node FindModel(ResourceNode node){var model=node as MDL0Node;if(model!=null)return model;foreach(var child in node.Children){model=FindModel(child);if(model!=null)return model;}return null;}
  static void CaptureSmoke(Editor editor,Form window){editor.ModelPanel.Capture();editor.ModelPanel.Refresh();OpenTK.Graphics.OpenGL.GL.DrawBuffer(OpenTK.Graphics.OpenGL.DrawBufferMode.Front);OpenTK.Graphics.OpenGL.GL.Clear(OpenTK.Graphics.OpenGL.ClearBufferMask.ColorBufferBit|OpenTK.Graphics.OpenGL.ClearBufferMask.DepthBufferBit);using(var graphics=System.Drawing.Graphics.FromHwnd(editor.ModelPanel.Handle))editor.ModelPanel.GetType().GetMethod("OnRenderViewport",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(editor.ModelPanel,new object[]{new PaintEventArgs(graphics,editor.ModelPanel.ClientRectangle),editor.ModelPanel.CurrentViewport});OpenTK.Graphics.OpenGL.GL.Finish();using(var image=editor.ModelPanel.GetScreenshot(editor.ModelPanel.ClientRectangle,false))image.Save("SCHtool-mot-frame.png");File.AppendAllText("SCHtool-mot-diagnostics.txt"," GL="+OpenTK.Graphics.OpenGL.GL.GetString(OpenTK.Graphics.OpenGL.StringName.Renderer)+" error="+OpenTK.Graphics.OpenGL.GL.GetError());OpenTK.Graphics.OpenGL.GL.DrawBuffer(OpenTK.Graphics.OpenGL.DrawBufferMode.Back);using(var image=new System.Drawing.Bitmap(window.Width,window.Height)){window.DrawToBitmap(image,new System.Drawing.Rectangle(0,0,image.Width,image.Height));image.Save("SCHtool-mot-editor.png");}}
  public static void EditSmoke(Form main,ResourceNode modelRoot,string motPath){
   GC.SuppressFinalize(main.GetType().GetField("resourceTree",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(main));
   var editor=OpenModel(modelRoot._origPath);var model=(MDL0Node)editor.TargetModel;
   var workbench=MotionWorkbench.Open(File.ReadAllBytes(motPath),motPath,editor,null,false);Application.DoEvents();
   string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool-motion-edit-output");Directory.CreateDirectory(folder);workbench.SmokeEdit(folder);if(workbench.Game!=MotProfiles.Read(motPath,File.ReadAllBytes(motPath))||GetSession(editor).motion.Clips[0].Game!=workbench.Game)throw new Exception("GUI game profile mismatch");
   if(editor.SelectedCHR0==null||editor.SelectedCHR0.FrameCount>=123)throw new Exception("Edited CHR preview not selected / speed not applied");
   editor.SetFrame(1);var first=MotConverter.Bones(model).Select(b=>b.Matrix).ToArray();editor.SetFrame(Math.Max(2,editor.SelectedCHR0.FrameCount/2));if(first.SequenceEqual(MotConverter.Bones(model).Select(b=>b.Matrix)))throw new Exception("Edited preview matrices unchanged");
   var camera=editor.ModelPanel.CurrentViewport.Camera;camera._defaultTranslate=new BrawlLib.Internal.Vector3(0,1,5);camera._defaultRotate=new BrawlLib.Internal.Vector3();camera._defaultScale=new BrawlLib.Internal.Vector3(1,1,1);camera.VerticalFieldOfView=45;camera.Reset();editor.RenderPolygons=true;
   using(var image=new System.Drawing.Bitmap(workbench.Width,workbench.Height)){workbench.DrawToBitmap(image,new System.Drawing.Rectangle(0,0,image.Width,image.Height));image.Save(Path.Combine(folder,"workbench.png"));}
#if THAI
   ThaiLocalizationSmoke.Verify(main,workbench,editor.FindForm(),model);
#endif
   editor.SetFrame(1);editor.PlayAnim();var finish=new Timer{Interval=900};finish.Tick+=(s,a)=>{finish.Stop();try{if(editor.CurrentFrame<2)throw new Exception("Edited playback did not advance");editor.StopAnim();CaptureSmoke(editor,editor.FindForm());File.WriteAllText("SCHtool-motion-edit-smoke.txt","PASS game="+workbench.Game+" SCHM tree, frame copy/insert, undo/redo, 2x speed edit, MOT/SCHM save/reopen, pose capture, native edited playback frame="+editor.CurrentFrame+" output="+folder);Environment.Exit(0);}catch(Exception ex){File.WriteAllText("SCHtool-motion-edit-smoke.txt",ex.ToString());Environment.Exit(1);}};finish.Start();
  }
  public static void Smoke(Form main,ResourceNode modelRoot,string motPath){
   // The smoke process exits without closing native editor documents. Prevent
   // ResourceTree's finalizer from creating WinForms handles on the finalizer thread.
   var smokeTree=main.GetType().GetField("resourceTree",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(main);
   GC.SuppressFinalize(smokeTree);
   var model=FindModel(modelRoot);if(model==null)throw new InvalidDataException("No model for MOT smoke test");
   var wrapper=new BrawlCrate.NodeWrappers.MDL0Wrapper();wrapper.Link(model);wrapper.Preview();
   var editor=Editor.Instances.Last();var window=editor.FindForm();window.Width=1100;window.Height=780;window.Text="SCHtool MOT playback verification";Application.DoEvents();editor.SetDefaultSettings();editor.RenderPolygons=true;
   var camera=editor.ModelPanel.CurrentViewport.Camera;camera._defaultTranslate=new BrawlLib.Internal.Vector3(0,1,4);camera._defaultRotate=new BrawlLib.Internal.Vector3();camera._defaultScale=new BrawlLib.Internal.Vector3(1,1,1);camera.Reset();
   Session session;if(!sessions.TryGetValue(editor,out session)){session=new Session(editor);sessions[editor]=session;}session.Load(File.ReadAllBytes(motPath),motPath);
   var animation=editor.SelectedCHR0;if(animation==null)throw new Exception("MOT was not selected in the editor");
   editor.SetFrame(1);var before=MotConverter.Bones(model).Select(b=>b.Matrix).ToArray();editor.SetFrame(Math.Max(2,animation.FrameCount/2));var after=MotConverter.Bones(model).Select(b=>b.Matrix).ToArray();if(before.SequenceEqual(after))throw new Exception("Bone matrices did not change");
   var points=before.Concat(after).Select(matrix=>matrix.GetPoint()).ToArray();float minX=points.Min(p=>p._x),maxX=points.Max(p=>p._x),minY=points.Min(p=>p._y),maxY=points.Max(p=>p._y);camera._defaultTranslate=new BrawlLib.Internal.Vector3((minX+maxX)/2,(minY+maxY)/2,points.Max(p=>p._z)+5);camera.VerticalFieldOfView=45;camera.Reset();
   model.IsRendering=true;foreach(MDL0ObjectNode obj in model._objList)obj.IsRendering=true;foreach(var call in model.DrawCalls)call._render=true;editor.ModelPanel.Capture();editor.ModelPanel.Refresh();Application.DoEvents();File.WriteAllText("SCHtool-mot-diagnostics.txt","model="+model.Name+" render="+model.IsRendering+" objects="+model._objList.Count+" drawcalls="+editor.ModelPanel._drawCalls.Count+" box="+model.BoxMin+"/"+model.BoxMax+" camera="+camera.GetPoint()+" poly="+editor.RenderPolygons+" frame="+editor.CurrentFrame+" visible="+window.Visible+" near="+camera.NearDepth+" far="+camera.FarDepth);
   using(var image=editor.ModelPanel.GetScreenshot(editor.ModelPanel.ClientRectangle,false))image.Save("SCHtool-mot-frame.png");
   using(var image=new System.Drawing.Bitmap(window.Width,window.Height)){window.DrawToBitmap(image,new System.Drawing.Rectangle(0,0,image.Width,image.Height));image.Save("SCHtool-mot-editor.png");}
   editor.SetFrame(1);editor.PlayAnim();var finish=new Timer{Interval=800};finish.Tick+=(s,a)=>{finish.Stop();try{if(editor.CurrentFrame<=1)throw new Exception("Playback timer did not advance");editor.StopAnim();CaptureSmoke(editor,window);File.WriteAllText("SCHtool-mot-smoke.txt","PASS MOT clips="+session.motion.Clips.Count+" native CHR selection, frame slider, changing bone matrices and timed playback frame="+editor.CurrentFrame);Environment.Exit(0);}catch(Exception ex){File.WriteAllText("SCHtool-mot-smoke.txt",ex.ToString());Environment.Exit(1);}finally{finish.Dispose();}};finish.Start();
  }
  static void Safe(Editor editor,Action action){try{action();}catch(Exception ex){MessageBox.Show(editor,ex.Message,"SCHtool MOT",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  sealed class Session {
   readonly Editor editor;readonly ToolStrip toolbar;readonly ToolStripComboBox clips,gameChoice;readonly ToolStripLabel status;readonly ToolStripButton loop;bool settingGame;
   internal MotMotion motion;internal MotionWorkbench Workbench;string name;byte[] loadedBytes;string loadedSource;internal BRRESNode preview;readonly Dictionary<int,CHR0Node> cache=new Dictionary<int,CHR0Node>();MDL0Node target;
   public Session(Editor e){editor=e;toolbar=new ToolStrip{Dock=DockStyle.Top,GripStyle=ToolStripGripStyle.Hidden,Name="SCHtoolMotToolbar"};
    var load=new ToolStripButton("MOTを読み込む…");load.Click+=(s,a)=>Safe(editor,()=>{using(var dialog=new OpenFileDialog{Filter="MOT - SCH / Dragon Knight (*.mot)|*.mot",Title="MOTをモデルエディターへ読み込む"})if(dialog.ShowDialog(editor)==DialogResult.OK)Load(File.ReadAllBytes(dialog.FileName),dialog.FileName);});
    var fromFpk=new ToolStripButton("FPK内のMOT…");fromFpk.Click+=(s,a)=>Safe(editor,LoadFromFpk);
    gameChoice=new ToolStripComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AutoSize=false,Width=210};gameChoice.Items.AddRange(new object[]{"自動判定 / 規格未選択",MotProfiles.Name(MotionGame.SuperClimaxHeroes),MotProfiles.Name(MotionGame.DragonKnight)});gameChoice.SelectedIndex=0;gameChoice.SelectedIndexChanged+=(s,a)=>{if(!settingGame&&loadedBytes!=null)Safe(editor,()=>{var game=(MotionGame)gameChoice.SelectedIndex;if(Workbench!=null&&!Workbench.IsDisposed){Workbench.SetGameProfile(game);settingGame=true;gameChoice.SelectedIndex=(int)Workbench.Game;settingGame=false;}else Load(loadedBytes,loadedSource,game);});};
    var edit=new ToolStripButton("SCHM・フレーム編集…");edit.Click+=(s,a)=>Safe(editor,()=>{if(Workbench!=null&&!Workbench.IsDisposed){Workbench.Show();Workbench.Activate();return;}if(loadedBytes==null)throw new InvalidOperationException("先にMOTを読み込んでください。");MotionWorkbench.Open(loadedBytes,loadedSource,editor,null,false,null,motion.Clips[0].Game);});
    clips=new ToolStripComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AutoSize=false,Width=270};clips.SelectedIndexChanged+=(s,a)=>Safe(editor,Select);
    var play=new ToolStripButton("再生 / 一時停止");play.Click+=(s,a)=>Safe(editor,()=>{if(editor.SelectedCHR0==null)Select();editor.TogglePlay();});
    loop=new ToolStripButton("ループ"){CheckOnClick=true};var nativeLoop=(CheckBox)editor.PlaybackPanel.GetType().GetField("chkLoop",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor.PlaybackPanel);loop.Checked=nativeLoop.Checked;loop.CheckedChanged+=(s,a)=>{nativeLoop.Checked=loop.Checked;editor._loop=loop.Checked;};nativeLoop.CheckedChanged+=(s,a)=>loop.Checked=nativeLoop.Checked;
    status=new ToolStripLabel("MOT未読み込み");toolbar.Items.AddRange(new ToolStripItem[]{load,gameChoice,fromFpk,edit,clips,play,loop,status});
    
#if !THAI
    ModelParts.Install(editor,toolbar);MotionSound.Install(editor);
#endif
    editor.Controls.Add(toolbar);editor.Controls.SetChildIndex(toolbar,editor.Controls.Count-1);toolbar.Visible=true;editor.FindForm().Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);editor.PerformLayout();
   }
   public void Load(byte[] data,string source,MotionGame game=MotionGame.Unknown){
    if(game==MotionGame.Unknown)game=MotProfiles.Read(source,data);loadedBytes=(byte[])data.Clone();loadedSource=source;LoadMotion(MotMotion.Parse(data,game),Path.GetFileNameWithoutExtension(source));
   }
   internal void LoadMotion(MotMotion parsed,string source){
    if(!(editor.TargetModel is MDL0Node))throw new InvalidOperationException("先に再生するMDL0モデルを選択してください。");
    editor.StopAnim();motion=parsed;name=Path.GetFileNameWithoutExtension(source);target=(MDL0Node)editor.TargetModel;cache.Clear();
    settingGame=true;gameChoice.SelectedIndex=(int)motion.Clips[0].Game;settingGame=false;
    ((NumericUpDown)editor.PlaybackPanel.GetType().GetField("numFPS",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor.PlaybackPanel)).Value=60;
    if(preview!=null){editor.SelectedCHR0=null;editor._openedFiles.Remove(preview);preview.Dispose();}
    preview=new BRRESNode{Name=name+"_MOT_preview.brres"};preview._origPath=Path.Combine(Path.GetTempPath(),"SCHtool-"+Guid.NewGuid().ToString("N")+".brres");preview.GetOrCreateFolder<CHR0Node>();
    clips.Items.Clear();foreach(var clip in motion.Clips)clips.Items.Add(clip);clips.SelectedIndex=0;
   }
   void Select(){
    var clip=clips.SelectedItem as MotClip;if(clip==null)return;
    if(editor.TargetModel!=target)throw new InvalidOperationException("モデルが変更されました。対象モデルを選択してMOTを読み直してください。");
    bool wantsLoop=loop.Checked;editor.StopAnim();editor.SelectedCHR0=null;CHR0Node animation;
    if(clip.Game==MotionGame.Unknown){editor.SetFrame(0);status.Text="ゲーム規格を選択してください";return;}
    if(!cache.TryGetValue(clip.Id,out animation)){
     int matched,missing;animation=MotConverter.Convert(clip,target,name+"_0x"+clip.Id.ToString("X4"),out matched,out missing);
     preview.GetOrCreateFolder<CHR0Node>().AddChild(animation);cache.Add(clip.Id,animation);preview.IsDirty=false;
     status.Text=MotProfiles.Name(clip.Game)+" / "+matched+" tracks"+(missing>0?" / 未対応 "+missing:"");
    }
    if(!editor._openedFiles.Contains(preview))editor._openedFiles.Add(preview);
    var check=(ToolStripMenuItem)editor.GetType().GetField("chkExternalAnims",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor);check.Checked=true;
    editor.TargetAnimType=BrawlLib.Internal.Windows.Controls.ModelViewer.MainWindowBase.NW4RAnimType.CHR;
    foreach(string field in new[]{"showLeft","showBottom"})((ToolStripMenuItem)editor.GetType().GetField(field,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor)).Checked=true;
    var panel=editor.GetType().GetField("leftPanel",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor);
    panel.GetType().GetMethod("UpdateAnimations",Type.EmptyTypes).Invoke(panel,null);
    editor.PlayCHR0=true;editor.SelectedCHR0=animation;loop.Checked=wantsLoop;editor._loop=wantsLoop;editor.SetFrame(1);editor.ModelPanel.Invalidate();
   }
   void LoadFromFpk(){
    var fpk=root()==null?null:root() as FpkNode;if(fpk==null)throw new InvalidOperationException("メイン画面でMOTを含むFPKを開いてください。");
    var members=fpk.Children.Where(n=>n.Name.EndsWith(".mot",StringComparison.OrdinalIgnoreCase)).ToArray();if(members.Length==0)throw new InvalidDataException("このFPKにはMOTがありません。");
    using(var dialog=new Form{Text="FPK内のMOTを選択",Width=520,Height=360,StartPosition=FormStartPosition.CenterParent}){
     var list=new ListBox{Dock=DockStyle.Fill};foreach(var member in members)list.Items.Add(member.Name);list.SelectedIndex=0;
     var button=new Button{Text="読み込む",Dock=DockStyle.Bottom,DialogResult=DialogResult.OK};dialog.Controls.Add(list);dialog.Controls.Add(button);dialog.AcceptButton=button;
     if(dialog.ShowDialog(editor)==DialogResult.OK)LoadSelected(members[list.SelectedIndex]);
    }
   }
  }
 }
}


