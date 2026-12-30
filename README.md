# Blog

<https://blog.aconcavy.dev>

MarkdownからHTMLを生成する静的サイトジェネレーターです。`Blog.Markdown`がMarkdownを要素ツリーとして解析し、`Blog.Generator`がその要素ツリーからHTMLを生成します。生成したサイトはGitHub Pagesで公開します。

## 環境

- .NET SDK 11

## プロジェクト構成

- `src/Blog`: サイト本体、テーマ、ビルド／プレビューCLI
- `src/Blog.Markdown`: Markdownを要素ツリーに変換するパーサー
- `src/Blog.Generator`: Markdown要素のHTMLレンダリング、コンテンツ読み込み、ページ・フィード・サイトマップ生成、プレビューサーバー
- `tests/Blog.Markdown.Tests`、`tests/Blog.Generator.Tests`: NUnitによるユニットテスト

3つのプロジェクトは責務を分離しています。`Blog.Generator`は`Blog.Markdown`を参照して要素ツリーをHTML化し、`Blog`が設定・テンプレートとともに両者を組み合わせます。

## Markdown

パーサーは外部Markdownライブラリを使わず、GFMの構文を解析します。公開APIの`Markdown.Parse`／`MarkdownParser.Parse`は`MarkdownDocument`と`MarkdownElement`のツリーを返し、HTML文字列は返しません。構文、AST、オプション、利用例は[`src/Blog.Markdown/README.md`](src/Blog.Markdown/README.md)を参照してください。HTMLのエスケープ、URL解決、GFMのdisallowed raw HTML tag filterは`Blog.Generator`の`MarkdownHtmlRenderer`が担当します。

## 設定とテンプレート

サイトの設定は`src/Blog/settings.yml`、テーマ固有の既定値は`src/Blog/theme/themesettings.yml`に記述します。サイト設定の値がテーマ設定より優先されます。パスは設定ファイルからの相対パスです。

HTMLは`src/Blog/theme/templates`のテンプレートで構成します。ページテンプレートは`index.html`、`post.html`、`posts.html`、`tags.html`、`tag.html`で、共通レイアウトと部品は`_layout.html`や`_post-preview.html`などの部分テンプレートです。CSSや画像などの静的ファイルは`src/Blog/theme/input`から出力先へコピーします。

テンプレートは`{{name}}`でHTMLエスケープ、`{{{name}}}`または`{{&name}}`で生HTMLを出力します。`{{#name}}...{{/name}}`は値／一覧の繰り返し、`{{^name}}...{{/name}}`は未設定時、`{{>partial}}`は部分テンプレートです。Markdownから変換したHTMLを出力する場所では生HTML構文を使用します。

## ビルド

```sh
dotnet build Blog.sln
dotnet test Blog.sln
dotnet run --project src/Blog/Blog.csproj -- build
```

テストは`dotnet test Blog.sln`で実行します。Markdown構文とGFM拡張の単体テストに加え、`Blog.Generator.Tests`に代表的なGFM HTML出力例を含めています。

既定設定ファイルは`src/Blog/settings.yml`で、生成先は`src/Blog/output`です。設定内のパスは設定ファイルからの相対パスです。CLIの`--output`で出力先を変える場合、そのパスはプロジェクトルートから解決されます。独自の設定ファイルは`--settings`で選べます。

```sh
dotnet run --project src/Blog/Blog.csproj -- build --output ./site
```

```sh
dotnet run --project src/Blog/Blog.csproj -- build --settings ./src/Blog/settings.yml
```

記事は`input/posts`以下のMarkdownファイルです。ファイル先頭のFront Matterには`Title`、`Published`、`Updated`、`Tags`を記述します。

## プレビュー

Windowsでは`scripts/preview.cmd`、macOS／Linuxでは`scripts/preview.sh`を実行します。ブラウザーで<http://localhost:5080>を開いてください。

```sh
dotnet run --project src/Blog/Blog.csproj -- preview
```

ポートを変える場合は`--port`を指定します。

```sh
dotnet run --project src/Blog/Blog.csproj -- preview --port 5081
```

## デプロイ

`main`ブランチへのpush時にGitHub Actionsが.NET 11でサイトを生成し、GitHub Pagesへデプロイします。
