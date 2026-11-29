using System;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Windows.Forms;
using BrawlLib.Internal.Windows.Controls.Hex_Editor;
namespace SCHtool {
 // The byte provider is a private copy. Nothing reaches the resource until Apply succeeds.
 public sealed class WBinEditor:Form {
  readonly DynamicByteProvider provider;readonly Action<byte[]> commit;bool applied;
  public readonly HexBox Hex;
  public readonly NumericUpDown Offset=new NumericUpDown{Width=110,Hexadecimal=true,Maximum=WBinArchive.Limit};
  public readonly ComboBox Format=new ComboBox{Width=140,DropDownStyle=ComboBoxStyle.DropDownList};
  public readonly TextBox Value=new TextBox{Width=165};
  public readonly Button WriteValue=new Button{Text="数値を書き込む",AutoSize=true},ApplyButton=new Button{Text="変更を適用",AutoSize=true};
  readonly Label status=new Label{Dock=DockStyle.Bottom,Height=25};
  public WBinEditor(string name,byte[] bytes,Action<byte[]> apply){
   if(bytes.Length>WBinArchive.Limit)throw new InvalidDataException("BINが編集可能なサイズを超えています。");
   commit=apply;provider=new DynamicByteProvider((byte[])bytes.Clone());Text="SCHtool — BINバイナリ編集 — "+name;Width=1030;Height=700;MinimumSize=new Size(850,450);StartPosition=FormStartPosition.CenterParent;
   string icon=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SCHtool.ico");if(File.Exists(icon))Icon=new Icon(icon);
   Hex=new HexBox{Dock=DockStyle.Fill,ByteProvider=provider,ReadOnly=false,UseFixedBytesPerLine=true,BytesPerLine=16,VScrollBarVisible=true,StringViewVisible=true,LineInfoVisible=true,ColumnInfoVisible=true,Font=new Font("Consolas",10)};
   var numbers=new FlowLayoutPanel{Dock=DockStyle.Top,Height=66,AutoScroll=true};numbers.Controls.Add(new Label{Text="位置 (16進)",AutoSize=true,Padding=new Padding(0,7,0,0)});numbers.Controls.Add(Offset);
   Add(numbers,"選択位置を取得",()=>Offset.Value=Hex.SelectionStart);
   Format.Items.AddRange(new object[]{"UInt32 LE","Int32 LE","Float32 LE","UInt16 LE","Int16 LE","UInt8"});Format.SelectedIndex=0;numbers.Controls.Add(Format);numbers.Controls.Add(Value);
   Add(numbers,"数値を読む",ReadNumber);WriteValue.Click+=(s,e)=>Safe(WriteNumber);numbers.Controls.Add(WriteValue);
   var tools=new FlowLayoutPanel{Dock=DockStyle.Top,Height=40};Add(tools,"コピー",()=>Hex.CopyHex());Add(tools,"切り取り",Hex.Cut);Add(tools,"16進数を貼り付け",()=>Hex.PasteHex(false));Add(tools,"すべて選択",Hex.SelectAll);Add(tools,"変更を元に戻す",()=>{provider.Bytes.Clear();provider.Bytes.AddRange(bytes);Hex.Invalidate();UpdateStatus();});
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=40,FlowDirection=FlowDirection.RightToLeft};var cancel=new Button{Text="キャンセル",AutoSize=true,DialogResult=DialogResult.Cancel};buttons.Controls.Add(cancel);buttons.Controls.Add(ApplyButton);CancelButton=cancel;
   ApplyButton.Click+=(s,e)=>Safe(()=>{commit(provider.Bytes.ToArray());applied=true;DialogResult=DialogResult.OK;Close();});
   Hex.SelectionStartChanged+=(s,e)=>UpdateStatus();Hex.SelectionLengthChanged+=(s,e)=>UpdateStatus();provider.Changed+=(s,e)=>UpdateStatus();
   Controls.Add(Hex);Controls.Add(numbers);Controls.Add(tools);Controls.Add(status);Controls.Add(buttons);UpdateStatus();
   FormClosing+=(s,e)=>{if(!applied&&provider.HasChanges()&&MessageBox.Show(this,"BINの未適用の変更を破棄しますか？","SCHtool",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)e.Cancel=true;};
  }
  void Add(FlowLayoutPanel panel,string label,Action action){var button=new Button{Text=label,AutoSize=true};button.Click+=(s,e)=>Safe(action);panel.Controls.Add(button);}
  void Safe(Action action){try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,"SCHtool — BIN編集",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  void UpdateStatus(){status.Text="サイズ: "+provider.Length+" bytes    選択: 0x"+Hex.SelectionStart.ToString("X")+" / "+Hex.SelectionLength+" bytes    数値はWのリトルエンディアンで読み書きします。";}
  int SizeOfValue{get{return Format.SelectedIndex<3?4:Format.SelectedIndex<5?2:1;}}
  byte[] ReadValueBytes(){long offset=(long)Offset.Value;int count=SizeOfValue;if(offset+count>provider.Length)throw new InvalidDataException("数値の範囲がデータの末尾を超えています。");byte[] data=new byte[count];for(int i=0;i<count;i++)data[i]=provider.ReadByte(offset+i);if(!BitConverter.IsLittleEndian)Array.Reverse(data);return data;}
  void ReadNumber(){byte[] bytes=ReadValueBytes();switch(Format.SelectedIndex){case 0:Value.Text=BitConverter.ToUInt32(bytes,0).ToString(CultureInfo.InvariantCulture);break;case 1:Value.Text=BitConverter.ToInt32(bytes,0).ToString(CultureInfo.InvariantCulture);break;case 2:Value.Text=BitConverter.ToSingle(bytes,0).ToString("R",CultureInfo.InvariantCulture);break;case 3:Value.Text=BitConverter.ToUInt16(bytes,0).ToString(CultureInfo.InvariantCulture);break;case 4:Value.Text=BitConverter.ToInt16(bytes,0).ToString(CultureInfo.InvariantCulture);break;default:Value.Text=bytes[0].ToString();break;}}
  void WriteNumber(){ReadValueBytes();byte[] bytes;string text=Value.Text.Trim();switch(Format.SelectedIndex){case 0:bytes=BitConverter.GetBytes(uint.Parse(text,CultureInfo.InvariantCulture));break;case 1:bytes=BitConverter.GetBytes(int.Parse(text,CultureInfo.InvariantCulture));break;case 2:bytes=BitConverter.GetBytes(float.Parse(text,CultureInfo.InvariantCulture));break;case 3:bytes=BitConverter.GetBytes(ushort.Parse(text,CultureInfo.InvariantCulture));break;case 4:bytes=BitConverter.GetBytes(short.Parse(text,CultureInfo.InvariantCulture));break;default:bytes=new[]{byte.Parse(text,CultureInfo.InvariantCulture)};break;}if(!BitConverter.IsLittleEndian)Array.Reverse(bytes);for(int i=0;i<bytes.Length;i++)provider.WriteByte((long)Offset.Value+i,bytes[i]);Hex.Select((long)Offset.Value,bytes.Length);Hex.Invalidate();UpdateStatus();}
 }
}
