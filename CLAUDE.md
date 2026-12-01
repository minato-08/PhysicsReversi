# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## プロジェクト概要

物理演算で石を扱うリバーシのUnity試作。Unity 6、URP、Input Systemを使う。Unityは`6000.6.4f1`（2026-11-24に`6000.4.3f1`から上げた）。

プレイヤーが歩き回り、石を掴んで盤に置く。石の所属は**その時点で上を向いている面の色**で決まり、静止は待たない。

現状の仕様と操作は`README.md`（日本語）に、Inspectorで調節できる値の説明は`TUNING.md`に、目指す仕様と未確定事項は`SPEC.md`にまとめてある。ルールを変えるときは両方を更新する。

複数のPCから作業するため、`CLAUDE.md`などのコンテキストファイルはコミットしてPushしてよい。`ProjectSettings/ProjectVersion.txt`は、版をそろえ直すとき以外はコミットしない。別のPCも`6000.6.4f1`で開く。

## 禁止事項

- `.unity` `.prefab` `.asset` `.mat` `.meta` `.physicMaterial`と`ProjectSettings/`を、テキストとして直接編集しない。Editor経由（セットアップメニューか`unity command`）で変える。Edit/Writeはフック（`.claude/hooks/guard-unity-files.sh`）で止まる。
- `Library/`を消さない。ユーザーが始めたPlayを止めない。Editorを勝手に閉じない。

## 進め方（シーン・コミット・ブランチ）

- **ブランチは main → develop → 作業ブランチ の3段**（2026-11-25から）。mainは区切りのついた版（公開する版など）を置く場所で、developからだけ入れる。developは採用した作業を集める場所。どちらも直接編集しない。
- 作業ブランチは、実装内容ごとにdevelopから分岐する（例: `claude/match-ui`）。ブランチは「1つの方針の試み」で、採用すると決めたらdevelopへマージし、採用しないならマージしない。複数のブランチの内容は混在させない。developからmainへのマージは、ユーザーが決める。
- 採用した版は早めにdevelopへ入れ、次の作業は新しいdevelopから分岐する。別の方針を比べたいときは、同じ分岐点からブランチを2本作り、1本だけを採用する。不採用のブランチから一部が欲しくなったら、マージせず、採用したブランチで書き直す。
- **シーンは同時に1本のブランチでしか編集しない**。シーンファイルのコンフリクトは手で解決できない。コンフリクトしたら、一方のブランチのシーンを丸ごと採用し、他方のブランチの変更はセットアップメニューを再実行して作り直す。手作業の配置調整は再現できないので注意する。
- **新しい試みや大幅な変更は、既存シーンを直接編集せず、複製シーンか新規シーンで行う**。採用が決まったら本体のシーンへ反映し、試作シーンは消す。セットアップメニューは、シーン名が`PhysicsReversiWalk`と一致するかを確認している。複製先で使うときは、この条件を直す。
- **方針が決まった後の古い版は、シーンやスクリプトとして残さず、gitの履歴にだけ残す**。動く状態で残すと、ルール変更のたびに新旧の両方を直すことになる。動かないまま残すと、後で意図が分からなくなる。残すのは、近いうちに開いて操作を比べる予定があるときだけ。お椀型のシーン`PhysicsReversiWalk`は例外で、盤を平面に決めた後も、ユーザーの判断で消さずに残している（2026-10-06）。動く状態を保つ対象ではないので、ルールを変えてもお椀型のシーンは直さない。
- 古い版をgitの履歴にだけ残す前提として、**区切りごとに細かくコミットする**。区切りは、動作確認が取れたとき、大きな作り替えに入る前、ドキュメントを更新したとき。
- **計画（`SPEC.md`）、実装（`README.md`とコード）、いま考えていることが食い違ってきたら、実装を進める前に文書を直す**。食い違いは`SPEC.md`の「計画と実装の食い違い」に書き出し、検討中の考えは「決まっていないこと」に候補として書く。決まっていない候補は実装しない。
- **ルールを実装する前に、そのルールが前提にしている行為（押す、当てる、など）がシーンの上で実際に起こせるかをPlayで測る**。コードに処理があっても、シーンでその行為を起こせるとは限らない（下の「シーンの物理」を参照）。

## ビルド・テスト

CLIビルドスクリプトやUnity Test Frameworkのテストはない。検証はUnityエディタ上で行う。

- コードを変えたら`unity recompile --project-path . --format json`でコンパイルを確かめる。終了コードは0が成功、6がコンパイルエラー、7がEditorに未接続。未コミットの`.cs`があると、Stopフック（`.claude/hooks/check-compile.sh`）が応答の終わりに自動で実行する。macOSでは`unity`がPATHにないので`~/.unity/bin/unity`で呼ぶ。
- **ルールテスト**は、メニュー`Physics Reversi → Run Rule Checks`で実行する。メニューの実装は`Assets/PhysicsReversi/Editor/PrototypeSetup.cs`にある。`RulesChecks.Run()`が純粋ロジックを検査し、失敗時は`"FAILED: <名前>"`の例外を投げる。成功時は通過件数をログに出力する。
  - バッチ実行するコマンドは`Unity.exe -batchmode -projectPath . -executeMethod PhysicsReversi.Editor.PrototypeSetup.RunRuleChecks -quit -logFile -`。`Unity.exe`はWindowsの例で、macOSでは`/Applications/Unity/Hub/Editor/<版>/Unity.app/Contents/MacOS/Unity`を使う。
  - 個別のテストを実行する仕組みはない。`RulesChecks.cs`は、1本のメソッドに`Check(...); checks++;`を並べた形式なので、テストを追加するときもこの形式に合わせる。このファイルはEditorフォルダにあるが、namespaceは`PhysicsReversi`。
- コンパイルエラーの確認、Play、シーン操作は、Unity CLI（`unity`コマンド、Unityプラグインの`unity:unity-cli`スキル）で、開いているエディタを操作して行う。接続は`unity status`で確認する。プロジェクト側に`com.unity.pipeline`パッケージ（1.0.1）が必要。Coplay MCPは使わない。
  - エディタはUnity Hubから開く。CLIの`unity open`で開くと、エディタがUnityアカウントにサインインしていない状態で起動し、パッケージのダウンロードが失敗する（2026-11-25に、Pipelineパッケージの更新が入らず接続が切れた）。Claude Codeのシェルからは、キーチェーンにあるCLIのサインイン情報を読めない。
  - 命令の名前は`unity command --query <語>`で調べる。Pipeline 1.0で名前と引数が変わった（引数はkebab-case）。
  - Playは`unity command editor.playmode start`で始め、`editor.playmode stop`で止める。startは、Play中だけRun In Backgroundをオンにするので、エディタが背面にあってもゲームが進む。プロジェクト設定は書き換わらない。C#の実行は`unity command script eval --code '<式>'`で、値をそのまま返し、失敗すると終了コード6になる。画面撮影には`capture game_view --source screen`を使う。保存先が`Assets/`配下になったときは、撮影後に画像を`.meta`ごと削除する。
  - `script eval`から呼べるのは`public`なメンバーだけ。`internal`は別アセンブリ扱いで見えない（`--internals true`はUnity本体のinternalにしか効かない）。キーやゲームパッドの入力はCLIから送れないので、入力そのものは手で確認する。
  - Play中でないときに`script eval`でシーン上のオブジェクトの値を書き換えると、編集中のシーンが変わってしまう。検証用の`script eval`は、先頭で`EditorApplication.isPlaying`を確認する。
  - エディタが背面にあると、Playは毎秒約10フレームになる。`WalkPlayer`は`Update`で動くので、歩く、押す、持って回る、が絡む測定は、Play開始後に`UnityEngine.Time.captureFramerate = 60`を設定して行う。設定すると毎秒60フレーム相当で進み、実時間では遅くなる。Playを止めると元に戻る。設定せずに測った「体で押す強さ70」は、実際には何も押せない値だった。
  - スクリプトの初期値を変えても、開いたままのシーンのオブジェクトは、追加された時点の値を持ち続ける。初期値を変えたら、シーンを開き直すか、平面版を作り直してから測る。
- 見た目、反転の動き、衝突結果は、Playでの手動確認が必要。
- Web（unityroom）向けの設定は、メニュー`Physics Reversi → Apply Web Release Settings (unityroom)`（`WebReleaseSettings.cs`）で入れる。値と理由は`README.md`の「Web（unityroom）向けのビルド」。Code Optimizationだけは`Library/`に保存されるので、ビルドするPCごとに実行する。エディタからスクリプトでビルドすると、Input Systemが`InputSystem_Actions`をPlayer Settingsの`preloadedAssets`に入れたまま残すことがある。ビルドすると、TMPの動的フォント（`Fredoka SDF`）の中身も書き換わる。どちらもコミットに混ぜない。ビルドでプロジェクト直下にできる`Data/Plugins/lib_burst_generated.*`も同じ。

## アーキテクチャ

asmdefはなく、コードはすべて`Assembly-CSharp`か`Assembly-CSharp-Editor`に入る。

### 3層構造

#### 純粋ルール層

`Assets/PhysicsReversi/Scripts/`にあり、namespaceは`PhysicsReversi`。Unityに依存しないので、`RulesChecks`から直接テストできる。

- `BoardRules`の盤座標は-4〜+4で、1マスが1単位。マスは64個あり、番号は`cell = z*8 + x`。`Recognize`は、石の投影凸包ポリゴンとマスの重なり面積比で石を認識し、`Snapshot`（Ids/Owners配列）を作る。`Captures`は挟み判定だけを行い、盤を変更しない。
- `StoneFaces.Owner(upDot)`は、上面方向との内積から所属を決める。黒=1が+Y、白=2が-Y、横倒しは0。`UpSign(owner)`はその逆で、ある所属の色を見せるにはローカル+Yをどちらへ向けるかを返す。
- `RealtimeCaptures`は、現行Walkモードの捕獲判定。配置イベントではなく「ラインの形成」で発火する。ライン単位のラッチで、同じ並びの再発火と、色反転による振動を防ぐ。`Scan`は、発火した並びの両端の石（`capturingEnds`）も返す。
- `MotionOrigin`は、石の動きの原因を表す。原因は、プレイヤー起因か、反転演出起因かのどちらか。**プレイヤー起因の動きだけが捕獲を起こせる**。捕獲が起きると、同一アクションで動いた石すべての原因を消費済みにする。そのため、反転が新たな捕獲を連鎖させることはない。
- `StoneConfirmation`は、石1個ぶんの「確定した石」の状態を持つ。石は、同じマスに認識され続けると確定し、そのマスから外れ続けると未確定に戻る。別のマスへ移った場合も外れた扱いで、移った先で数え直す。捕獲の反転中は状態を保つ。`ConfirmNow`は、時間を待たずにその場で確定させる。捕獲を起こした並びの両端に使う。
- `HandPlacement`は、盤上の石が手で置かれた（置いた・投げた）ままかを持つ。押されても同じマスに留まれば保ち、別のマスへ移ると失う。押された時点でまだ認識されていなければ、その後で最初に認識されたマスを元のマスとみなす。`StoneConfirmation.Tick`の`mayConfirm`がfalseの間は、未確定の石の数えが進まない。
- `StoneHold`は、確定した石の固定の強さを計算する。マスの中心からの距離（マス単位）から0〜1の強さを出し、重さの倍率に直す。
- `StoneThrow`は、石を持っているときの1ボタンの解釈を決める。押した長さから、置くだけ（-1）か、投げの溜め（0〜1）かを決め、溜めから投げる速さを出す。
- `BotChoice`は、Botが置くマスの評価と、投げて崩す石の評価（`KnockRating`、角2・辺1）。空いていて確定できる（`RivalNeighbor`）マスに、挟める数と角・辺の加点を付ける。距離と乱数は呼ぶ側（`WalkBot`）が足す。
- `PlacementCaptures`は、配置キュー方式の旧捕獲判定で、全配置を同一スナップショットで評価する。現在は`RulesChecks`からしか呼ばれない。

#### Walk実行層

`Assets/PhysicsReversi/Walk/`にあり、namespaceは`PhysicsReversi.Walk`。**2026-12-01から、使うシーンはトゥーン版の`Assets/Scenes/PhysicsReversiToon.unity`だけ**（ユーザーの判断）。ビルド一覧もトゥーン版だけにした。平面版の`PhysicsReversiWalkFlat.unity`はトゥーン版の複製元で、残してあるが使わない（消すかはユーザーが決める）。以下の平面版の記述は、トゥーン版が引き継いでいる作りの説明として読む。盤は平面（2026-10-06に決定）。マスがお椀型の`Assets/Scenes/PhysicsReversiWalk.unity`は消さずに残してあるが、使わない。更新も検証もしない。平面版のシーンは、お椀型のシーンの複製から作った。スクリプトは両方のシーンで共有していて、スクリプトの初期値はお椀型のころのまま。平面版のシーンが自分の値を持つ（`allowThrow`、`holdMultiplier`など）。決まっていないルールを試すときは、スイッチを初期状態でオフにしておき、平面版のシーン側で有効にする。

- `WalkBoardRecognition`は、`FixedUpdate`で一定間隔ごとに石のメッシュ頂点を盤平面へ投影し、`BoardRules.Recognize`を呼んで`SnapshotUpdated`イベントを出す。静止判定はない。盤に接地している`OnBoard`の石は、動いていても毎回`CarryStone.ReadUpperFace`で`ownerId`を書き換える。盤の`cellWidth`（ワールド単位）は正規化座標へ変換している。認識のたびに全石の`CarryStone.TickConfirmation`を呼び、確定状態を進める。秒数は`confirmSeconds`と`loosenSeconds`。確定した石のマスは、四隅の印を`confirmedMark`の色に変えて示す。トゥーン版では四隅の印を出さず（`showMarks`オフ）、マスには何も示さない。未確定の石は黄色の縞で分かるため（2026-11-30。マスを明るくする・暗くする案は試してやめた）。マテリアルは共有のままで、色はMaterialPropertyBlockで上書きする。`holdMultiplier`が1より大きいときは、確定した石の重さを`CarryStone.SetHold`で変える。距離の設定は`fullHoldDistance`と`zeroHoldDistance`。`holdMultiplier`が1より大きいのは、平面版のシーンだけ。
- 試している機能（2026-11-27、トゥーン版だけ）：`WalkBoardRecognition`の`snapToCenter`がオンなら、石が確定した瞬間に`CarryStone.SnapTo`でマスの中央へ物理的に寄せる（反転と同じくプレイヤー以外の動きなので、押された石は捕獲を起こさない）。`uniformHold`がオンなら、確定した石はすべて`holdMultiplier`の重さ。`requireCentered`がオンなら、中心から`centeredDistance`マス以内の石だけが確定する。`handPlacedOnly`がオンなら、手で置いた（置いた・投げた）石だけが確定する。`requireRivalNeighbor`がオンなら、相手の石（認識されている石）の隣、斜めを含む8方向のマスにある石だけが確定し、石を持っている間は、表示専用の`OpenCellHints`が、持ち石の真下のマスが置けるときだけ、そのマスを黄色（`Palette.Accent`）で点滅させる。値はメニューが入れる。盤全体には何も出さない。持ち石の真下には、`LandingRings`が石と同じ大きさの白い点線の円を出す。トゥーン版には影がない（太陽の影はなし、`ContactShadows`はオフ。盤の情報の邪魔になるので2026-11-30にやめた。`SPEC.md`の「影」）。メニュー`Apply Toon Look`を再実行すると太陽の影が戻るので、実行したらライトのShadowsをNoneに戻す。隣の判定は`RivalNeighbor`（純粋ルール層、2026-11-30）。手で置いたかは`CarryStone`の`HandPlacement`（純粋ルール層）が持ち、自分の離した動き以外の原因（`MotionOrigin`）で押されて別のマスへ移ると失う（2026-11-28）。`LooseStoneLook`が、盤の上の未確定の石の材質を、上面にうっすら黄色の模様を重ね、輪郭線を黄色にした版（トゥーンシェーダーの`_LooseColor`、無地・縞・水玉と点滅）に差し替える。確定した石は何も付けない。`OpenCellHints`の部品も含め、どれもメニュー`Try Confirmed Stone Snap and Loose Look (Trial)`（`ConfirmedStoneSetup.cs`）でオンにする。
- `WalkCaptureController`は、`SnapshotUpdated`を購読して`RealtimeCaptures.Scan`を実行し、対象の石をRigidbodyのまま物理的に180度回す。色の塗り替えや所属の強制変更はしない。反転中の石は一時的に判定対象から外す。捕獲が起きたら、並びの両端の石を`CarryStone.ConfirmAt`でその場で確定させる（`confirmCapturingStones`）。プレイヤーが未確定の石を持ち直し、同じ石で何度も捕獲することを防ぐため。
- `CarryAuthority`は、掴む・離す（保持と`status`の変更）のすべてが経由する場所。将来のネットワーク権威もここに置く。入力コードから直接書き換えないこと。盤上の所属`ownerId`は、`CarryAuthority`ではなく認識処理が書く。床から落ちた石を予備へ戻す処理（`FixedUpdate` → `ReturnToReserve`）も`CarryAuthority`にある。
  - 掴めるのは、自分の予備石と、未確定の石（色を問わない）。確定した石は掴めない。この範囲は`allowPlacedStonePickup`、`allowOpponentStonePickup`、`lockConfirmedStones`の3スイッチで変えられる（現シーンは3つともオン）。判定の本体は`CarryStone.CanClaim`で、輪郭の強調も同じ判定を使う。
  - 掴んだ石は、持ち主の色が上になるよう回す（`turnHeldStoneToHolderColor`）。`WalkPlayer.Attach`が保持の目標姿勢をその向きに決め、既存の追従モーターが物理的に回す。
  - `allowThrow`がオンのとき、石を持っている間のボタンは、押したときに`TryReady`を、離したときに`TryRelease`を呼ぶ。オンなのは平面版のシーンだけ。短く押せば置く。押し続ければ`WalkPlayer`が石を盤すれすれへ下ろして構え、離すと`Charge`に応じた速さで正面へ投げる。オフのときは、従来どおり`TryReady`がその場で置く。
- `LocalWalkInput`は、1台・1画面で2人を同時に操作する入力。`players[0]`が黒（1台目のゲームパッド、WASD+F）、`players[1]`が白（2台目、IJKL+H）。操作は移動方向と、掴む・離すの1ボタンだけ。移動は固定カメラ`view`を基準にする。照準はなく、正面のいちばん近い掴める石（`Target(index)`）を`CarryAuthority`に渡す。ボタンは、押した時点と離した時点の両方を伝えるだけで、置くか投げるかは`CarryAuthority`が決める。
- `WalkBot`（2026-12-01、試し中、トゥーン版）は、人と同じ呼び出し（`SetMovement`と`CarryAuthority`の3つ）だけでプレイヤーを動かすBot。`LocalWalkInput`と同じオブジェクトに付き（メニュー`Add Bot (Trial)`、`BotSetup.cs`）、`LocalWalkInput`が有効な間（対局中）だけ動く。`LocalWalkInput`は、Botが動かす番号（`WalkBot.Drives`）のプレイヤーを読まない。遊び方（`PlayMode`：2人、人対Bot、Bot同士）は`MatchMode.Chosen`（static、シーンの読み込み直しを越えて残る）で、未選択なら`WalkBot.mode`。タイトルで選ぶ画面は未実装（`UI.md`）。動き方は「考える → 石へ歩いて掴む → 間を置いてマスを選ぶ → マスの中心が手の下に来るまで歩く → 揺れが収まってから短押しで置く」の状態機械。石を持ったとき、`throwChance`の確率で、置く代わりに相手の確定した石（角、辺を優先。`BotChoice.KnockRating`）へ投げる（助走 → 止まって向きを確かめる → 溜めて離す）。トゥーン版で確定した石を動かせるのは投げだけ。
- `AimHud`は表示専用で、プレイヤーごとに、掴む対象の石の輪郭を強調する。`WalkAssets/SilhouetteHighlight.shader`をマスク、線、塗りの3マテリアルで使い、輪郭の内側に線を描く。
- カメラはスクリプトなしの固定で、盤の横から見下ろす。黒が左、白が右。
- `WalkPlayer`は、持った石を動的なRigidbodyのまま、`carryPoint`までの水平距離（腕の長さ）を保って体の周りを回り込ませる。持ち石は`WalkPlayer.carryPoint`（正面）に浮く。目標は「石のいまの方位を、手の方位へ向けて少し回した位置」で、そこへ1ステップで届く速度を与える。以前の「距離 × 8」の追従は、遅れが残り、石が体を横切った。掴んだ直後（`arriving`）は、0.16〜0.26秒で、体の周りを回る弧を描いて手へ持ち上げる。動き出しは遅く、手に入る直前がいちばん速い（重さを見せるため。2026-11-25）。手に入ると`StoneCaught`を出す。手にある石は、手の加速度で揺れるばね（`sway`）の分だけ遅れて傾き、歩くと人形の手と一緒に上下する（`HoldBob`）。構えた石は`CarryStone.SetCarriedWeight`で軽くし、`readyForce`の上限つきで加速させる。軽いので動き出しが速く、当たりが柔らかい。押す強さは力の上限だけで決まる。石が阻まれて付いてこられないときは、`StayWithStone`がプレイヤーの移動を腕の長さ±0.4に抑える。プレイヤーは体で石を押さず、`PlayerTuning.stepHeight`（0.6、`CharacterController.stepOffset`に毎フレーム入れる）で石に乗り上げて上を歩く（2026-12-01）。構えた石の高さは、最後に床（`Walkable Area`か`BoardSurface`）に立ったときの足元から測るので、石の上に立っていても床すれすれを通る。
- `PlayerTuning`（シーンの`Player Tuning`）は、2人のプレイヤーに共通の調整値を1組だけ持つ（2026-11-27から）。移動、登れる段差、持ち上げ、持った石の揺れ、`Walkable Area`、人形の動き（`ToyFigureMotion`）の値。`WalkPlayer`と`ToyFigureMotion`は毎フレームここから読む。プレイヤーごとに値を持たせないこと。メニュー`Add Player Tuning`（`PlayerTuningSetup.cs`）が作り、`Ensure`をほかのセットアップメニューも使う。Inspectorの値の説明は`TUNING.md`にある。
- `MatchHud`（トゥーン版のシーンの`Toon HUD`）は、画面のUI。上の石数のバー（黒と白の割合）とその下のタイマー、下の左右の操作の説明、カウントダウン、時間切れ、結果、遊び方を選ぶ画面（C案、2026-12-01）、CPの札と板を出す。`WalkMatch`と盤の認識を読むだけで、何も書き換えない。部品はメニュー`Build Match HUD (Trial)`（`MatchHudSetup.cs`）が組み、再実行すると作り直す。文字はTextMeshPro（必須リソースは`Assets/TextMesh Pro/`）とFredoka（`Assets/PhysicsReversi/Fonts/`）。何を出すかは`UI.md`。
- `ResultStacker`（トゥーン版の`Match HUD`）は、結果に入ったら、数えた石をキネマティックにして盤の中央の2つの山へ飛ばして積む。始める前に`WalkBoardRecognition`と`WalkCaptureController`を止める（積んだ石が盤として読まれて捕獲が起きないように）。勝敗の数は`WalkMatch`が結果に入った時点で決めているので、積み上げは表示だけ。積み終わるまで`WalkMatch`はリスタートを受け付けない。
- `WalkMatch`（平面版のシーンの`Match HUD`）は、1局の流れを持つ。タイトル、遊び方を選ぶ（`Choose`。Botがいるときだけ。選ぶと`MatchMode.Chosen`に入れる）、カウントダウン、制限時間、時間切れ、盤の石が止まるのを待って数える、結果、リスタート（シーンの読み込み直し）。EscかパッドのStartでタイトルへ戻る（`ToTitle`、選んだ遊び方も消す）。CP同士（`IsDemo`）は、どのボタンでもタイトルへ戻り、結果のあと自分で次の1局を始める。対局中以外は`LocalWalkInput`を無効にする。時間切れのときの持ち石は`CarryAuthority.ForceDrop`で落とす。セットアップは`MatchSetup.cs`のメニュー`Add Match Flow (Flat)`。
- `FrameRateCap`は、フレームレートを60で頭打ちにする（`vSyncCount = 0`、`targetFrameRate = 60`、2026-12-01）。シーンには置かず、Play開始時に`RuntimeInitializeOnLoadMethod`で動く。ブラウザではUnityが画面を60Hzとみなすので、Web版だけ`Plugins/WebGL/FrameRateCap.jslib`が画面の更新間隔を測り、N回に1回描くように指定する（`README.md`の「Web（unityroom）向けのビルド」）。Playの測定で使う`Time.captureFramerate`とは別の設定（両方を指定したときの関係は未確認）。
- ミニチュア効果（2026-12-01、トゥーン版）：`MiniatureLens`（メインカメラ）が、ぼけの3つの基準を毎フレーム求めてグローバルなシェーダー変数に入れる。①通常の被写界深度（盤の中心にピント、|距離−ピントの距離|÷距離）、②ティルトシフト（卓の天板に沿わせたピントの面。地面の上で盤の帯より手前・奥）、③天板より下と、天板の上4より高い所。`MiniatureBlurFeature`（`PC_Renderer`のレンダラー機能、Render Graph）が、いちばん強い基準をそのピクセルのぼけ量とし、半分の解像度で、ぼけ量に比例した半径の円の中から色を集める（gather。離れるほどぼけ幅が大きくなる。ぼけ幅は以前の2段の版で調整した`spread`をそのまま使い、半分の解像度のぼけの幅から4分の1の解像度のぼけの幅へ育つ大きさを再現している。縦1080ピクセルの画面を基準に、画面の大きさに合わせて伸び縮みする）。隣のピクセルの色は、そのピクセル自身のぼけがここまで届くときだけ数えるので、ピントの合った物の色はぼけた側へにじまない。くっきりした絵とぼかした絵を重ねる作りは、輪郭の上にぼけた色が乗って見えたのでやめた（2026-12-01）。ポストプロセスの前に走る。メニュー`Add Miniature Lens (Trial)`（`MiniatureLensSetup.cs`）が両方を入れる。空気遠近は抜いてある（霧なし、Color Adjustmentsの色フィルター`(1, 1, 0.95)`で画面全体から青だけを少し抜く。メニュー`Remove Air Perspective (Trial)`、`AirPerspectiveSetup.cs`。値は`ToonLookSetup`）。`Mobile_Renderer`には入れていない。大きさの手がかり（実寸の日用品`Desk Things`、卓の木目、俯瞰66°・画角50のカメラ）は`MiniatureCuesSetup.cs`の3つのメニュー。日用品と卓の上のオモチャは`DeskProps.cs`が実物らしい形と細部で組み、形（角柱、円すい、空洞のカップ、輪、角の丸い箱）は`PropMeshes.cs`が生成する（UV3に角でつながった法線を入れ、輪郭線が割れないようにしている。`WalkAssets/Toon/Props`）。日用品のメニューは既存のマテリアルを読むだけにしている（`ToonLookSetup.Toon`は、ほかのメニューが入れた値、たとえば顔の環境光0.6を初期値に戻すため）。
- 試している見た目（2026-12-01、トゥーン版だけ）：人形とオモチャのマテリアルに、影側の輪郭の下寄りの照り返し（`ToonLit`の`_BounceColor`、メニュー`Add Bounce Light (Trial)`、`BounceLightSetup.cs`）。白の人形は帽子に耳、黒はポンポン（`ToyFigureSetup.cs`）。理由は`ART.md`。
- `GameAudio`は、音を鳴らす（`AUDIO.md`）。シーンには置かず、Play開始時に`RuntimeInitializeOnLoadMethod`で自動で作られ、シーンの読み込み直しを越えて残る。`CarryStone.Impacted`と`CarryAuthority.StoneGrabbed`を聞くだけで、何も書き換えない。音の一覧は`Resources/GameSounds.asset`（`GameSounds`）で、`Audio/`フォルダの中身から`GameSoundsImport`（エディタ）が自動で作り直す。音量などの値は作り直しても残る。
- `CarryStone`は、石ごとの状態を持つ。`Owner Id`（上面から決まる盤上の所属）と`Reserve Owner Id`（予備石の持ち主）は別々に管理する。`Confirmed`は確定した石かどうかを表す。`StoneConfirmation`を1つ持ち、離すときと予備へ戻すときにリセットする。石の重さも`CarryStone`が決める。元の重さに、認識処理が渡す固定の強さ（`SetHold`）か、持ち主が渡す軽さ（`SetCarriedWeight`。構えている間だけ）を掛ける。`Rigidbody.mass`を外から直接書き換えないこと。

#### エディタセットアップ層

`Assets/PhysicsReversi/Editor/`にあり、namespaceは`PhysicsReversi.Editor`。シーンは手作業で組まず、`Physics Reversi/Walk/...`メニューのスクリプトで構築する。メニューは、Scene Parts配置、Recognition Rings、Capture Rules、Two-Sided Stones、Capture Practice、Play HUD、Second Player、Score HUD。どのメニューも、Playを止め、`PhysicsReversiWalk`シーンを開いた状態で実行する。既存のオブジェクトがあれば重複して追加しない冪等な作りになっている。生成アセットは`Assets/PhysicsReversi/WalkAssets/`に置く。

これらのメニューは、平面版のシーンでは実行できない（シーン名の確認で止まる）。平面版のシーンに手を入れるメニューを作るときは、`PhysicsReversiWalkFlat`を対象にする。

例外はBevel Stone Edgesで、石のメッシュアセットをその場で作り直すだけなので、開いているシーンを問わない。石の見た目には`TwoSidedStone.asset`を使い、当たり判定にはUnity標準の円柱を使う。

平面版は`Create Flat Trial Scene`（`FlatBoardSetup.cs`）が作る。このメニューは、お椀型のシーンを複製し、盤を床の高さへ下ろしてマスの当たり判定を外す。さらに、床に`BoardSurface`を付け、摩擦を`ContactFlat`に替え、プレイヤーの当たりを細くする。`BoardSurface`は、石が盤の面に乗っていることを示す目印。平面版のシーンがすでにあれば、手で調整した値を守るために何もしない。

### シーンの物理（ルールの前提）

盤の形は平面に決まった（`SPEC.md`の「決まっていること」）。摩擦、石の厚さと重さ、プレイヤーの形は、シーンとアセットの作りで、仕様として決めたものではない。数値と測った条件は`README.md`の「平面版のシーン」と「盤と石の物理」にある。測定は2026-10-06にPlayで行った。

平面版のシーン（本筋）:

- 盤は床と同じ高さで、マスに当たり判定はない。石（半径1.3、厚さ0.36、重さ10。トゥーン版は2026-12-01から厚さ0.5を試し中で、メニュー`Set Toon Stone Thickness (Trial)`（`ToonStoneThicknessSetup.cs`）がプレハブを変えずにシーンの石だけ上書きする）は床1枚の上に乗り、置いた位置にそのまま止まる。マスの幅は4なので、中心に置かれた石どうしの隙間は1.4。
- プレイヤーの当たりは細い（半径0.25）。2026-12-01から、プレイヤーは体で石を押さず、石の上を歩く（登れる段差0.6）。石を動かす手段は、構えた持ち石と投げの2つ。それまでは`stepOffset`を0.1にして体でも押していた（押す強さ110）。値は`FlatBoardSetup.cs`がシーンに入れる（確定石の重さ最大4倍、`allowThrow`オン）。構えの力150と投げの速さ5〜20は、`CarryAuthority`の初期値。測定結果は`README.md`の「平面版で測ったこと」にある。
- 盤の上の石は、捕獲の反転のほかではひっくり返らない（2026-12-01）。`CarryStone.FixedUpdate`が、持たれていない石の傾きを20°（`MaxTilt`）までに抑える。反転中の石は、上に立つプレイヤーとの当たりを外す（`IgnorePlayers`）。
- 重力は14で、標準の9.81とは違う。滑る石の減速は「摩擦係数 × 重力」の約2.2倍だった。力や速さの初期値は計算で決めず、Playで測って決める。
- 捕獲の反転（`CarryStone.FlipBody`）は速度を直接書き換えるので、反転する石に乗り上げた石を跳ね飛ばす。測ったのはお椀型のシーンで、平面版では確かめていない。

お椀型のシーン（使わない。平面に決めた理由の記録）:

- マスはお椀型（深さ0.45）で、摩擦が低い（動0.04、静0.1）。石は、お椀に収まると盤の面から0.14しか出ない。
- プレイヤーの`CharacterController`は半径0.38で、`stepOffset`は0.6。石の上面がこの両方より低いと、プレイヤーは石を押さずに乗り上げて越える。押す処理（当時の`WalkPlayer.OnControllerColliderHit`）はあったが、測定では石は動かなかった。
- 持ち石は足元から1.6上（`carryPoint`）にあり、置かれた石の0.86以上、上を通る。そのため、「持ち石がぶつかった石」の扱い（`CarryStone.TrackMotion`）は、置かれた石に対してはまず起きない。
- この結果、お椀に収まって確定した石は、掴めず、押せず、持ち石も当てられなかった。

### 旧プロトタイプ

`Assets/PhysicsReversi/Prototype.unity`、`PrototypeGame.cs`、`TuningConfig`（`Tuning.asset`）は、ランチャーで石を撃つ初期版。旧プロトタイプも`BoardRules`を使うので、ルール層を変更するときは、Walk版と旧プロトタイプの両方への影響を考慮する。

## 未実装（READMEより）

手番、微振動の強制収束、通信同期は未実装。対局終了は、制限時間（3分）だけが平面版のシーンにある。オンラインは当面の目標外。盤は平面に決まった。確定した石の動きにくさと、確定した石を崩す手段は、平面版のシーンにあり、値は調整中。黒(1)と白(2)の2人が、1台のPCで同時に操作する。
