# Blog

<https://blog.aconcavy.dev>

MarkdownからHTMLを生成する静的サイトジェネレーターです。`Blog.Markdown`がMarkdownを要素ツリーとして解析し、`Blog.Generator`がその要素ツリーからHTMLを生成します。生成したサイトはGitHub Pagesで公開します。

## 環境

- .NET SDK 11

## プロジェクト構成

- `src/Blog`: サイト本体とRazorテーマ。起動時にGeneratorのコマンドを呼び出します
- `src/Blog.Markdown`: Markdownを要素ツリーに変換するパーサー
- `src/Blog.Generator`: Markdown要素のHTMLレンダリング、コンテンツ読み込み、ページ・フィード・サイトマップ生成、ビルド／プレビューCLI、プレビューサーバー
- `tests/Blog.Markdown.Tests`、`tests/Blog.Generator.Tests`: NUnitによるユニットテスト

3つのプロジェクトは責務を分離しています。`Blog.Generator`は`Blog.Markdown`を参照して要素ツリーをHTML化し、`Blog`が設定・テンプレートとともに両者を組み合わせます。

## Markdown

パーサーは外部Markdownライブラリを使わず、GFMの構文を解析します。公開APIの`MarkdownParser.Parse`は`MarkdownDocument`と`MarkdownElement`のツリーを返し、HTML文字列は返しません。構文、AST、オプション、利用例は[`src/Blog.Markdown/README.md`](src/Blog.Markdown/README.md)を参照してください。HTMLのエスケープ、URL解決、GFMのdisallowed raw HTML tag filterは`Blog.Generator`の`MarkdownHtmlRenderer`が担当します。

## 設定とテンプレート

サイト設定は`src/Blog/settings.json`、テーマ固有の既定値は`src/Blog/theme/themesettings.json`に記述します。標準の.NET Configurationを使い、テーマ設定よりサイト設定が優先されます。環境変数`Blog_Site__キー名`とCLIオプションでさらに上書きできます。`ThemePath`はテーマ設定と静的ファイルの場所を指定し、Razorテンプレートは`Blog`プロジェクト内でビルド時にコンパイルします。パスはサイト設定ファイルからの相対パスです。記事Front MatterはYAML形式で、ディレクトリ除外設定は`_directory.json`にJSON形式で記述します。

HTMLは`src/Blog/theme/templates`のRazorテンプレート（`.cshtml`）で構成します。ページテンプレートは`index.cshtml`、`post.cshtml`、`posts.cshtml`、`tags.cshtml`、`tag.cshtml`で、共通レイアウトと部品は`_layout.cshtml`や`_post-preview.cshtml`などの部分テンプレートです。CSSや画像などの静的ファイルは`src/Blog/theme/input`から出力先へコピーします。

本文とUIにはGen Interface JP Variable、コードにはUDEV Gothic 35NFをセルフホストしています。フォント資産とSIL Open Font Licenseは`src/Blog/theme/input/assets/fonts`以下にあり、テーマ資産としてサイトへコピーされます。それぞれの出典と固定バージョンは各フォントディレクトリの`NOTICE.md`を参照してください。

Generatorの全設定項目と既定値、CLIオプション、記事Front Matter、テンプレートモデルについては[`src/Blog.Generator/README.md`](src/Blog.Generator/README.md)を参照してください。

テンプレートはRazor SDKによってビルド時にコンパイルされます。プレビュー用スクリプトは`dotnet watch`を使い、Razor変更をHot Reloadした後に生成済みサイトを再生成します。通常の式出力はHTMLエスケープされ、Markdownから生成したHTMLなどを出力するときは`Html.Raw`を使います。RazorテンプレートはC#コードとして実行されるため、信頼できるコードだけを配置してください。設定項目とモデルの詳細は[`src/Blog.Generator/README.md`](src/Blog.Generator/README.md)を参照してください。

## ビルド

```sh
dotnet build Blog.sln
dotnet test Blog.sln
dotnet run --project src/Blog/Blog.csproj -- build
```

テストは`dotnet test Blog.sln`で実行します。Markdown構文とGFM拡張の単体テストに加え、`Blog.Generator.Tests`に代表的なGFM HTML出力例を含めています。

既定設定ファイルは`src/Blog/settings.json`で、生成先は`src/Blog/output`です。設定内のパスは設定ファイルからの相対パスです。CLIの`--output`で出力先を変える場合、そのパスはプロジェクトルートから解決されます。独自の設定ファイルは`--settings`で選べます。

```sh
dotnet run --project src/Blog/Blog.csproj -- build --output ./site
```

```sh
dotnet run --project src/Blog/Blog.csproj -- build --settings ./src/Blog/settings.json
```

記事は`input/posts`以下のMarkdownファイルです。ファイル先頭のFront Matterには`Title`、`Published`、`Updated`、`Tags`を記述します。

## プレビュー

Windowsでは`scripts/preview.cmd`、macOS／Linuxでは`scripts/preview.sh`を実行します。ブラウザーで<http://localhost:5080>を開いてください。

プレビューではRazorテンプレートのHot Reload後にサイトを再生成します。直接CLIを使う場合は`dotnet watch`で起動してください。

```sh
dotnet watch --project src/Blog/Blog.csproj run -- preview
```

ポートを変える場合は`--port`を指定します。

```sh
dotnet run --project src/Blog/Blog.csproj -- preview --port 5081
```

## デプロイ

`main`ブランチへのpush時にGitHub Actionsが.NET 11でサイトを生成し、GitHub Pagesへデプロイします。
