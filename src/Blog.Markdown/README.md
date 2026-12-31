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
    if (block is HeadingElement heading)
    {
        Console.WriteLine($"Heading level {heading.Level}");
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

## 要素ツリーとソース範囲

`MarkdownDocument.Source` は解析用に改行とNULを正規化したソース文字列です。`Blocks` はトップレベルのブロック要素で、ブロックの入れ子やインライン要素は
`MarkdownElement.Children` をたどります。

`MarkdownElement` は抽象基底レコードです。各要素は `ParagraphElement`、`HeadingElement`、`LinkElement` など構文固有の派生型で表現され、基底型の
`Type` も対応する `MarkdownElementType` 値を保持します。構文固有の値へアクセスするときは派生型として判定してください。

要素の文字列値は、元ソースの連続した範囲から取得できる場合は `SourceRange`
に保持されます。エスケープ／文字参照のデコード、コードスパンの正規化などで変換された値や、合成された値は `Literal`
に保持されます。どちらの表現でも `document.GetTextSpan(element)` で `ReadOnlySpan<char>` を取得でき、文字列が必要なら
`document.GetText(element)` を使います。後者は文字列を生成します。元ソース上の範囲そのものを得るには
`document.GetSourceSpan(element)` を使います。

```csharp
var text = document.Blocks[0].Children[0];
ReadOnlySpan<char> value = document.GetTextSpan(text);
Console.WriteLine(value.ToString());
```

`SourceRange` が `null` の場合は、要素に元ソース上の連続した対応範囲がありません。構造要素では `SourceRange`
がブロック全体の記法範囲を示すことがありますが、`GetTextSpan` は `Literal` がある場合にその意味上の値を優先します。

| 要素種別                                                                 | 主な内容                                                                                                                        |
|--------------------------------------------------------------------------|---------------------------------------------------------------------------------------------------------------------------------|
| 派生型                                                                   | 主な内容                                                                                                                        |
| ------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------- |
| `ParagraphElement`、`HeadingElement`                                     | インライン要素を `Children` に持ちます。見出しの段階は `HeadingElement.Level`（1〜6）です。                                     |
| `ThematicBreakElement`、`HtmlBlockElement`                               | 水平線要素、または生HTMLブロックです。HTMLブロックの内容は `GetTextSpan` で取得します。                                         |
| `CodeBlockElement`                                                       | コード本体は `GetTextSpan`、フェンスの情報文字列は `Info` から取得します。                                                      |
| `BlockQuoteElement`                                                      | 内部のブロックを `Children` に持ちます。                                                                                        |
| `ListElement`、`ListItemElement`                                         | リスト項目を `Children` に持ちます。リストには `IsOrdered`、`Start`、`IsTight`、項目には `IsTask`、`IsChecked` があります。     |
| `TableElement`、`TableRowElement`、`TableCellElement`                    | `TableElement` の子は行、行の子はセルです。最初の行がヘッダーで、列の配置は `TableElement.Alignments` にあります。              |
| `TextElement`、`CodeSpanElement`                                         | インライン文字列は `GetTextSpan` で取得します。                                                                                 |
| `EmphasisElement`、`StrongElement`、`StrikethroughElement`               | 子要素を `Children` に持ちます。                                                                                                |
| `LinkElement`、`ImageElement`                                            | ラベル／代替テキストを `Children`、宛先を `Url`、任意のタイトルを `Title` に保持します。                                        |
| `HtmlInlineElement`                                                      | 生HTMLのソースを `GetTextSpan` で取得します。                                                                                   |
| `SoftLineBreakElement`、`HardLineBreakElement`                           | 段落内の通常改行、強制改行です。                                                                                                |
| `TaskMarkerElement`                                                      | タスクリスト項目のチェック状態を `IsChecked` に保持します。                                                                     |

例として `**important**` は `StrongElement` の下に文字列値 `important` を持ち、`[site](https://example.test)` は `Url`
に宛先を持つ `LinkElement` になります。解析結果にHTMLタグを含む文字列へ変換する処理はありません。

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
