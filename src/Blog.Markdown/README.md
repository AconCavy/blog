# Blog.Markdown

`Blog.Markdown` は Markdown ソースを解析し、HTML ではなく型付きの要素ツリー（AST）を返す .NET ライブラリです。HTML
の描画はこのプロジェクトの責務ではなく、サイトでは `Blog.Generator` の `MarkdownHtmlRenderer` が行います。

## 利用

`Blog.Markdown` プロジェクトを参照して、`MarkdownParser.Parse` を呼び出します。既定ではGFM拡張が有効です。

```csharp
using Blog.Markdown;

var document = MarkdownParser.Parse("""
    # Release notes

    A **small** update with ~~deprecated~~ and current behavior.

    - [x] Update parser
    - [ ] Update documentation
    """);

foreach (var block in document.Blocks)
{
    if (block.Type == MarkdownElementType.Heading)
    {
        Console.WriteLine($"Heading level {block.Level}");
    }
}
```

`MarkdownParser.Parse(source, options)` は `MarkdownDocument` を返します。
`source` が `null` の場合は `ArgumentNullException` になります。

## 構文と拡張

ブロック構文には見出し、段落、水平線、コードブロック、引用、入れ子リスト、HTMLブロック、参照定義があります。インライン構文には強調、コードスパン、リンク／画像、オートリンク、生HTML、エスケープ、文字参照、通常改行／強制改行があります。これらに加えて、次のGFM拡張を個別に有効化できます。

| フラグ                             | 構文                                                        |
|------------------------------------|-------------------------------------------------------------|
| `MarkdownExtensions.Tables`        | パイプ区切りテーブルと列配置                                |
| `MarkdownExtensions.Strikethrough` | `~~取り消し線~~`                                            |
| `MarkdownExtensions.Autolinks`     | `www.`、`http://`、`https://`、`ftp://`等の拡張オートリンク |
| `MarkdownExtensions.TaskList`      | `- [ ]`／`- [x]`形式のタスクリスト                          |
| `MarkdownExtensions.Gfm`           | 上記4拡張すべて（既定値）                                   |
| `MarkdownExtensions.None`          | GFM拡張なし                                                 |

`MarkdownParserOptions` の `LegacyCmarkHtmlComments` は既定で `false` です。`true`
にすると、旧cmarkの仕様例と互換性を取るため、不正形式のHTMLコメントもHTMLインライン要素として扱います。通常のMarkdown解析では既定値のままにしてください。

```csharp
var commonMarkDocument = MarkdownParser.Parse(
    "~~not strikethrough~~",
    new MarkdownParserOptions(MarkdownExtensions.None));

var tablesOnly = MarkdownParser.Parse(
    "Name | Value\n--- | ---\nmode | safe",
    new MarkdownParserOptions(MarkdownExtensions.Tables));
```

## 要素ツリー

`MarkdownDocument.Blocks` はトップレベルのブロック要素です。ブロックの入れ子やインライン要素は `MarkdownElement.Children`
をたどります。すべての要素に `Type`、`Children`、`Text`、`Url`、`Title`、`Level`、リスト状態、テーブル配置などのプロパティがありますが、実際に値を持つプロパティは
`Type` によって異なります。

| 要素種別                              | 主な内容                                                                                                                    |
|---------------------------------------|-----------------------------------------------------------------------------------------------------------------------------|
| `Paragraph`、`Heading`                | インライン要素を `Children` に持ちます。見出しの段階は `Level`（1〜6）です。                                                |
| `ThematicBreak`、`HtmlBlock`          | 水平線要素、または生HTMLブロックです。HTMLブロックのソースは `Text` に保持します。                                          |
| `CodeBlock`                           | コード本体は `Text`、フェンスの情報文字列は `Title` に保持します。                                                          |
| `BlockQuote`                          | 内部のブロックを `Children` に持ちます。                                                                                    |
| `List`、`ListItem`                    | リスト項目を `Children` に持ちます。リストには `IsOrdered`、`Start`、`IsTight`、項目には `IsTask`、`IsChecked` があります。 |
| `Table`、`TableRow`、`TableCell`      | `Table` の子は行、行の子はセルです。ヘッダー行の `IsHeader` は `true`、列の配置は `Table.Alignments` にあります。           |
| `Text`、`CodeSpan`                    | インライン文字列は `Text` に保持します。                                                                                    |
| `Emphasis`、`Strong`、`Strikethrough` | 子要素を `Children` に持ちます。                                                                                            |
| `Link`、`Image`                       | ラベル／代替テキストを `Children`、宛先を `Url`、任意のタイトルを `Title` に保持します。                                    |
| `HtmlInline`                          | 生HTMLのソースを `Text` に保持します。                                                                                      |
| `SoftLineBreak`、`HardLineBreak`      | 段落内の通常改行、強制改行です。                                                                                            |
| `TaskMarker`                          | タスクリスト項目のチェック状態を `IsChecked` に保持します。                                                                 |

例として `**important**` は `Strong` 要素の下に `Text("important")` を持ち、`[site](https://example.test)` は `Url`
に宛先を持つ `Link` 要素になります。解析結果にHTMLタグを含む文字列へ変換する処理はありません。

## HTMLレンダリング

HTMLを出力する場合は `Blog.Generator` を参照し、ASTを `MarkdownHtmlRenderer.Render`
に渡します。レンダラーは通常テキストと属性値をエスケープし、URL解決関数を適用できます。GFM disallowed raw HTML tag filter
は既定で有効です。`HtmlBlock` と `HtmlInline` はパーサーがソースを保持するため、任意の入力を許可するサイトではレンダラーのフィルター設定と入力の信頼性を確認してください。

## テスト

プロジェクトのユニットテストは次のコマンドで実行します。

```sh
dotnet test tests/Blog.Markdown.Tests/Blog.Markdown.Tests.csproj
```

GFMの公式例を含む生成側のレンダリングテストは、ソリューション全体のテストで実行します。

```sh
dotnet test Blog.sln
```

埋め込み `entities.json` の出典、バージョン、ハッシュ、ライセンスは [`entities.NOTICE.md`](entities.NOTICE.md) を参照してください。
