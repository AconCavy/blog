---
sessionId: session-261230-192506-flzf
---

# Requirements

### 目的
`Blog.Markdown`の解析実装を責務ごとに整理し、ファイルだけでなくディレクトリと名前空間も解析領域に沿って構成する。公開API、AST、Markdown解析結果は維持する。

### 対象と対象外
- 対象: ブロック解析とインライン解析を専用ディレクトリ／名前空間へ整理し、巨大な実装ファイルを責務別に分割する。
- 対象: 必要な`partial`宣言、利用側のusing、埋め込み文字参照リソース設定の調整。
- 対象外: Markdown構文仕様、AST/API、GFMオプション、HTMLレンダラー、テスト期待値の変更。
- `MarkdownParser.cs`を唯一の公開解析入口とし、`Markdown.cs`の重複ファサードは削除する。公開AST要素型は`MarkdownElements.cs`へ抽出し、`Syntax.cs`には設定と文書契約を維持する。

# Technical Design

### 現状
`MarkdownParser.cs`は公開解析入口として入力検証と`BlockParser`生成を担い、`Markdown.cs`は同じ処理へ委譲するだけの重複ファサードであるため削除対象とする。公開ASTと設定は`Syntax.cs`、名前付き文字参照データは`entities.json`で定義され、プロジェクトファイルが論理名`Blog.Markdown.entities.json`で埋め込んでいる。

`BlockParser.cs`は約750行のトップレベル型で、ブロック振り分け、段落・コード・HTML、引用・リスト、GFM表、参照定義、行/インデント処理、インライン解決を保持している。`InlineMarkdownParser.cs`は解析入口を担い、独立した`InternalParser`が1回分の状態、走査、リンク/画像、デリミタ、HTML/autolink、文字参照処理を担う。

### 配置と名前空間
解析領域を物理ディレクトリと名前空間の両方で表す。部分クラスは型同一性のため同じ名前空間に置き、機能ごとのファイルだけを各ディレクトリにまとめる。

```text
src/Blog.Markdown/
  Parsing/
    Blocks/                         namespace Blog.Markdown.Parsing.Blocks
      BlockParser.cs
      Quote.cs
      Lists.cs
      Tables.cs
      References.cs
    Inlines/                        namespace Blog.Markdown.Parsing.Inlines
      InlineMarkdownParser.cs
      InternalParser.cs
      CodeSpans.cs
      LineBreaks.cs
      Links.cs
      Delimiters.cs
      HtmlEntities.cs
      entities.json
      entities.NOTICE.md
  MarkdownParser.cs                 namespace Blog.Markdown
  MarkdownElements.cs               namespace Blog.Markdown (AST element types)
  Syntax.cs                         namespace Blog.Markdown (options and document)
```

各ファイルの責務は次のとおり。
- `BlockParser.cs`: 入力正規化、ブロック振り分け、共通のブロック判定・行処理とインライン解決。
- `Quote.cs`: 同じ`BlockParser`部分クラスとして、引用ブロックと引用マーカーの解析を扱う。
- `Lists.cs`: 同じ`BlockParser`部分クラスとして、リスト項目、マーカー判定、リスト種別の照合を扱う。
- `Tables.cs` / `References.cs`: 同じ`BlockParser`部分クラスとして、GFM表と参照リンク定義の解析を扱う。
- `InlineMarkdownParser.cs`: インライン解析入口、静的補助処理、`InternalParser`の生成。
- `InternalParser.cs`: 1回分のインライン解析状態と走査制御。部分ファイルから共有するため`internal sealed partial class`とする。
- `CodeSpans.cs` / `LineBreaks.cs`: 同じ`InternalParser`部分クラスとして、コードスパンと改行の解析を扱う。
- `Links.cs` / `Delimiters.cs`: 同じ`InternalParser`部分クラスとして、リンク・画像・参照リンクと強調・取り消し線の解決、および専用状態型を扱う。
- `HtmlEntities.cs`: 同じ`InternalParser`部分クラスとして、HTML/autolink、文字参照のデコードと埋め込みデータの読み込みを扱う。

### 設計判断
- ブロック側の部分ファイルには`Blog.Markdown.Parsing.Blocks`、インライン側には`Blog.Markdown.Parsing.Inlines`を使用し、`MarkdownParser.cs`を唯一の公開解析入口として維持する。内部の`BlockParser`参照とブロック側からのインラインパーサー呼び出しに必要なusingのみ更新する。
- ブロック側の行カーソルと参照辞書は`BlockParser`に集約する。インライン側の走査状態とデリミタ／ブラケット状態は相互依存するため、`InternalParser`の部分クラスとして関連ファイルにまとめ、解析入口から設定・参照辞書のみを渡す。
- `entities.json`と帰属表示をインライン解析のデータ領域へまとめる場合、`.csproj`の埋め込み指定を更新し、実行時に参照する論理名`Blog.Markdown.entities.json`を維持する。

### 解析フロー
`MarkdownParser`は公開入口のまま、ブロック処理が必要なインライン解析を呼び出し、ASTを返す。HTML生成は引き続き`Blog.Generator`が担当する。

```mermaid
graph LR
  API[MarkdownParser facade] --> Block[Parsing.Blocks BlockParser]
  Block --> Inline[Parsing.Inlines InlineMarkdownParser]
  Inline --> AST[Blog.Markdown AST]
```

# Validation

### 確認方法
- `tests/Blog.Markdown.Tests`を実行し、AST要素、設定、各構文の振る舞いが分割前から変わらないことを確認する。
- `tests/Blog.Generator.Tests`の672例および公開仕様例テストを実行し、リファクタリングによる追加差分がないことを確認する。既存の実装差異を隠すためにfixtureや期待値を変更しない。
- `dotnet build Blog.sln`で新しい名前空間、`GeneratedRegex`を含む部分型、埋め込み文字参照リソースを確認する。
- 変更範囲が解析ソースの移動・分割、using、プロジェクト内リソース設定に限られ、公開API・AST・レンダラーに変更がないことを確認する。

# Delivery Steps

### ✓ Step 1: ブロック解析を専用ディレクトリと名前空間へ整理
ブロック解析の実装が`Parsing/Blocks`に集約され、公開入口から同じASTを返す。
- `BlockParser.cs`と責務別ファイルを`src/Blog.Markdown/Parsing/Blocks/`へ配置し、名前空間を`Blog.Markdown.Parsing.Blocks`にそろえる。
- ブロック振り分け・段落・コード/HTML処理を本体に残し、引用/リスト、GFM表、参照定義を`Containers.cs`、`Tables.cs`、`References.cs`へ分割する。各ファイル内の型は同じ`BlockParser`部分クラスとする。
- `MarkdownParser.cs`の内部型参照と必要なusingを更新し、共有状態の可視性を最小限に保つ。
- Markdown ASTテストとGFM仕様例でブロック処理の既存結果を確認する。

### ✓ Step 2: インライン解析と文字参照データを専用領域へ整理
インライン解析が`Parsing/Inlines`に集約され、GFM／AST契約とサイト出力の挙動が維持される。
- `InlineMarkdownParser`の実装を`src/Blog.Markdown/Parsing/Inlines/`へ移し、名前空間を`Blog.Markdown.Parsing.Inlines`にする。ブロック側呼び出しを更新する。
- リンク/画像、デリミタ、HTML/autolink・文字参照処理を`Links.cs`、`Delimiters.cs`、`HtmlEntities.cs`へ分け、各ファイル内の型は同じ`InlineMarkdownParser`部分クラスとする。解析状態を必要以上に外部化しない。
- `entities.json`と`entities.NOTICE.md`をインライン解析のデータ領域にまとめ、`.csproj`で論理埋め込み名を維持する。
- Markdown単体テスト、672例と公開GFM例、`dotnet build Blog.sln`および`dotnet test Blog.sln`で結果とリソース解決を確認する。

### ✓ Step 3: ブロックコンテナ解析を構文責務ごとに分割
引用・リスト・共通コンテナ判定を独立した部分クラスファイルに分け、既存の解析動作を維持する。
- `ParseQuote`と`TryQuote`を`Quote.cs`へ移す。
- `ParseList`、`TryListMarker`、`SameList`を`Lists.cs`へ移す。
- `MayContinueParagraph`を`ContainerHelpers.cs`へ移し、共有判定として残す。
- 変更後にMarkdownテストと関連GFM仕様テストを実行し、テスト期待値や構文仕様は変更しない。

### ✓ Step 4: 残るブロック解析を責務ごとに分割
`BlockParser.cs`に残る段落・コード・HTMLなどの構文解析を責務単位で分け、既存の解析動作を維持する。
- 残る`Parse*`／`Try*`メソッドと関連ヘルパーを確認し、段落、コードブロック、HTMLブロック、共通処理の責務境界を決める。
- 各構文の処理を`Parsing/Blocks`内の適切なファイルに移し、同じ`BlockParser`部分クラスと名前空間を維持する。中央ディスパッチと共有状態の所有は本体に残す。
- 公開API、AST、構文仕様、テスト期待値を変更しない。
- Markdownテスト、GFM仕様例、ソリューションのビルドとテストで分割前の挙動を確認する。

### ✓ Step 5: 共通ブロック補助処理を本体へ集約
構文解析の責務別ファイルは維持し、小さな共通判定・補助処理を`BlockParser.cs`へまとめる。
- `BlockHelpers.cs`、`ContainerHelpers.cs`、`ThematicBreaks.cs`のメソッドを`BlockParser.cs`へ移す。
- 構文ごとの`Parse*`／`Try*`処理の分割は維持し、公開APIと解析結果を変えない。
- MarkdownテストとGFM仕様テストを実行する。

### ✓ Step 6: インライン解析処理を責務ごとに分割
`InlineMarkdownParser`に残る解析処理を構文責務単位で分け、既存の解析動作を維持する。
- `InlineMarkdownParser.cs`と既存の部分ファイルを確認し、走査制御、リンク／画像、デリミタ、HTML／文字参照の処理境界を確定する。
- コードスパンを`CodeSpans.cs`、改行処理を`LineBreaks.cs`へ移し、`Bracket`と`Delimiter`の状態型をそれぞれリンク／デリミタ側へまとめる。
- 主走査ループ、共有状態の所有、共通ノード／テキスト操作を`InlineMarkdownParser.cs`に残し、全ファイルで同じ部分クラスと名前空間を維持する。
- 公開API、AST、構文仕様、テスト期待値を変更しない。
- Markdownテスト、GFM仕様テスト、ソリューションのビルドを実行する。

### ✓ Step 7: インライン解析状態を独立クラスへ抽出
`InlineMarkdownParser`内の解析実行状態を`InternalParser`として切り出し、外側の解析入口と責務を分ける。
- `InternalParser`を独立した内部クラスとして配置し、走査・リンク・デリミタ・コードスパン・改行の状態と処理を保持する。
- `InlineMarkdownParser`は解析入口と、ブロック側が利用する正規化・文字参照デコードの窓口を維持し、必要な設定・参照辞書を`InternalParser`へ渡す。インライン解析専用の正規表現・データ読み込みは`InternalParser`側に置く。
- AST・公開API・解析結果を変えず、MarkdownとGFM仕様テストで確認する。

### ✓ Step 8: 重複するMarkdownファサードを削除
`MarkdownParser`を唯一の公開解析入口とし、薄い`Markdown`ラッパーとその利用箇所を取り除く。
- `src/Blog.Markdown/Markdown.cs`を削除する。
- `Markdown.Parse`を利用しているテストとドキュメントを`MarkdownParser.Parse`へ更新する。
- Markdownテストとソリューションビルドを実行し、解析結果が変わらないことを確認する。

### ✓ Step 9: Markdown AST要素型をSyntax.csから抽出
`MarkdownElement`の基底型・派生型と関連するAST列挙型を`MarkdownElements.cs`へ移し、公開契約と解析結果を変えない。
- `MarkdownElementType`、`MarkdownAlignment`、`MarkdownElement`派生型、および内部の`LegacyMarkdownElement`を同じ`Blog.Markdown`名前空間の`MarkdownElements.cs`へ移す。
- `Syntax.cs`には`MarkdownExtensions`、`MarkdownParserOptions`、`MarkdownDocument`を残す。
- 型名、可視性、コンストラクター、プロパティ、名前空間を維持し、必要なusingのみ調整する。
- Markdownテスト、Generatorテスト、ソリューションビルドで挙動と参照解決を確認する。

### ✓ Step 10: LegacyMarkdownElementを削除
ブロック解析を型付きAST要素で構築し、移行用の`LegacyMarkdownElement`をなくす。
- ブロック解析の中間表現・変換経路を確認し、`LegacyMarkdownElement`の全利用を具体的なAST要素または必要な内部構築処理へ移す。
- `LegacyMarkdownElement`と`ToElement`を削除し、公開API・解析結果を維持する。
- Markdownテスト、GFM仕様テスト、ソリューションビルドで回帰を確認する。
