using System;using System.Linq;
namespace SCHtool {
 public static class ControllerGuide {
  public const string Source="https://spclimaxheroes.wiki.fc2.com/wiki/%E3%82%B2%E3%83%BC%E3%83%A0%E3%82%B7%E3%82%B9%E3%83%86%E3%83%A0";
  // Facts paraphrased from the user-specified gameplay guide; offline at runtime.
  // Columns: stable key, action, Classic input, Nunchuk input, condition.
  public static readonly string[][] Rows={
   new[]{"move","フリーラン","方向キー","スティック","相手を基準に移動"},
   new[]{"step","ステップ","同じ方向キーを2回","同じ方向にスティック2回","後方・横方向。前方ステップは対象外"},
   new[]{"jump","ジャンプ","R","C","ジャンプ入力"},
   new[]{"combo-jump","コンボ中ジャンプ","対応コンボ中にR","対応コンボ中にC","対応キャラクターのみ。ライダーゲージ1"},
   new[]{"dash","ダッシュアクション","L","1","キャラクターにより移動・射撃が変化"},
   new[]{"weak","弱攻撃","Y","A","方向キーとの組み合わせで派生"},
   new[]{"strong","強攻撃","B","B","方向キーとの組み合わせで派生"},
   new[]{"special","必殺技","A","A + B","方向・空中状態により技が変化"},
   new[]{"super","超必殺技","X","C + Z","ライダーゲージ4"},
   new[]{"cancel","ライダーキャンセル","ZR","リモコンを振る","通常コンボ中。ライダーゲージ1"},
   new[]{"arts","ライダーアーツ","ZL","Z","キャラクター固有のアクション"},
   new[]{"style","スタイル別アクション","スティック","リモコン方向キー","スタイル・方向によって効果が変化"},
   new[]{"charge","ライダーゲージ貯め","− を長押し","− を長押し","ゲージが満タンになるまで"},
   new[]{"guard","ガード","相手と反対方向の方向キー","相手と反対方向のスティック","ガードゲージを使用"},
   new[]{"recover","ダウン回復","ダウン中にY または B","ダウン中にA または B","Y/Aは前方、Bは後方に復帰"},
   new[]{"air-recover","空中受け身","吹き飛び中にY または B","吹き飛び中にA または B","空中で体勢を立て直す"},
   new[]{"guard-step","ガードキャンセルバックステップ","ガード中にR","ガード中にC","ガードゲージ30%"},
   new[]{"guard-counter","ガードカウンター","ガード中にZR","ガード中にリモコンを振る","ガードゲージ50%"},
   new[]{"rider-counter","ライダーカウンター","被ダメージ中にL + R","被ダメージ中にリモコンを振る","ガードゲージ90%"},
   new[]{"throw","投げ","相手と反対方向 + B","相手と反対方向 + B","相手を投げる入力"},
   new[]{"throw-break","振り払い","投げられる直前にY または B","投げられる直前にA または B","投げへの対処"},
   new[]{"reflect","ファイナルリフレクト","表示時にA → 指示された方向キー","表示時にA → 指示された方向入力","クライマックスタイム中。ライダーゲージ4。方向入力3回"}
  };
  public static string Button(int bit,bool nunchuk){return bit==0x10?(nunchuk?"A（弱）":"Y（弱）"):bit==0x20?"B（強）":bit==0x40?(nunchuk?"A+B（必殺）":"A（必殺）"):bit==0x100000?(nunchuk?"Z（アーツ）":"ZL（アーツ）"):"入力0x"+bit.ToString("X");}
  public static string Input(ActionCommand row){
   string direction=row.Direction==0?"":row.Direction==0xc?"←/→ + ":row.Direction==3?"↑/↓ + ":"方向0x"+row.Direction.ToString("X")+" + ";
   int[] inputs=row.Inputs??new[]{row.Buttons};
   string classic=string.Join(" → ",inputs.Select(b=>CommandDocument.Buttons(b,x=>Button(x,false))));
   string nunchuk=string.Join(" → ",inputs.Select(b=>CommandDocument.Buttons(b,x=>Button(x,true))));
   return direction+classic+"\nヌンチャク: "+direction+nunchuk+"\n必須状態0x"+row.Required.ToString("X")+" / 禁止状態0x"+row.Forbidden.ToString("X");
  }
 }
}
