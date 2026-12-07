# Native Facial Tracking

![MA Native Facial Tracking のインスペクター](native_ft.png)

`MA Native Facial Tracking` コンポーネントでは、VRChat のネイティブフェイストラッキングに連動してブレンドシェイプを動かすように設定できます。

## いつ使うの？

VRChat のネイティブフェイストラッキングでアバターのブレンドシェイプを動かしたいときに使います。
顔の動きを顔のメッシュに直接反映するだけでなく、動物の耳を動かすなど、ほかのブレンドシェイプの制御にも使えます。

## 使わなくてもいい場合は？

現在、このコンポーネントは VRChat アバターにのみ対応しています。対応範囲は今後拡張される可能性があります。

# コンポーネントの使い方

`MA Native Facial Tracking` の設定項目は、VRChat の Avatar Descriptor の設定項目とほぼ同じです。
各項目の詳細は、[VRChat のドキュメント](https://creators.vrchat.com/avatars/face-tracking/)を参照してください。

デフォルトでは、Modular Avatar はフェイストラッキング用のメッシュ、ブレンドシェイプセット、パラメーター動作を Avatar Descriptor の既存の設定に追加します。
「元のアバター設定をクリア」を有効にすると、Avatar Descriptor の既存のフェイストラッキング設定を取り除き、アバター上の `MA Native Facial Tracking` コンポーネントの設定で置き換えます。

「Eye Gaze」と「Viseme Dampening」が「上書きしない」の場合は、Avatar Descriptor の該当する設定を変更しません。それ以外の場合は、コンポーネントで指定した設定で上書きします。
同様に、「Use Native Tracking Visemes」と「Use All Tracking Keys」は、有効にした場合のみ Avatar Descriptor の設定を変更します。

「Avatar Descriptor との設定のコピー」では、「Avatar Descriptor からコピー」でフェイストラッキング設定一式をコンポーネントに取り込めます。逆に、「Avatar Descriptor に適用」でコンポーネントの設定一式を Avatar Descriptor に反映できます。
これを使うと、既存のフェイストラッキング設定をコンポーネントに切り出せます。
