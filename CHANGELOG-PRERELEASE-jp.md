# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

### Fixed
- [#2272] リアクティブコンポーネントのビルド時に、ステート名に含まれるピリオドに関する警告が表示される問題を修正。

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

### Fixed
- [#2270] `MA Blendshape Sync` のプレビューが、`MA Shape Changer`などの非破壊的なプレビューに応じて反応しない問題を修正。

## [1.20.0-rc.0] - [2026-12-13]

### Fixed
- [#2245] `VRC Raycast` のRoot TransformがMA Merge ArmatureでマージされるHumanoid Boneだった場合にMissingとなるのを修正
- [#2261] リアクティブコンポーネントを制御しない `MA Menu Item` で、明示的に指定したパラメーターが使用状況に表示されない問題を修正しました。
- [#2263] Unity 6000 で不要なエラーログが出力される原因の一つを修正しました。
- [#2266] `Mesh Cutter` の一部の処理が Burst でコンパイルされず、警告が出力される問題を修正しました。
- [#2267] `MA Visible Head Accessory` が一つの `VRCHeadChop` に過剰な数の Transform を登録する問題を修正しました。

### Changed
- [#2268] `MA Native Facial Tracking` のエディター UI を調整しました
- [#2261] VRCSDK 3.11.0-beta.1 以降では、`MA Menu Item` が自動作成する Int パラメーターに必要最小限のビット数を使うようになりました。

### Removed
- [#2260] VRCSDK 3.11.0以降を使用している場合、 `Sync Parameter Sequence` を廃止しました。このSDKバージョンだと、
  VRChat がパラメーターを名前基準で同期するため、このコンポーネントは不要になりました。

## [1.20.0-alpha.0] - [2026-12-07]

### Added
- [#2252] VRChat のネイティブフェイストラッキングシステムを設定できる `MA Native Facial Tracking` を追加しました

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

### Changed
- [#2240] SDK 3.10.6 以降では、`MA Reactive Move` の遷移時間を指定した移動に VRChat 標準のコンストレイント補間を使用します。

## [1.19.2-beta.0] - [2026-11-29]

### Fixed
- [#2238] Reactive Component の状態がすべて固定の場合、ミッシングパラメーターエラーが出る問題を修正

### Changed
- [#2236] Reactive Components がBlendTree実装から個別レイヤーで実装するように戻した。

## [1.19.1] - [2026-11-25]

### Fixed
- [#2229] リアクティブコンポーネントが生成するアニメーターがものすごく重くなる問題を修正

## [1.19.1-beta.0] - [2026-11-24]

### Added
- [#2227] Reactive Component の構造を書き出すデバッグ機能を追加

### Fixed
- [#2131] `MA Move Independently` と `MA Scale Adjuster` のプレビューが更新されなくなることがある `ArgumentException: negative length` を修正しました。

## [1.19.0] - [2026-11-18]

### Added
- [#2219] `MA Menu Item` の影響で Expression Parameters の初期値が上書きされる場合に注意を追加

### Fixed
- [#2218] 無効化した `MA Menu Installer` のメニューがインストールされてしまう問題を修正。
- [#2219] Parameter Introspection API が提供する初期値情報が実際の初期値と違うバグを修正

## [1.19.0-rc.3] - [2026-11-15]

### Fixed
- [#2217] `MA Parameters` で、同じパラメーターのデフォルト値未指定の設定が兄弟オブジェクトで先に処理されると、明示的なデフォルト値が失われる問題を修正。

### Changed
- [#2217] Menu Item が自動的に０の値を割り振られ、VRChat内でオフにできなくなってしまう不具合を修正。

## [1.19.0-rc.2] - [2026-11-13]

### Fixed
- [#2211] リアクティブコンポーネントの静止状態解決において、VRC Expression Parameters と FX レイヤーのパラメーター初期値が異なる場合、Expression Parametersの方を優先するように変更

## [1.19.0-rc.1] - [2026-11-12]

### Fixed
- [#2209] `MA Menu Item` が自動価に設定されて、なおかつパラメーターが VRC Expressions Parameters で設定された場合、
  間違ったデフォルト状態になる問題を修正。
- [#2209] Reactive Components のプレビューが、パラメータープロバイダーのデフォルト値と階層ごとのパラメーター名を反映しない問題を修正。

## [1.19.0-rc.0] - [2026-11-08]

### Added
- [#2204] 保存形式が変わっている可能性のあるプレリリース版を使っている場合、パッケージエクスポート画面に注意を追加。

### Changed
- [#2204] バージョン違い判定は、`x.y.0-prerelease` などのバージョンの場合、前のマイナーバージョンを必須バージョンとして記録するようになった。

## [1.19.0-beta.1] - [2026-11-08]

### Fixed
- [#2182] 同じメニューパラメーターを共有するリアクティブコンポーネントで、デフォルトではないメニュー項目が先に処理されると、アニメーション無効時の状態が不正になる問題を修正。
- [#2175] VRChat 向けビルドで、条件付きの `Mesh Cutter` および `Shape Changer`（削除モード）が動作しない問題を修正
- [#2149] 言語選択UIに繁体字のラベルが誤っていた問題を修正

### Changed
- [#2180] `MA Global Collider` は、指を置き換える手段に訴える前に、VRChat Physbone コライダーのグローバルコリジョン機能を活用するようになりました。

## [1.19.0-beta.0] - [2026-11-02]

### Added
- [#2188] `MA Parameters` でビット幅・符号の有無・補間時間を指定できる設定を追加
- [#2189] `MA Parameters` の接頭辞設定をContact ReceiverのAdvanced変数に対応
- [#2192] `MA Rename Collision Tags` に、collision tag用のパラメーターもリネームできるように変更

### Changed
- [#2189] `VRC Contact Receiver` の parameter は接頭辞設定の有無にかかわらずリネームされるように変更
- [#2189] 接頭辞設定の場合、同名の単一パラメーターも名前変更されるように変更（Contact対応のため）

## [1.19.0-alpha.3] - [2026-10-28]

### Fixed
- [#2175] VRChat 向けビルドで、条件付きの `Mesh Cutter` および `Shape Changer`（削除モード）が動作しない問題を修正

## [1.19.0-alpha.2] - [2026-10-17]

### Fixed
- [#2162] 非アクティブのリアクティブコンポーネントがMerge Motionの効果を上書きしてしまう問題を修正
- [#2170] FX アニメーターの他のステートが WD OFF でも、`Reactive Move` が Write Defaults=ON のステートを書き出す問題を修正
- [#2171] `Vertex Filter - By Mask` が三次元以上のUVチャンネルでエラーを出す問題を修正

## [1.19.0-alpha.1] - [2026-10-12]

### Added
- [#2146] `MA Reactive Move` を追加しました。条件に応じてオブジェクトのワールド位置、回転、スケールを別のオブジェクトに合わせられます。

### Fixed
- [#2153] `MA PhysBone Blocker` コンポーネント追加時に表示される不要なログの削除
- [#2156] `MA Scale Adjuster` の値をインスペクタで貼り付けた時に子オブジェクトの位置が更新されないのを修正

### Removed
- [#2122] 1.19.0-alpha.0に間違えて導入したパブリックAPIを幾つか非公開にした
- [#2146] `UnityObjectIDHelper` を Modular Avatar の公開APIから削除。このAPIは間違って公開されたもいので、
  拡張メソッドの衝突の原因になっていました。代わりに NDMF が公開している同名のクラスをご利用ください。

## [1.19.0-alpha.0] - [2026-09-01]

### Changed
- [#2095] Reactive Component の生成処理をブレンドツリー方式に刷新し、アニメーターの処理負荷を軽減するとともに、
  同じトリガーに対して複数の Reactive Component の反応タイミングがずれる問題を修正しました。
  - 互換性に関する注意：Reactive Component の反応タイミングが以前のバージョンからわずかに変わる場合があります。
  - 互換性に関する注意：VRCFury 1.1373 未満との共存はサポートされなくなりました。Modular Avatar を更新する前に
    VRCFury を更新してください。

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

## [1.18.0-rc.1] - [2026-07-26]

### Fixed
- [#2068] 過去の Modular Avatar のバージョンから移行する場合、 Blendshape Sync のカーブ設定が不正になるバグを修正

## [1.18.0-rc.0] - [2026-07-26]

### Added
- [#2060] 作成されたより古い Modular Avatar でアセットを利用する時に注意を出すようになりました。
  - なお、この機能は 1.19.x 以降で作成されたアセットが、1.18.x 以降で利用された場合に有効です。1.18.x より古いバージョンは
    バージョン不一致判定が入っていないため、注意を表示することができません。
- [#2062] `MA Move To` を追加

## [1.18.0-beta.1] - [2026-07-21]

### Breaking Changes
- [#2034] `MA Blendshape Sync` のマッピングが 0-1 の代わりに 0-100 の範囲で行われるように

### Added
- [#2054] `MA Merge Motion` のインスペクターを複数選択した編集に対応
- [#2051] 衣装のルートを示す `MA Outfit Root` を追加
- [#2051] ベースアバターの `MA Scale Adjuster` の値を衣装へコピーする機能を追加。この機能は
  `MA Outfit Root` または `MA Merge Armature` コンポーネントのインスペクターから使用できます。

### Fixed
- [#2034] `MA Blendshape Sync` が範囲外の値を扱う際の動作が一貫していなかった問題を修正
- [#2034] `MA Blendshape Sync` において、アニメーションカーブがマッピングのキーポイントをまたぐ場合に、必要なキーポイントが生成されない問題を修正
- [#2050] `Vertex Filter - By Axis` のプレビューが間違っている問題を修正
- [#2053] `Scale Adjuster` や `Mesh Cutter` のプレビュー安定性を改善

### Removed
- [#2034] `MA Blendshape Sync` の区分的に線形ではないマッピングのサポートを削除
  - 現在はすべてのカーブをキーポイント同士を直線で繋ぐ区分的に線形なカーブとして扱いますが、将来的に区分線形ではないカーブは異なる動作となる可能性があります。

## [1.18.0-beta.0] - [2026-06-29]

### Added
- [#2028] 自動 Int パラメーター値が VRChat の 0-255 範囲を超える場合に、範囲外の値を黙って割り当てる代わりに致命的なビルドエラーを報告する機能を追加
- [#2029] `Sync Parameter Sequence` で設定ミスがありそうな場合に注意を出す処理を追加
- [#2031] `Vertex Filter - By UV Tile` を追加
- [#2032] `Vertex Filter - By Mask` で、UVタイルの範囲を指定して頂点を選択できるようになった

### Fixed
- [#2025] Reactive Component の `IsConstantActive` 解析で、反転された定数条件が誤判定される問題を修正
- [#2024] メモリのデフラグ後に `Merge Armature` が一部の使用中スロットを見失い、トランスフォーム更新が不正になる場合がある問題を修正
- [#2023] マージ先の設定が不足している場合に `ModularAvatarMergeArmature.MapBone` で例外が発生しうる問題を修正
- [#2019] `Visible Head Accessory` のメッシュ処理が正しく行われない問題を修正
- [#2017] Reactive Component の処理で発生し得る例外を修正
- [#2026] `MA Blendshape Sync` のエディタープレビューで、バインディングのターゲットメッシュが欠落している場合に残りのバインディングが同期されなくなる問題を修正
- [#2027] 新しいルートボーンのスケールがゼロの軸を持つ場合にメッシュリターゲティングでゼロ除算が発生する問題を修正
- [#2027] Reactive Object の定数解析において、無効な条件グループが削除されないオフバイワンエラーを修正
- [#2028] `MA Merge Armature` のエディットモードポーズ同期処理に関する軽微な修正：
  - アーマチュアロックコントローラーの初期化が完了する前にコンポーネントが無効化された際の NullReferenceException を修正
  - メモリ使用率が最適でなくなる可能性のある問題を修正
- [#2028] `MA Bone Proxy` でエディットモード時の CPU 使用率が上昇する可能性のある問題を修正

## [1.18.0-alpha.1] - [2026-06-21]

### Added
- [#2006] `Sync Parameter Sequence` にデバッグログ機能を追加
- [#1987] 曲線を用いて、 `MA Blendshape Sync`の値をマッピングできるようになった

### Fixed
- [#2007] Unity 6000.0との互換性を改善
- [#1922] Reactive Component など、元のFXレイヤーの前にレイヤーが挿入される場合に、元の最初のFXレイヤーがMMDワールドで無効化されてしまう問題を修正
- [#2000] `MA Blendshape Sync` の値のマッピングの計算を正しいものに修正

## [1.18.0-alpha.0] - [2026-05-31]

### Added
- [#1987] 曲線を用いて、 `MA Blendshape Sync`の値をマッピングできるようになった
- [#2005] Vertex Filter で、三角面をすべての頂点がヒットしたとき、あるいは重点がヒットした時に選択できるようになった

### Fixed
- [#1947] オブジェクトが短距離移動する際に、Scale Adjusterのプレビューが更新されないバグを修正
- [#1994] `Mesh Cutter` のパフォーマンス向上（プレビュー、ビルド両方）

### Changed
- [#1980] 他のプラグインへの互換性向上のため、Mesh Deleterのプレビュー処理を調整

## [1.17.1] - [2026-05-14]

### Changed
- [#1981] `MA Floor Adjuster` の実行順を TexTransTools などの既存のNDMFプラグインの後に来るように調整

## [1.17.0] - [2026-05-11]

## [1.17.0-beta.1] - [2026-05-05]

### Added
- [#1974] `MA Parameters` が `VRCRaycast` に対応

### Fixed
- [#1973] ワールドプロジェクトへのインポート時にコンパイルエラーが発生する問題を修正

## [1.17.0-beta.0] - [2026-03-04]

### Added
- [#1919] ブレンドシェイプ選択ウィンドウで複数選択に対応（Shape Changer、Blendshape Sync、VF By Shape）
- [#1941] `MA Floor Adjuster` を追加
- [#1915] `MA Bone Proxy` に `スケールを合わせる` オプションを追加

### Fixed
- [#1936] インスペクターGUIでの `EditorGUI.showMixedValue` が使用後にリセットされない問題を修正しました（他のエディタ拡張に影響を与える可能性がありました）

### Changed
- [#1939] `Merge Motion` における、時間で変動する値がある場合に表示される注意は、ビルド後に現れるリポートからインスペクターUIに移動しました。

## [1.16.3-alpha.1] - [2026-02-23]

### Added
- [#1932] Expressions Menuのインスペクターが固まるVRCSDKのバグを迂回

### Fixed
- [#1926] 日本語版FAQページの改訂

## [1.16.3-alpha.0] - [2026-02-13]

### Added
- [#1924] メニュー描画時間に時間制限を設けた（一時的なデバッグ処置です）

### Fixed
- [#1921] `MA Merge Blend Tree` で非定数のカーブが含まれるクリップを検出する際の誤検出を修正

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
- ヒューリスティックボーンマッパーで、小指ボーンのエイリアスとして「Pinky1.L」「Pinky2.L」「Pinky3.L」と「Pinky1.R」「Pinky2.R」「Pinky3.R」を追加しました

## [1.16.0-rc.2] - [2026-02-01]

### Fixed
- [#1872] メッシュが設定されていないSkinned Mesh Rendererがある場合、`Visible Head Accessory`の処理が失敗するバグを修正

- [#1874] Scale が 1 以外のアーマチュアを使ったメッシュでは、`Mesh Cutter` が正しく動作しない問題を修正

## [1.16.0-rc.1] - [2026-01-29]

### Fixed

- [#1870] `MA Bone Proxy` が Merge Armatureのマージ先ボーンに追加された場合、Merge Armatureで統合されたオブジェクトが
  Bone Proxyの移動先に移動しない問題を修正  (AvatarPoseSystem が壊れたバグの修正です)

## [1.16.0-rc.0] - [2026-01-19]

### Added

- [#1860] `MA Bone Proxy` で、他のBone ProxyやMerge Armature（あるいはその子）をターゲットとして指定できるようになりました。

### Fixed
- [#1853] `Sync Parameter Sequence` の新しい実装における、複数のバグを修正
- [#1851] MMDワールドに関する幾つかのバグを修正
  - [#1850] MMDワールドでは、Reactive Componentが正しく動作しないバグを修正
  - `Merge Blend Tree` や `Merge Motion` で統合されるモーションがMMDワールドでは正しく動作しないバグを修正
  - 最初のレイヤーを`MA MMD Layer Control`でオプトインした場合、正しく処理されない場合があるバグを修正
- [#1845] `MA Bone Proxy` が無効化された GameObject 上で正しく動作しない場合がある問題を修正
- [#1856] `MA Bone Proxy` または `MA Merge Armature` の配下を元に設定した場合、`MA Blendshape Sync` が正しく動作しない問題を修正。
- [#1859] 特定のメッシュ構成で発生する例外を修正。
- [#1862] `MA Menu Item` のインスペクター表示を高速化

## [1.16.0-alpha.0] - [2025-12-07]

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

### Fixed
- [#1823] Reaction デバッガーで`MissingReferenceException`が発生することがある問題を修正

## [1.15.0-rc.2] - [2025-11-21]

### Fixed
- [#1818] VRCSDK がプロジェクトにないときに発生するコンパイルエラーを修正

## [1.15.0-rc.1] - [2025-11-19]

### Fixed
- [#1812] `Scale Adjuster` でヒューマノイドリグのボーンの長さを変更できるようになりました
- [#1813] `Fit Preview`で自分以外のトランスフォームを指定するPhysBoneを再生しない場合がある問題を修正
- [#1814] 選択アバターを変えた後に `Fit Preview` が動作しなくなるバグを修正
- [#1814] 間違ってオブジェクトを削除してしまう事故を防止するため、`Fit Preview` ウィンドウで DEL キーを無効化

### Changed
- [#1815] 不要な場合でも、アニメーションで操作されるオブジェクトを削除しないように変更

## [1.14.4-beta.5] - [2025-11-16]

### Added
- [#1804] `IsAnimatorEnabled` という、VRChatの内部パラメーターに対応

### Fixed
- [#1808] プレビュー処理を高速化（特に、無効状態のアバターが多い場合）

## [1.14.4-beta.4] - [2025-11-04]

### Added
- [#1769] VRCFury バージョン < 1.1250.0 がMesh CutterやShape Changer削除モードコンポーネントと一緒に存在する場合の警告を追加。これらの組み合わせは互換性がありません。
- [#1786] `MA Global Collider` を実装

### Fixed
- [#1799] `Convert Constraints` をつけて、コンストレイントを `Replace Object` で置き換えた場合、アニメーションが
  修正されない問題を修正

- [#1778] `Vertex Filer - By Axis`をエディットモードのまま選択を変えた場合、操作ハンドルが消えたままになるバグを修正

### Changed
- [#1784] `com.vrchat.avatars` の前提を外しました
- `MA Fit Preview` のパフォーマンス向上
- [#1776] 自分が操作しているメッシュの子として配置された `Mesh Cutter` が、動的に操作されているかの判定でその親
  メッシュのアニメーション操作を無視するように変更
    - この変更はパフォーマンス向上、およびVRChat以外のプラットホームでの利便性向上のためのものです。

## [1.14.4-beta.3] - [2025-10-27]

### Fixed
- [#1791] `World Fixed Object` がついているオブジェクトのスケールを２倍にするバグを修正
- [#1794] 一度も保存されていないシーンが開いていると `Fit Preview` が動作しない問題を修正

### Changed
- [#1794] 元アバターのボーンが選択されている状態で、 `Fit Preview` の操作ハンドルがクローンされたアバターの該当
ボーンを操作するようになった。
- [#1794] 元のアバターが選択されている場合、 `Fit Preview` のウィンドウにギズモが非表示になるように変更

## [1.14.4-beta.2] - [2025-10-10]

### Removed
- [#1774] `Tools -> Activate PBs` を削除。この項目は初期のテストスクリプトで、含む予定のない項目でした。

## [1.14.4-beta.1] - [2025-09-24]

### Added
- `MA Fit Preview` を追加！この機能で、アバターのコピーにポーズを撮らせたり、揺れものの動きをエディットモードで確認したりできます。
    - コンストレイントやPhysBoneの設定を変えて、リアルタイムでプレビューに反映できます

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

## [1.14.0-rc.2] - [2025-09-11]

### Added
- [#1743] `VF By Mask` が、Read-Writeがついていないマスクテクスチャにも対応しました。
- [#1755] Mask Texture Editor が導入されていない場合、`VF By Mask`のインスペクターにヒントを表示

## [1.14.0-rc.1] - [2025-09-09]

### Added
- [#1743] `VF By Mask` が、Read-Writeがついていないマスクテクスチャにも対応しました。

### Fixed

- [#1753] `Vertex Filter By Axis` と `Scale Adjuster` を併用する場合、プレビューとビルドの結果が異なる問題を修正
- [#1750] `Head Chop` コンポーネントを作りすぎて、ビルドの失敗につながる場合がある問題を修正
- [#1751] `Scale Adjuster` でボーンのスケールをゼロにした場合、例外が発生し、子オブジェクトの位置関係が保持できない問題を修正

## [1.14.0-rc.0] - [2025-09-07]

### Added
- [#1740] `VR By Shape` に、一つのコンポーネントで複数のブレンドシェープを選択できるように変更
  - 注意：以前のベータで作成されたデータとの互換性が損なわれます。 
- [#1738] `Mesh Cutter` に複数の頂点フィルターをつけた場合、そのどれか一つでも選択された頂点をすべて消す設定を追加

### Fixed
- [#1739] `Mesh Cutter` のプレビュー処理を軽量化

## [1.14.0-beta.2] - [2025-09-02]

### Fixed
- [#1726] 統合中にパラメーターの型が調整される場合、`Parameter Driver` が正しく動作しなくなる問題を修正
- [#1728] `Menu Item` そのものに Reactive Component がついてないものの、その子に RC がついている場合に正しく動作しないバグを修正
- [#1732] 完全に固定状態ののReactive ComponentがFXアニメーターより優先度が低い問題を修正

### Changed
- [#1729] `Set` 指定の `Shape Changer` が前の `Delete` 指定を上書きするように変更。1.13.xに入ってしまった、意図しない
  互換性のない仕様変更を元に戻す変更です。
- [#1732] 以前の Modular Avatar のバージョンでは、完全に固定された（常にアクティブ）なReactive Componentが、FXレイヤー
  より優先されませんでしたが、この仕様はバグです。このバージョンで修正し、常にFXレイヤーより優先されるようになったので、
  一部のアバターでは挙動が変わる可能性があります。

## [1.14.0-beta.1] - [2025-08-30]

### Fixed
- [#1721] 複数の `Shape Changer` や `Mesh Cutter` が同じメッシュに適用された場合、一部の頂点が正しく削除されない場合が
あるバグを修正

## [1.14.0-beta.0] - [2025-08-29]

### Added
- [#1667] `Mesh Cutter` を実装 - メッシュの一部を削除または非表示にできるコンポーネントです。
    - 頂点フィルター `By Bone`、`By Blendshape`, `By Axis` と `By Mask` (#1651) を実装
- [#1697] `ModularAvatarMergeArmature.GetBonesMapping` APIを公開
- [#1601] MA MMD Layer Control を使用時に WriteDefaults OFF のステートを含むレイヤーがある場合の警告を追加

### Fixed
- [#1670] 一部の場合、生成したメッシュがObjectRegistryに登録されないバグを修正
- [#1671] 一部のワールドにおいて、Shape ChangerがVRChatのクラッシュを引き起こす可能性がある問題を修正
- [#1679] `MA Shape Changer` の削除モードで、頭ボーン配下をルートボーンとして設定したメッシュが一人視点で表示されない問題を修正
- [#1682] `ModularAvatarMenuItem`操作時に`NullReferenceException `が発生する可能性がある問題を修正
  (@Tliks さんによる修正)
- [#1683] 頭ボーンの配下をルートボーンとして設定したレンダラーで、メッシュのバウンディングボックスがズレる問題を修正
  (@ReinaS-64892 さんによる修正)
- [#1675] レイヤー０になったレイヤーで、MMD Layer Controlを使ってMMD処理を受けるようにした場合、正しく動作しない問題を修正
- [#1704] インデックス形式が16ビットのメッシュから頂点を削除する際に例外が発生するバグを修正
- [#1713] 一部のメッシュが `Shape Changer` の削除モードで正しく処理されない問題を修正
- [#1715] `Shape Changer` や `Mesh Cutter` を使うと頂点色データがメッシュから完全に消される問題を修正
- [#1719] 直接インスペクターで値を変更した場合、`Scale Adjuster` が子オブジェクトの位置を調整しなかった問題を修正

### Changed
- [#1705] VRChat以外のプラットホームでも、リアクティブコンポーネントの初期状態を適用するように変更

## [1.13.1] - [2025-08-02]

### Fixed
- [#1653] `Blendshape Sync`によりシーンが常に再描画されていた問題を修正
- [#1660] 削除されたブレンどシェイプが、VRChatのセーフティ設定によってアニメーションがブロックされているときに適用されない問題を修正

## [1.13.0] - [2025-07-12]

## [1.13.0-rc.1] - [2025-07-10]

### Added
- [#1642] `MA Material Swap` にクイックスワップモードを追加
- [#1635] `ModularAvatarMenuItem` にAPIを追加し、VRChat以外のプラットフォームで Menu Item を生成できるようにしました。

### Fixed
- [#1640] `MA Material Swap`が一部の状況で動作しない問題を修正
- [#1641] Material Swap の監視を修正
- [#1641] Material Swap にマテリアルをドラッグした際、マテリアルの置換先が空になるのを修正

## [1.13.0-rc.0] - [2025-07-06]

### Added
- [#1596]MA Rename Collision Tags コンポーネントを追加
  - Contacts のタグ（Collision Tags）を MA Parameters の自動リネームのようにユニークな名前にリネームできるようになりました

### Fixed
- [#1634] プロジェクトにVRCSDKが存在しない場合のコンパイルエラーを修正

### Changed
- [#1636] `Write Defaults設定に合わせる` モードでは、`Merge Animator` がブレンドツリーのみを含むレイヤーに対して、
　Direct Blend Treesが含まれていない場合はWrite Defaultsを強制的にONにしなくなりました。

## [1.13.0-beta.1] - [2025-07-03]

### Added
- [#1610] `Shape Changer` にしきい値設定を追加
- [#1629] Merge Animatorで統合されるアニメーターに破綻したレイヤー（ステートマシンが存在しないなど）を持つ場合、エラーを報告してビルドを続行するように変更

### Fixed
- [#1632] `Blendshape Sync` が無効化されたオブジェクト上でエディターで動作しない問題を修正
- [#1633] `Blendshape Sync` がビルド時にアバターの初期状態に正しく適用されない問題を修正

### Changed
- [#1608] [#1610] Shape Changerが、アニメーションされても完全に消す仕様になりました

## [1.13.0-beta.0] - [2025-06-21]

### Added
- [#1594] MA Informationで超過したパラメーター量も表示
- [#1604] `MA Material Swap` を実装
- [#1620] `MA Material Swap` の Inspector にマテリアル選択ボタンを追加
- [#1623] `MA Platform Filter` を実装

### Fixed
- [#1587] Mesh SettingsのGizmoが `親で指定されている時は継承、それ以外では設定` 設定のときに表示されない問題を修正
- [#1589] Merge AnimatorやMerge Motionコンポーネントのターゲットがnullの場合に `KeyNotFoundException` が発生する問題を修正
- [#1605] 複数の Material Setter が競合したときのプレビューがビルド結果と異なる問題を修正

## [1.13.0-alpha.2] - [2025-04-14]

### Fixed
- [#1558] Merge AnimatorでベースアバターのArmature内のTransformをアニメーションさせると壊れる問題を修正

## [1.13.0-alpha.1] - [2025-04-10]

### Fixed
- [#1552] Merge Blend Treeにて、メインアバターFXレイヤーと同じ名前のintやboolパラメーターがBlend Treeに含まれている場合、
  パラメーター型が修正されない問題を修正
- [#1553] リアクティブコンポーネントが生成するステートに、WD設定が正しくない問題を修正
- [#1555] VRC Animator Play Audioが、Audio Sourceまでの絶対パスで設定されている場合に、相対パスのMerge Animator
    コンポーネントとマージされた場合、指定されたオブジェクトが存在しないことを検出し、参照を絶対パスとして扱うように修正
  - 対象のパスにオブジェクトがある場合は、相対パスとして扱われます。安定性向上のためMerge Animatorコンポーネントと同じ
  　指定方法を使用することをお勧めします。

### Changed
- [#1551] Merge Animatorは、遷移のない単一のstateを持つブレンドツリーのレイヤーに対して常にWDをONに設定します。
  - 一部、以前の挙動に依存したアセットとの互換性を向上させるための変更です。

## [1.13.0-alpha.0] - [2025-04-08]

### Added
- (実験的機能) VRC以外のプラットフォームのサポートを有効化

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

### Fixed
- [#1531] lylicalInventoryとの互換性問題を修正

### Changed
- [#1530] `MA Menu Item`の自動パラメーター機能も、オブジェクトのパスに基づいて名前を割り当てるようになりました。

## [1.12.0-rc.1] - [2025-03-28]

### Added
- [#1524] MMDワールド対応をアバター全体で無効にする機能を追加

### Fixed
- [#1522] `Convert Constraints` がアニメーション参照を変換できない問題を修正
- [#1528] `Merge Animator` が `アバターのWrite Defaults設定に合わせる` 設定を無視し、常に合わせてしまう問題を修正

### Changed
- [#1529] `MA Parameters` の自動リネームは、オブジェクトのパスに基づいて新しい名前を割り当てるように変更されました。これにより、
  `MA Sync Parameter Sequence` との互換性が向上します。
  - `MA Sync Parameter Sequence` を使用している場合は、このバージョンに更新した後、SyncedParamsアセットを空にして、
    すべてのプラットフォームを再アップロードすることをお勧めします。

## [1.12.0-rc.0] - [2025-03-22]

### Fixed
- [#1508] テクスチャのサイズが4の倍数でない場合に、エクスプレッションメニューアイコンの自動圧縮が失敗する問題を修正
- [#1513] iOSビルドでエクスプレッションメニューアイコンの圧縮が壊れる問題を修正

### Changed
- [#1514] `Merge Blend Tree` は `Merge Motion (Blend Tree)` に改名され、アニメーションクリップにも対応するようになりました

## [1.12.0-beta.0] - [2025-03-17]

### Added
- [#1497] CHANGELOGをドキュメンテーションサイトに追加
- [#1482] `Merge Animator` に既存のアニメーターコントローラーを置き換える機能を追加
- [#1481] [World Scale Object](https://m-a.nadena.dev/dev/ja/docs/reference/world-scale-object)を追加
- [#1489] [`MA MMD Layer Control`](https://modular-avatar.nadena.dev/docs/general-behavior/mmd)を追加

### Fixed
- [#1492] 前回のプレリリースでアイコンとロゴアセットが間違っていた問題を修正
- [#1501] MA Parametersコンポーネントのテキスト入力欄を編集する際にUnityのキーボードショートカットが機能しない問題を修正
- [#1410] 同期レイヤー内のモーションオーバーライドがBone Proxy/Merge Armatureオブジェクトの移動に対して更新されない問題を修正
- [#1504] 一部の状況で内部の`DelayDisable`レイヤーが不要なオブジェクトを参照しないように変更
  - これにより、オブジェクトがアニメーションされているかどうかを追跡するAAOなどのツールとの互換性が向上します

### Changed
- [#1483] Merge Animator の 「アバターの Write Defaults 設定に合わせる」設定では、Additiveなレイヤー、および単一Stateかつ遷移のないレイヤー
　に対してはWrite Defaultsを調整しないように変更。
- [#1429] Merge Armature は、特定の場合にPhysBoneに指定されたヒューマノイドボーンをマージできるようになりました。
  - 具体的には、子ヒューマノイドボーンがある場合はPhysBoneから除外される必要があります。
- [#1437] Create Toggle for Selectionにおいて、複数選択時時に必要に応じてサブメニューを生成し、子としてトグルを生成するように変更されました。
- [#1499] `Object Toggle`で制御される`Audio Source`がアニメーションブロックされたときに常にアクティブにならないように、
  アニメーションがブロックされたときにオーディオソースを無効にするように変更。
- [#1489] `Merge Blend Tree` やリアクティブコンポーネントとMMDワールドの互換性の問題を修正。
  詳細は[ドキュメント](https://modular-avatar.nadena.dev/docs/general-behavior/mmd)を参照してください。
- [#1502] `World Fixed Object` は `VRCParentConstraint` を使用するようになり、Androidビルドで使用可能になりました。

## [1.12.0-alpha.2] - [2025-03-10]

### Added
- Added CHANGELOG files

### Changed
- [#1476] ModularAvatarMergeAnimator と ModularAvatarMergeParameter を新しい NDMF API (`IVirtualizeMotion` と `IVirtualizeAnimatorController`) を使用するように変更

## Older versions

Please see CHANGELOG.md
