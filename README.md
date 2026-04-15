① 概要
UnityとLaravelを用いたリアルタイム配信支援ツールのプロトタイプです。
WebSocket通信を利用し、Laravel側から送信されたイベントをUnityで受信し、
字幕表示や効果音再生をリアルタイムに行います。

② 背景・目的
配信中のコメントや演出をリアルタイムに制御する仕組みに興味を持ち、
Webとゲームエンジンを連携したシステムの理解を目的として開発しました。

③ システム構成
[ブラウザ] → [Laravel] → [WebSocket(Reverb)] → [Unity]

・Laravel：イベント送信（cue.fired）
・WebSocket：リアルタイム配信
・Unity：受信してUI表示（TextMeshPro）＋SE再生

④ 技術スタック
・Backend：Laravel / Laravel Reverb（WebSocket）
・Frontend：Unity（C#）
・通信：WebSocket（NativeWebSocket）
・UI：TextMeshPro

⑤ 実装機能（できたこと）
・Laravelからイベント（cue.fired）を送信
・WebSocket経由でUnityへリアルタイム配信
・Unityでイベント受信
・字幕（TextMeshPro）の動的更新
・効果音の再生

⑥ 工夫した点（最重要）
・Unity側でWebSocketを常時接続し、リアルタイム性を確保
・イベント設計をシンプルにし、拡張しやすい構造にした
・TextMeshProの日本語対応としてフォントアセットをDynamic設定にした

⑦ 課題・未実装
・管理画面（UI）からの操作機能が未実装
・大量同時接続時の負荷検証が未実施
・エラーハンドリングの強化が必要
・会社PCの制約により開発継続が困難になった

⑧ 今後の改善 
・配信管理画面の実装
・複数クライアント対応
・パフォーマンス改善（負荷テスト）
・イベントの種類追加（アニメーション・エフェクト）
