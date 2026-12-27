# Changelog

Modular Avatarの主な変更点をこのファイルで記録しています。
なお、プレリリース版の変更点は `CHANGELOG-PRERELEASE.md` に記録されます。

この形式は [Keep a Changelog](https://keepachangelog.com/ja/1.0.0/) に基づいており、
このプロジェクトは [Semantic Versioning](https://semver.org/lang/ja/) に従っています。

## [Unreleased]

### Added

### Fixed

### Changed
- [#2288] `MA Visible Head Accessory` を PhysBone チェーンの途中のボーンにも使用できるようになりました

### Removed

### Security

### Deprecated

## [1.20.2] - [2026-12-27]

### Fixed
- [#2285] `MA Merge Armature` コンポーネント追加時に、パフォーマンスが著しく低下する場合がある問題を修正

## [1.20.1] - [2026-12-17]

### Fixed
- [#2273] `MA Blendshape Sync` に有効な設定がない、または `MA Scale Adjuster` の対象となるスキンメッシュがないアバターがあると、シーンビューのプレビューが失敗する問題を修正しました。

## [1.20.0] - [2026-12-16]

### Added
- [#2252] VRChat のネイティブフェイストラッキングシステムを設定できる `MA Native Facial Tracking` を追加しました

### Fixed
- [#2245] `VRC Raycast` のRoot TransformがMA Merge ArmatureでマージされるHumanoid Boneだった場合にMissingとなるのを修正
- [#2261] リアクティブコンポーネントを制御しない `MA Menu Item` で、明示的に指定したパラメーターが使用状況に表示されない問題を修正しました。
- [#2263] Unity 6000 で不要なエラーログが出力される原因の一つを修正しました。
- [#2266] `Mesh Cutter` の一部の処理が Burst でコンパイルされず、警告が出力される問題を修正しました。
- [#2267] `MA Visible Head Accessory` が一つの `VRCHeadChop` に過剰な数の Transform を登録する問題を修正しました。
- [#2270] `MA Blendshape Sync` のプレビューが、`MA Shape Changer`などの非破壊的なプレビューに応じて反応しない問題を修正。

### Changed
- [#2261] VRCSDK 3.11.0-beta.1 以降では、`MA Menu Item` が自動作成する Int パラメーターに必要最小限のビット数を使うようになりました。

### Removed
- [#2260] VRCSDK 3.11.0以降を使用している場合、 `Sync Parameter Sequence` を廃止しました。このSDKバージョンだと、
  VRChat がパラメーターを名前基準で同期するため、このコンポーネントは不要になりました。
  
## [1.19.5] - [2026-12-10]

### Changed
- [#2259] `MA Menu Item` の一部の挙動を 1.19.x より前の仕様に戻しました。
  - `MA Parameters` コンポーネントまたは `Expression Parameters` アセットで定義された Bool パラメーターを参照し、
    値を自動設定にしている場合、メニュー項目の値は `1` になります。「初期設定にする」の設定は使わず、パラメーター側
    の初期値に従います。これは 1.18.x とほぼ同じ挙動です。
  - Float パラメーターを参照する場合は、引き続き 1.19.x 以降と同様に、メニュー項目の「初期設定にする」の設定が考慮されます。

## [1.19.4] - [2026-12-08]

### Fixed
- [#2257] 同じパラメーターを参照する `MA Menu Item` がすべて手動で値を設定している場合に、`MA Parameters` の初期値が変わる問題を修正しました。

## [1.19.3] - [2026-12-02]

### Fixed
- [#2242] ゲームオブジェクトを制御する Object Toggle をすべてオフにしても、Reactive Component の効果が残る問題を修正しました。

## [1.19.2] - [2026-11-29]

### Fixed
- [#2238] Reactive Component の状態がすべて固定の場合、ミッシングパラメーターエラーが出る問題を修正

### Changed
- [#2236] Reactive Components がBlendTree実装から個別レイヤーで実装するように戻した。
- [#2240] SDK 3.10.6 以降では、`MA Reactive Move` の遷移時間を指定した移動に VRChat 標準のコンストレイント補間を使用します。

## [1.19.1] - [2026-11-25]

### Added
- [#2227] Reactive Component の構造を書き出すデバッグ機能を追加

### Fixed
- [#2229] リアクティブコンポーネントが生成するアニメーターがものすごく重くなる問題を修正
- [#2131] `MA Move Independently` と `MA Scale Adjuster` のプレビューが更新されなくなることがある `ArgumentException: negative length` を修正しました。

## [1.19.0] - [2026-11-18]

### Added
- [#2204] 保存形式が変わっている可能性のあるプレリリース版を使っている場合、パッケージエクスポート画面に注意を追加。
- [#2146] `MA Reactive Move` を追加しました。条件に応じてオブジェクトのワールド位置、回転、スケールを別のオブジェクトに合わせられます。
- [#2188] `MA Parameters` でビット幅・符号の有無・補間時間を指定できる設定を追加
- [#2189] `MA Parameters` の接頭辞設定をContact ReceiverのAdvanced変数に対応
- [#2192] `MA Rename Collision Tags` に、collision tag用のパラメーターもリネームできるように変更
- [#2219] `MA Menu Item` の影響で Expression Parameters の初期値が上書きされる場合に注意を追加

### Fixed
- [#2218] 無効化した `MA Menu Installer` のメニューがインストールされてしまう問題を修正。
- [#2217] `MA Parameters` で、同じパラメーターのデフォルト値未指定の設定が兄弟オブジェクトで先に処理されると、明示的なデフォルト値が失われる問題を修正。
- [#2209] `MA Menu Item` が自動価に設定されて、なおかつパラメーターが VRC Expressions Parameters で設定された場合、
  間違ったデフォルト状態になる問題を修正。
- [#2209] Reactive Components のプレビューが、パラメータープロバイダーのデフォルト値と階層ごとのパラメーター名を反映しない問題を修正。
- [#2204] バージョン違い判定は、`x.y.0-prerelease` などのバージョンの場合、前のマイナーバージョンを必須バージョンとして記録するようになった。
- [#2182] 同じメニューパラメーターを共有するリアクティブコンポーネントで、デフォルトではないメニュー項目が先に処理されると、アニメーション無効時の状態が不正になる問題を修正。
- [#2149] 言語選択UIに繁体字のラベルが誤っていた問題を修正
- [#2153] `MA PhysBone Blocker` コンポーネント追加時に表示される不要なログの削除
- [#2171] `Vertex Filter - By Mask` が三次元以上のUVチャンネルでエラーを出す問題を修正
- [#2175] VRChat 向けビルドで、条件付きの `Mesh Cutter` および `Shape Changer`（削除モード）が動作しない問題を修正
- [#2156] `MA Scale Adjuster` の値をインスペクタで貼り付けた時に子オブジェクトの位置が更新されないのを修正
- [#2219] Parameter Introspection API が提供する初期値情報が実際の初期値と違うバグを修正

### Changed
- [#2189] `VRC Contact Receiver` の parameter は接頭辞設定の有無にかかわらずリネームされるように変更
- [#2189] 接頭辞設定の場合、同名の単一パラメーターも名前変更されるように変更（Contact対応のため）
- [#2095] Reactive Component の生成処理をブレンドツリー方式に刷新し、アニメーターの処理負荷を軽減するとともに、
  同じトリガーに対して複数の Reactive Component の反応タイミングがずれる問題を修正しました。
  - 互換性に関する注意：Reactive Component の反応タイミングが以前のバージョンからわずかに変わる場合があります。
  - 互換性に関する注意：VRCFury 1.1373 未満との共存はサポートされなくなりました。Modular Avatar を更新する前に
    VRCFury を更新してください。
- [#2180] `MA Global Collider` は、指を置き換える手段に訴える前に、VRChat Physbone コライダーのグローバルコリジョン機能を活用するようになりました。

### Removed
- [#2146] `UnityObjectIDHelper` を Modular Avatar の公開APIから削除。このAPIは間違って公開されたもいので、
拡張メソッドの衝突の原因になっていました。代わりに NDMF が公開している同名のクラスをご利用ください。

## [1.18.7] - [2026-09-01]

### Fixed
- [#2112] `Shape Changer` と併用する場合、 `Mesh Cutter` のプレビュー処理が実際の挙動と違っていた問題を修正
- [#2113] すべてのプリミティブを選択した場合に、NaNimation が不要な頂点の複製を行う問題を修正
- [#2115] パラメーターの初期値が Expressions Parameters のアセット、または `MA Parameters` コンポーネントで決定される
  場合、リアクティブコンポーネントのアニメーターなしの初期状態が正しくない問題を修正

## [1.18.6] - [2026-08-30]

### Fixed
- [#2110] リアクティブコンポーネントのプレビューがオブジェクトのアクティブ状態を正しく反映しない問題を修正

## [1.18.5] - [2026-08-30]

### Fixed
- [#2107] Secret Talk System 利用時など、重要度の低いヒューマノイドボーンの参照が壊れた場合、Floor Adjuster が
  正しく動作しないバグを修正

## [1.18.4] - [2026-08-29]

### Added
- [#2015] Unity 6.1~6.7 に対する実験的な対応
  - [#2106] Mesh Cutterに置けるUnity 6.2以上のMeshLODの取り扱いを修正

### Fixed
- [#2103] 一部の Modular Avatar エディター操作で元に戻せない、または Prefab インスタンスへの変更が保存されない問題を修正しました。
- [#2103] `MA Blendshape Sync` に関する軽微な修正：
  - ローカルまたは参照先の Renderer にメッシュがない場合にビルドエラーが発生する問題を修正しました。
  - 参照メッシュが未設定のバインディングがある場合にエディタープレビューでエラーが発生し、他の有効なバインディングが更新されなくなる問題を修正しました。
- [#2103] 空のメッシュを含むアバターで `MA Mesh Cutter` を使用するとビルドに失敗する問題を修正しました。
- [#2103] `MA Material Setter` でマテリアルスロットに負のインデックスが設定されている場合、アバタービルドが失敗する問題を修正しました。
- [#2103] 対象 Renderer の Mesh が割り当て・変更された後に、`MA Shape Changer` と `MA Mesh Cutter` のプレビューが更新されない問題を修正しました。
- [#2103] 手動ベイク操作時に `Sync Parameter Sequence` が直前にビルドした別のアバターの設定を使用する問題を修正しました。

## [1.18.3] - [2026-08-21]

### Fixed
- [#2100] スケール違いの素体と衣装に `Mesh Cutter` や `Shape Changer` を適用するとメッシュが歪む問題を修正
- [#2097] 1.18より前の BlendShape Sync のアニメーション生成に依存するツールとの互換性の改善
- [#2102] プレイモードで `Mesh Cutter` や `Shape Changer` が正しく適用されない問題を修正

## [1.18.2] - [2026-08-18]

### Fixed
- [#2090] VRCSDK 3.7.0 環境でコンパイルエラーになる問題

## [1.18.1] - [2026-08-03]

### Fixed
- [#2079] Reaction Debugger を開いた際に、オーバーライド状態の初期化前に `NullReferenceException` が発生する問題を修正
- [#2077] `Scale Adjuster` のプレビュー処理を高速化

## [1.18.0] - [2026-08-02]

### Added
- [#2060] 作成されたより古い Modular Avatar でアセットを利用する時に注意を出すようになりました。
  - なお、この機能は 1.19.x 以降で作成されたアセットが、1.18.x 以降で利用された場合に有効です。1.18.x より古いバージョンは
    バージョン不一致判定が入っていないため、注意を表示することができません。
- [#2062] `MA Move To` を追加
- [#2051] 衣装のルートを示す `MA Outfit Root` を追加
- [#2051] ベースアバターの `MA Scale Adjuster` の値を衣装へコピーする機能を追加。この機能は
  `MA Outfit Root` または `MA Merge Armature` コンポーネントのインスペクターから使用できます。
- [#1987] 曲線を用いて、 `MA Blendshape Sync`の値をマッピングできるようになった
- [#2031] `Vertex Filter - By UV Tile` を追加
- [#2032] `Vertex Filter - By Mask` で、UVタイルの範囲を指定して頂点を選択できるようになった
- [#2005] Vertex Filter で、三角面をすべての頂点がヒットしたとき、あるいは重点がヒットした時に選択できるようになった
- [#2006] `Sync Parameter Sequence` にデバッグログ機能を追加
- [#2029] `Sync Parameter Sequence` で設定ミスがありそうな場合に注意を出す処理を追加
- [#2028] 自動 Int パラメーター値が VRChat の 0-255 範囲を超える場合に、範囲外の値を黙って割り当てる代わりに致命的なビルドエラーを報告する機能を追加
- [#2054] `MA Merge Motion` のインスペクターを複数選択した編集に対応

### Fixed
- [#2007] Unity 6000.0との互換性を改善
- [#2025] Reactive Component の `IsConstantActive` 解析で、反転された定数条件が誤判定される問題を修正
- [#2024] メモリのデフラグ後に `Merge Armature` が一部の使用中スロットを見失い、トランスフォーム更新が不正になる場合がある問題を修正
- [#2023] マージ先の設定が不足している場合に `ModularAvatarMergeArmature.MapBone` で例外が発生しうる問題を修正
- [#2019] `Visible Head Accessory` のメッシュ処理が正しく行われない問題を修正
- [#1947] オブジェクトが短距離移動する際に、Scale Adjusterのプレビューが更新されないバグを修正
- [#1994] `Mesh Cutter` のパフォーマンス向上（プレビュー、ビルド両方）
- [#1922] Reactive Component など、元のFXレイヤーの前にレイヤーが挿入される場合に、元の最初のFXレイヤーがMMDワールドで無効化されてしまう問題を修正
- [#2000] `MA Blendshape Sync` の値のマッピングの計算を正しいものに修正
- [#2017] Reactive Component の処理で発生し得る例外を修正
- [#2026] `MA Blendshape Sync` のエディタープレビューで、バインディングのターゲットメッシュが欠落している場合に残りのバインディングが同期されなくなる問題を修正
- [#2027] 新しいルートボーンのスケールがゼロの軸を持つ場合にメッシュリターゲティングでゼロ除算が発生する問題を修正
- [#2027] Reactive Object の定数解析において、無効な条件グループが削除されないオフバイワンエラーを修正
- [#2028] `MA Merge Armature` のエディットモードポーズ同期処理に関する軽微な修正：
  - アーマチュアロックコントローラーの初期化が完了する前にコンポーネントが無効化された際の NullReferenceException を修正
  - メモリ使用率が最適でなくなる可能性のある問題を修正
- [#2028] `MA Bone Proxy` でエディットモード時の CPU 使用率が上昇する可能性のある問題を修正
- [#2053] `Scale Adjuster` や `Mesh Cutter` のプレビュー安定性を改善

### Changed
- [#1980] 他のプラグインへの互換性向上のため、Mesh Deleterのプレビュー処理を調整

## [1.17.1] - [2026-05-14]

### Changed
- [#1981] `MA Floor Adjuster` の実行順を TexTransTools などの既存のNDMFプラグインの後に来るように調整

## [1.17.0] - [2026-05-11]

### Added
- [#1941] `MA Floor Adjuster` を追加
- [#1932] Expressions Menuのインスペクターが固まるVRCSDKのバグを迂回
- [#1924] メニュー描画時間に時間制限を設けた（一時的なデバッグ処置です）
- [#1915] `MA Bone Proxy` に `スケールを合わせる` オプションを追加
- [#1919] ブレンドシェイプ選択ウィンドウで複数選択に対応（Shape Changer、Blendshape Sync、VF By Shape）
- [#1974] `MA Parameters` が `VRCRaycast` に対応

### Fixed
- [#1936] インスペクターGUIでの `EditorGUI.showMixedValue` が使用後にリセットされない問題を修正しました（他のエディタ拡張に影響を与える可能性がありました）
- [#1926] 日本語版FAQページの改訂
- [#1921] `MA Merge Blend Tree` で非定数のカーブが含まれるクリップを検出する際の誤検出を修正
- [#1973] ワールドプロジェクトへのインポート時にコンパイルエラーが発生する問題を修正

### Changed
- [#1939] `Merge Motion` における、時間で変動する値がある場合に表示される注意は、ビルド後に現れるリポートからインスペクターUIに移動しました。

## [1.16.2] - [2026-02-11]

### Fixed
- [#1916] `Mesh Settings` の配下にボーン未設定の `Skinned Mesh Renderer` があると位置がズレる問題を修正
- [#1920] `MA Merge Blend Tree` で非定数のカーブが含まれるクリップを検出する際の誤検出を修正

## [1.16.1] - [2026-02-09]

### Added
- [#1888] Move Independently のUIを調整して、オブジェクトの階層全体を簡単に選択できるようにしました。

- [#1903] `MA Merge Motion` で統合されるクリップの中に、時間で変動する値が含まれる場合の注意を追加

### Fixed

- [#1909] `MA Merge Armature` の配下に配置された `Bone Proxy` があるとビルドが失敗する問題を修正 (1.16.0 からのバグ)
- [#1879] 同期元のオブジェクトが `MA Replace Object` で置き換えられる場合、`Blendshape Sync` が正しく動作しない問題を修正
- [#1882] アバターのアニメーターを置き換える際、元のアニメーターのパラメータのデフォルト値が使用されていた問題を修正
- [#1904] `MA Scale Adjuster` のプレビュー処理の負荷を軽減

### Changed
- [#1880] `MA Merge Animator` の `アバターのWrite Defaults設定に合わせる` 設定をデフォルトでONにしました。

## [1.16.0] - [2026-02-04]

### Added
- [#1860] `MA Bone Proxy` で、他のBone ProxyやMerge Armature（あるいはその子）をターゲットとして指定できるようになりました。
- ヒューリスティックボーンマッパーで、小指ボーンのエイリアスとして「Pinky1.L」「Pinky2.L」「Pinky3.L」と「Pinky1.R」「Pinky2.R」「Pinky3.R」を追加しました

### Fixed
- [#1851] MMDワールドに関する幾つかのバグを修正
  - [#1850] MMDワールドでは、Reactive Componentが正しく動作しないバグを修正
  - `Merge Blend Tree` や `Merge Motion` で統合されるモーションがMMDワールドでは正しく動作しないバグを修正
  - 最初のレイヤーを`MA MMD Layer Control`でオプトインした場合、正しく処理されない場合があるバグを修正
- [#1845] `MA Bone Proxy` が無効化された GameObject 上で正しく動作しない場合がある問題を修正
- [#1856] `MA Bone Proxy` または `MA Merge Armature` の配下を元に設定した場合、`MA Blendshape Sync` が正しく動作しない問題を修正。
- [#1859] 特定のメッシュ構成で発生する例外を修正。
- [#1862] `MA Menu Item` のインスペクター表示を高速化
- [#1874] Scale が 1 以外のアーマチュアを使ったメッシュでは、`Mesh Cutter` が正しく動作しない問題を修正
- [#1872] メッシュが設定されていないSkinned Mesh Rendererがある場合、`Visible Head Accessory`の処理が失敗するバグを修正

### Changed
- [#1829] `Sync Parameter Sequence` が自動的に Library の中にパラメーターを保存するように変わったため、パラメーター
  アセットの指定が不要になった。
  - 別々のプラットフォームのパラメーター内容が異なるような結果になる場合はエラーになる。また、主要プラットホーム
    から他のプラットフォームへの一方通行の同期だけするようになった。
- [#1829] TextMeshPro のアセットポストプロセッサを無効化する。これによりビルド・プラットフォーム切り替え時間を短縮できる。

## [1.15.1] - [2025-12-06]

### Fixed
- [#1826] `MA Menu Item` のパラメーターが `MA Parameters` で制御される場合、値がゼロになるケースがある問題を修正
- [#1828] 非ヒューマノイドアバターに `MA Scale Adjuster` を使用した場合、ビルドが失敗するバグを修正。

## [1.15.0] - [2025-12-03]

### Added
- `MA Fit Preview` を追加！この機能で、アバターのコピーにポーズを撮らせたり、揺れものの動きをエディットモードで確認したりできます。
  - コンストレイントやPhysBoneの設定を変えて、リアルタイムでプレビューに反映できます
- [#1786] `MA Global Collider` を実装
  - @ZenithVal さんに提供していただきました新機能です！ 
- [#1769] VRCFury バージョン < 1.1250.0 がMesh CutterやShape Changer削除モードコンポーネントと一緒に存在する場合の警告を追加。これらの組み合わせは互換性がありません。
- [#1804] `IsAnimatorEnabled` という、VRChatの内部パラメーターに対応

### Fixed
- [#1791] `World Fixed Object` がついているオブジェクトのスケールを２倍にするバグを修正
- [#1778] `Vertex Filer - By Axis`をエディットモードのまま選択を変えた場合、操作ハンドルが消えたままになるバグを修正
- [#1799] `Convert Constraints` をつけて、コンストレイントを `Replace Object` で置き換えた場合、アニメーションが
修正されない問題を修正
- [#1808] プレビュー処理を高速化（特に、無効状態のアバターが多い場合）
- [#1812] `Scale Adjuster` でヒューマノイドリグのボーンの長さを変更できるようになりました
- [#1818] VRCSDK がプロジェクトにないときに発生するコンパイルエラーを修正
- [#1823] Reaction デバッガーで`MissingReferenceException`が発生することがある問題を修正

### Changed
- [#1784] `com.vrchat.avatars` の前提を外しました
- [#1776] 自分が操作しているメッシュの子として配置された `Mesh Cutter` が、動的に操作されているかの判定でその親
  メッシュのアニメーション操作を無視するように変更
    - この変更はパフォーマンス向上、およびVRChat以外のプラットホームでの利便性向上のためのものです。
- [#1815] 不要な場合でも、アニメーションで操作されるオブジェクトを削除しないように変更

## [1.14.3] - [2025-09-18]

### Fixed
- [#1767] `Vertex Filter By Axis` のインスペクターが編集モードの状態で閉じられたら、
  通常のギズモが消える問題を修正
- [#1766] アバターのレンダラーのスケール、回転、位置などが初期値からズレた場合、`Vertex Filter By Axis` のプレビューが正しく
表示されない問題を修正

## [1.14.2] - [2025-09-17]

### Fixed
- [#1765] アニメーターパラメーターを Float に補正する際に、一部のParameter Driverが正しい動作をしない問題を修正

## [1.14.1] - [2025-09-15]

### Fixed
- [#1761] 一部のジェネリックアバターがアップロードできない問題を修正

## [1.14.0] - [2025-09-13]

### Added
- [#1667] `Mesh Cutter` を実装 - メッシュの一部を削除または非表示にできるコンポーネントです。
    - 頂点フィルター `By Bone`、`By Blendshape`, `By Axis` と `By Mask` (#1651) を実装
- [#1697] `ModularAvatarMergeArmature.GetBonesMapping` APIを公開
- [#1601] MA MMD Layer Control を使用時に WriteDefaults OFF のステートを含むレイヤーがある場合の警告を追加

### Fixed
- [#1675] レイヤー０になったレイヤーで、MMD Layer Controlを使ってMMD処理を受けるようにした場合、正しく動作しない問題を修正
- [#1670] 一部の場合、生成したメッシュがObjectRegistryに登録されないバグを修正
- [#1704] インデックス形式が16ビットのメッシュから頂点を削除する際に例外が発生するバグを修正
- [#1713] 一部のメッシュが `Shape Changer` の削除モードで正しく処理されない問題を修正
- [#1715] `Shape Changer` や `Mesh Cutter` を使うと頂点色データがメッシュから完全に消される問題を修正
- [#1719] 直接インスペクターで値を変更した場合、`Scale Adjuster` が子オブジェクトの位置を調整しなかった問題を修正
- [#1726] 統合中にパラメーターの型が調整される場合、`Parameter Driver` が正しく動作しなくなる問題を修正
- [#1728] `Menu Item` そのものに Reactive Component がついてないものの、その子に RC がついている場合に正しく動作しないバグを修正
- [#1732] 完全に固定状態ののReactive ComponentがFXアニメーターより優先度が低い問題を修正
- [#1750] `Head Chop` コンポーネントを作りすぎて、ビルドの失敗につながる場合がある問題を修正

### Changed
- [#1705] VRChat以外のプラットホームでも、リアクティブコンポーネントの初期状態を適用するように変更
- [#1729] `Set` 指定の `Shape Changer` が前の `Delete` 指定を上書きするように変更。1.13.xに入ってしまった、意図しない
  互換性のない仕様変更を元に戻す変更です。
- [#1732] 以前の Modular Avatar のバージョンでは、完全に固定された（常にアクティブ）なReactive Componentが、FXレイヤー
  より優先されませんでしたが、この仕様はバグです。このバージョンで修正し、常にFXレイヤーより優先されるようになったので、
  一部のアバターでは挙動が変わる可能性があります。

## [1.13.4] - [2025-08-15]

### Fixed
- [#1682] `ModularAvatarMenuItem`操作時に`NullReferenceException `が発生する可能性がある問題を修正
  (@Tliks さんによる修正) 
- [#1683] 頭ボーンの配下をルートボーンとして設定したレンダラーで、メッシュのバウンディングボックスがズレる問題を修正
  (@ReinaS-64892 さんによる修正)

## [1.13.3] - [2025-08-14]

### Fixed

- [#1679] `MA Shape Changer` の削除モードで、頭ボーン配下をルートボーンとして設定したメッシュが一人視点で表示されない問題を修正

## [1.13.2] - [2025-08-09]

### Fixed
- [#1671] 一部のワールドにおいて、Shape ChangerがVRChatのクラッシュを引き起こす可能性がある問題を修正

## [1.13.1] - [2025-08-02]

### Fixed
- [#1653] `Blendshape Sync`によりシーンが常に再描画されていた問題を修正
- [#1660] 削除されたブレンどシェイプが、VRChatのセーフティ設定によってアニメーションがブロックされているときに適用されない問題を修正

## [1.13.0] - [2025-07-12]

**注意**: このリリースには、`ModularAvatarMenuItem` の新しいポータブルAPIが含まれています。
これにより、将来的にメニューアイテムをVRChat以外のプラットフォームで使用できるようになります。
プラグインがメニューアイテムを生成する場合は、新しいAPIを使用するように更新することを推奨します。
なお、古いAPIは将来のリリースで非推奨となり、2.0 で廃止となる予定です。

### Added
- (実験的機能) VRC以外のプラットフォームのサポートを有効化
- [#1594] MA Informationで超過したパラメーター量も表示
- [#1604] `MA Material Swap` を実装
- [#1623] `MA Platform Filter` を実装
- [#1610] `Shape Changer` にしきい値設定を追加
- [#1629] Merge Animatorで統合されるアニメーターに破綻したレイヤー（ステートマシンが存在しないなど）を持つ場合、エラーを報告してビルドを続行するように変更
- [#1635] `ModularAvatarMenuItem` にAPIを追加し、VRChat以外のプラットフォームで Menu Item を生成できるようにしました。
- [#1596] MA Rename Collision Tags コンポーネントを追加
  - Contacts のタグ（Collision Tags）を MA Parameters の「名前を変更」や「自動リネーム」と同様にリネームできるコンポーネントです。

### Fixed
- [#1587] Mesh SettingsのGizmoが `親で指定されている時は継承、それ以外では設定` 設定のときに表示されない問題を修正
- [#1589] Merge AnimatorやMerge Motionコンポーネントのターゲットがnullの場合に `KeyNotFoundException` が発生する問題を修正
- [#1605] 複数の Material Setter が競合したときのプレビューがビルド結果と異なる問題を修正
- [#1632] `Blendshape Sync` が無効化されたオブジェクト上でエディターで動作しない問題を修正
- [#1633] `Blendshape Sync` がビルド時にアバターの初期状態に正しく適用されない問題を修正
- [#1634] プロジェクトにVRCSDKが存在しない場合のコンパイルエラーを修正

### Changed
- [#1608] [#1610] Shape Changerが、アニメーションされても完全に消す仕様になりました
- [#1636] `Write Defaults設定に合わせる` モードでは、`Merge Animator` がブレンドツリーのみを含むレイヤーに対して、
　Direct Blend Treesが含まれていない場合はWrite Defaultsを強制的にONにしなくなりました。

## [1.12.5] - [2025-04-14]

### Fixed
- [#1555] VRC Animator Play Audioが、Audio Sourceまでの絶対パスで設定されている場合に、相対パスのMerge Animator
  コンポーネントとマージされた場合、指定されたオブジェクトが存在しないことを検出し、参照を絶対パスとして扱うように修正
  - 対象のパスにオブジェクトがある場合は、相対パスとして扱われます。安定性向上のためMerge Animatorコンポーネントと同じ
  　指定方法を使用することをお勧めします。
- [#1558] Merge AnimatorでベースアバターのArmature内のTransformをアニメーションさせると壊れる問題を修正
- NDMFの依存バージョンを更新
  - VRChat Avatar Descriptor内のレイヤーが重複している場合、すべてのアニメーターコンテンツが無視される問題を修正
  - 起動時に発生する `NullReferenceException` を修正
  - AnimationIndex内の `NullReferenceException` を修正
  - アニメーションカーブのパスが複数回書き換えられると削除される問題を修正
  
## [1.12.4] - [2025-04-10]

### Fixed
- [#1552] Merge Blend Treeにて、メインアバターFXレイヤーと同じ名前のintやboolパラメーターがBlend Treeに含まれている場合、
  パラメーター型が修正されない問題を修正
- [#1553] リアクティブコンポーネントが生成するステートに、WD設定が正しくない問題を修正

### Changed
- [#1551] Merge Animatorは、遷移のない単一のstateを持つブレンドツリーのレイヤーに対して常にWDをONに設定します。
  - 一部、以前の挙動に依存したアセットとの互換性を向上させるための変更です。

## [1.12.3] - [2025-04-05]

### Fixed
- Additiveレイヤーの問題を修正（NDMFバージョンアップグレードによって修正）

### Changed
- [#1542] Merge Animatorは、アニメーションクリップを含む単一のstateを持つレイヤーに対してWD設定を一致させるが、
　    ブレンドツリーを含む場合は一致させないように変更されました。
  - これにより、1.12で導入された互換性の問題が修正されます（1.12.0では、単一のstateアニメーションクリップに対してWD設定
    と一致しないように変更されました）。

## [1.12.2] - [2025-04-03]

### Fixed
- [#1537] アニメーターパラメーターをアニメーションさせるカーブが、`Merge Motion` コンポーネントを使用して追加された場合、
  `Rename Parameters` によって更新されない問題を修正``

## [1.12.1] - [2025-04-02]

### Fixed
- [#1532] Modular Avatarが新しく作成したプロジェクトでコンパイラエラーを出す問題を修正

## [1.12.0] - [2025-04-01]

### Added
- CHANGELOGファイルを追加
- [#1482] `Merge Animator` に既存のアニメーターコントローラーを置き換える機能を追加
- [#1481] [World Scale Object](https://m-a.nadena.dev/ja/docs/reference/world-scale-object)を追加
- [#1489] [`MA MMD Layer Control`](https://modular-avatar.nadena.dev/docs/general-behavior/mmd)を追加

### Fixed
- [#1460] パラメーターアセットをMA Parametersにインポートするとき、ローカルのみのパラメーターが間違ってアニメーターのみ扱いになる問題を修正
- [#1489] `Merge Blend Tree` やリアクティブコンポーネントとMMDワールドの互換性の問題を修正。
  - 詳細は[ドキュメント](https://modular-avatar.nadena.dev/docs/general-behavior/mmd)を参照してください。
  - この動作を無効にするには、新しい `MA VRChat Settings` コンポーネントをアバターの適当なところに追加して、適切な設定を無効にしてください。
- [#1501] MA Parametersコンポーネントのテキスト入力欄を編集する際にUnityのキーボードショートカットが機能しない問題を修正
- [#1410] 同期レイヤー内のモーションオーバーライドがBone Proxy/Merge Armatureオブジェクトの移動に対して更新されない問題を修正
- [#1504] 一部の状況で内部の`DelayDisable`レイヤーが不要なオブジェクトを参照しないように変更
  - これにより、オブジェクトがアニメーションされているかどうかを追跡するAAOなどのツールとの互換性が向上します
- [#1508] テクスチャのサイズが4の倍数でない場合に、エクスプレッションメニューアイコンの自動圧縮が失敗する問題を修正
- [#1513] iOSビルドでエクスプレッションメニューアイコンの圧縮処理が壊れる問題を修正

### Changed
- [#1529] `MA Parameters` の自動リネームと `MA Menu Item` の自動パラメーター機能は、オブジェクトのパスに基づいて名前
  を割り当てるように変更されました。
  - `MA Sync Parameter Sequence` を使用している場合は、このバージョンに更新した後、SyncedParamsアセットを空にして、
    すべてのプラットフォームを再アップロードすることをお勧めします。
- [#1514] `Merge Blend Tree` は `Merge Motion (Blend Tree)` に改名され、アニメーションクリップにも対応するようになりました
- [#1476] ModularAvatarMergeAnimator と ModularAvatarMergeParameter を新しい NDMF API (`IVirtualizeMotion` と `IVirtualizeAnimatorController`) を使用するように変更
- [#1483] Merge Animator の 「アバターの Write Defaults 設定に合わせる」設定では、Additiveなレイヤー、および単一Stateかつ遷移のないレイヤー
　に対してはWrite Defaultsを調整しないように変更。
- [#1429] Merge Armature は、特定の場合にPhysBoneに指定されたヒューマノイドボーンをマージできるようになりました。
  - 具体的には、子ヒューマノイドボーンがある場合はPhysBoneから除外される必要があります。
- [#1437] Create Toggle for Selectionにおいて、複数選択時時に必要に応じてサブメニューを生成し、子としてトグルを生成するように変更されました。
- [#1499] `Object Toggle`で制御される`Audio Source`がアニメーションブロックされたときに常にアクティブにならないように、
    アニメーションがブロックされたときにオーディオソースを無効にするように変更。
- [#1502] `World Fixed Object` は `VRCParentConstraint` を使用するようになり、Androidビルドで使用可能になりました。

## それより前

GitHubのリリースページをご確認ください: https://github.com/bdunderscore/modular-avatar/releases
